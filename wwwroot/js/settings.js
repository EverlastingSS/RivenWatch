
const token = sessionStorage.getItem("rivenwatch_token");
const savedUser = sessionStorage.getItem("rivenwatch_user");

const userLogin = document.getElementById("user-login");
const settingsMessage = document.getElementById("settings-message");
const weaponsTable = document.getElementById("weapons-table");
const weaponsBody = document.getElementById("weapons-body");
const weaponSearch = document.getElementById("weapon-search");

const dialog = document.getElementById("add-weapon-dialog");
const addWeaponButton = document.getElementById("add-weapon-button");
const closeDialogButton = document.getElementById("close-dialog");
const addWeaponForm = document.getElementById("add-weapon-form");
const weaponSelect = document.getElementById("weapon-select");
const newMaxPrice = document.getElementById("new-max-price");
const addWeaponMessage = document.getElementById("add-weapon-message");

const saveAllButton = document.getElementById("save-all-button");

let user;
let trackedWeapons = [];
let allWeapons = [];
let pendingChanges = new Map();
let isUpdatingWeapons = false;

if (!token || !savedUser) {
    window.location.replace("/");
} else {
    user = JSON.parse(savedUser);
    userLogin.textContent = user.login;
    loadSettings();
}

document.getElementById("logout-button").addEventListener("click", () => {
    sessionStorage.removeItem("rivenwatch_token");
    sessionStorage.removeItem("rivenwatch_user");
    window.location.replace("/");
});

async function apiRequest(url, options = {}) {
    const response = await fetch(url, {
        ...options,
        headers: {
            Authorization: `Bearer ${token}`,
            ...(options.body ? { "Content-Type": "application/json" } : {}),
            ...options.headers
        }
    });

    const result = await response.json().catch(() => null);

    if (!response.ok) {
        throw new Error(result?.error || `Ошибка API: ${response.status}`);
    }

    return result;
}

async function loadSettings() {
    settingsMessage.hidden = false;
    settingsMessage.textContent = "Загружаем список оружия...";
    weaponsTable.hidden = true;

    try {
        const [tracked, weapons] = await Promise.all([
            apiRequest(`/api/users/${user.id}/weapons`),
            apiRequest("/api/weapons/database")
        ]);

        trackedWeapons = tracked;
        allWeapons = weapons;
        pendingChanges.clear();

        renderWeapons();
        populateWeaponSelect();
        updateSaveButton();
    } catch (error) {
        settingsMessage.textContent =
            `Не удалось загрузить настройки: ${error.message}`;
    }
}

function getWeaponSettings(weapon) {
    return pendingChanges.get(weapon.weaponId) ?? {
        maxPrice: weapon.maxPrice,
        enabled: weapon.enabled
    };
}

function updateSaveButton() {
    saveAllButton.disabled = isUpdatingWeapons || pendingChanges.size === 0;

    saveAllButton.textContent = pendingChanges.size > 0
        ? `Сохранить изменения (${pendingChanges.size})`
        : "Сохранить изменения";
}

function setWeaponUpdateInProgress(inProgress) {
    isUpdatingWeapons = inProgress;
    updateSaveButton();
    addWeaponButton.disabled = inProgress || weaponSelect.options.length < 2;

    for (const button of weaponsBody.querySelectorAll(".remove-weapon-button")) {
        button.disabled = inProgress;
    }
}

function markChanged(weapon, maxPrice, enabled) {
    const hasChanges =
        maxPrice !== weapon.maxPrice ||
        enabled !== weapon.enabled;

    if (hasChanges) {
        pendingChanges.set(weapon.weaponId, {
            maxPrice,
            enabled
        });
    } else {
        pendingChanges.delete(weapon.weaponId);
    }

    updateSaveButton();
}

function renderWeapons() {
    const query = weaponSearch.value.trim().toLowerCase();

    const filtered = trackedWeapons.filter(weapon =>
        weapon.weaponName.toLowerCase().includes(query)
    );

    weaponsBody.replaceChildren();

    if (trackedWeapons.length === 0) {
        weaponsTable.hidden = true;
        settingsMessage.hidden = false;
        settingsMessage.textContent =
            "Ты пока не отслеживаешь оружие. Нажми «Добавить оружие», чтобы начать.";
        return;
    }

    if (filtered.length === 0) {
        weaponsTable.hidden = true;
        settingsMessage.hidden = false;
        settingsMessage.textContent = "По этому запросу оружие не найдено.";
        return;
    }

    for (const weapon of filtered) {
        const row = document.createElement("tr");
        const current = getWeaponSettings(weapon);

        const nameCell = document.createElement("td");
        const name = document.createElement("span");
        name.className = "weapon-name";
        name.textContent = weapon.weaponName;
        nameCell.appendChild(name);

        const priceCell = document.createElement("td");
        const priceInput = document.createElement("input");
        priceInput.className = "price-input";
        priceInput.type = "number";
        priceInput.min = "1";
        priceInput.max = "1000000";
        priceInput.value = current.maxPrice;
        priceInput.setAttribute(
            "aria-label",
            `Максимальная цена для ${weapon.weaponName}`
        );
        priceCell.appendChild(priceInput);

        const enabledCell = document.createElement("td");
        const enabledInput = document.createElement("input");
        enabledInput.className = "weapon-toggle";
        enabledInput.type = "checkbox";
        enabledInput.checked = current.enabled;
        enabledInput.setAttribute(
            "aria-label",
            `Отслеживать ${weapon.weaponName}`
        );
        enabledCell.appendChild(enabledInput);

        function handleChange() {
            const maxPrice = Number(priceInput.value);

            markChanged(
                weapon,
                maxPrice,
                enabledInput.checked
            );

            settingsMessage.hidden = true;
        }

        priceInput.addEventListener("input", handleChange);
        enabledInput.addEventListener("change", handleChange);

        const actionCell = document.createElement("td");
        const removeButton = document.createElement("button");
        removeButton.type = "button";
        removeButton.className = "small-button remove-weapon-button";
        removeButton.textContent = "Удалить";
        removeButton.disabled = isUpdatingWeapons;
        removeButton.setAttribute("aria-label", `Удалить ${weapon.weaponName} из отслеживания`);
        removeButton.addEventListener("click", () => removeWeapon(weapon));
        actionCell.appendChild(removeButton);

        row.append(nameCell, priceCell, enabledCell, actionCell);
        weaponsBody.appendChild(row);
    }

    settingsMessage.hidden = true;
    weaponsTable.hidden = false;
}

async function removeWeapon(weapon) {
    if (isUpdatingWeapons || !window.confirm(`Удалить «${weapon.weaponName}» из списка отслеживания?`)) {
        return;
    }

    setWeaponUpdateInProgress(true);

    try {
        await apiRequest(`/api/users/${user.id}/weapons/${weapon.weaponId}`, {
            method: "DELETE"
        });

        trackedWeapons = trackedWeapons.filter(item => item.weaponId !== weapon.weaponId);
        pendingChanges.delete(weapon.weaponId);
        renderWeapons();
        populateWeaponSelect();
    } catch (error) {
        settingsMessage.hidden = false;
        settingsMessage.textContent = `Не удалось удалить оружие: ${error.message}`;
    } finally {
        setWeaponUpdateInProgress(false);
    }
}

async function saveAllChanges() {
    if (isUpdatingWeapons || pendingChanges.size === 0) {
        return;
    }

    const changes = [...pendingChanges.entries()];

    for (const [weaponId, settings] of changes) {
        if (
            !Number.isInteger(settings.maxPrice) ||
            settings.maxPrice < 1 ||
            settings.maxPrice > 1000000
        ) {
            settingsMessage.hidden = false;
            settingsMessage.textContent =
                "Укажи целую максимальную цену от 1 до 1 000 000 платины для всех изменённых видов оружия.";
            return;
        }
    }

    setWeaponUpdateInProgress(true);
    saveAllButton.textContent = "Сохраняем...";

    const savedIds = [];

    try {
        for (const [weaponId, settings] of changes) {
            await apiRequest(
                `/api/users/${user.id}/weapons/${weaponId}`,
                {
                    method: "PUT",
                    body: JSON.stringify({
                        maxPrice: settings.maxPrice,
                        enabled: settings.enabled
                    })
                }
            );

            savedIds.push(weaponId);
        }

        for (const weaponId of savedIds) {
            const weapon = trackedWeapons.find(
                item => item.weaponId === weaponId
            );
            const settings = pendingChanges.get(weaponId);

            if (weapon && settings) {
                weapon.maxPrice = settings.maxPrice;
                weapon.enabled = settings.enabled;
                pendingChanges.delete(weaponId);
            }
        }

        settingsMessage.hidden = false;
        settingsMessage.textContent =
            "Все изменения успешно сохранены.";

        renderWeapons();
    } catch (error) {
        // Уже успешно сохранённые настройки убираем из списка изменений.
        for (const weaponId of savedIds) {
            const weapon = trackedWeapons.find(
                item => item.weaponId === weaponId
            );
            const settings = pendingChanges.get(weaponId);

            if (weapon && settings) {
                weapon.maxPrice = settings.maxPrice;
                weapon.enabled = settings.enabled;
                pendingChanges.delete(weaponId);
            }
        }

        settingsMessage.hidden = false;
        settingsMessage.textContent =
            `Не все изменения удалось сохранить: ${error.message}. Несохранённые изменения оставлены на странице.`;

        renderWeapons();
    } finally {
        setWeaponUpdateInProgress(false);
    }
}

function populateWeaponSelect() {
    weaponSelect.replaceChildren();

    const trackedIds = new Set(
        trackedWeapons.map(weapon => weapon.weaponId)
    );

    const availableWeapons = allWeapons.filter(
        weapon => !trackedIds.has(weapon.id)
    );

    if (availableWeapons.length === 0) {
        const option = document.createElement("option");
        option.value = "";
        option.textContent = "Все доступные оружия уже добавлены";
        weaponSelect.appendChild(option);
        addWeaponButton.disabled = true;
        return;
    }

    addWeaponButton.disabled = isUpdatingWeapons;

    const placeholder = document.createElement("option");
    placeholder.value = "";
    placeholder.textContent = "Выбери оружие...";
    placeholder.disabled = true;
    placeholder.selected = true;
    weaponSelect.appendChild(placeholder);

    for (const weapon of availableWeapons) {
        const option = document.createElement("option");
        option.value = weapon.id;
        option.textContent = weapon.name;
        weaponSelect.appendChild(option);
    }
}

weaponSearch.addEventListener("input", renderWeapons);
saveAllButton.addEventListener("click", saveAllChanges);

addWeaponButton.addEventListener("click", () => {
    addWeaponMessage.textContent = "";
    addWeaponForm.reset();
    newMaxPrice.value = "500";
    populateWeaponSelect();
    dialog.showModal();
});

closeDialogButton.addEventListener("click", () => {
    dialog.close();
});

addWeaponForm.addEventListener("submit", async event => {
    event.preventDefault();

    if (isUpdatingWeapons) {
        return;
    }

    const weaponId = Number(weaponSelect.value);
    const maxPrice = Number(newMaxPrice.value);

    if (!weaponId) {
        addWeaponMessage.textContent = "Выбери оружие.";
        return;
    }

    if (
        !Number.isInteger(maxPrice) ||
        maxPrice < 1 ||
        maxPrice > 1000000
    ) {
        addWeaponMessage.textContent =
            "Укажи целую цену от 1 до 1 000 000 платины.";
        return;
    }

    const submitButton = addWeaponForm.querySelector(
        'button[type="submit"]'
    );
    setWeaponUpdateInProgress(true);
    submitButton.disabled = true;

    try {
        await apiRequest(`/api/users/${user.id}/weapons`, {
            method: "POST",
            body: JSON.stringify({ weaponId, maxPrice })
        });

        dialog.close();
        await loadSettings();
    } catch (error) {
        addWeaponMessage.textContent =
            `Не удалось добавить оружие: ${error.message}`;
    } finally {
        submitButton.disabled = false;
        setWeaponUpdateInProgress(false);
    }
});
