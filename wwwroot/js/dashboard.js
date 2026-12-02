const soundToggle = document.getElementById("sound-notifications");
const soundStatus = document.getElementById("sound-status");
const token = sessionStorage.getItem("rivenwatch_token");
const savedUser = sessionStorage.getItem("rivenwatch_user");

const userLogin = document.getElementById("user-login");
const trackedCount = document.getElementById("tracked-count");
const lotsCount = document.getElementById("lots-count");
const lotsMessage = document.getElementById("lots-message");
const lotsTable = document.getElementById("lots-table");
const lotsBody = document.getElementById("lots-body");
const refreshButton = document.getElementById("refresh-button");

let knownLotIds = null;
let audioContext = null;

const AUTO_REFRESH_INTERVAL = 15_000;
let isLoading = false;

if (!token || !savedUser) {
    window.location.replace("/");
} else {
    const user = JSON.parse(savedUser);
    userLogin.textContent = user.login;
    loadDashboard(user.id);

    // Автоматически обновляем данные каждые 15 секунд.
    setInterval(() => {
        loadDashboard(user.id, true);
    }, AUTO_REFRESH_INTERVAL);
}

document.getElementById("logout-button").addEventListener("click", () => {
    sessionStorage.removeItem("rivenwatch_token");
    sessionStorage.removeItem("rivenwatch_user");
    window.location.replace("/");
});

refreshButton.addEventListener("click", () => {
    const user = JSON.parse(sessionStorage.getItem("rivenwatch_user"));

    if (user) {
        loadDashboard(user.id);
    }
});


const SOUND_ENABLED_KEY = "rivenwatch_sound_enabled";

soundToggle.checked =
    localStorage.getItem(SOUND_ENABLED_KEY) === "true";

function updateSoundStatus() {
    soundStatus.textContent = soundToggle.checked
        ? "Включены"
        : "Выключены";
}

soundToggle.addEventListener("change", () => {
    localStorage.setItem(
        SOUND_ENABLED_KEY,
        String(soundToggle.checked)
    );

    updateSoundStatus();

    if (soundToggle.checked) {
        playNotificationSound();
    }
});

updateSoundStatus();


async function apiGet(url) {
    const response = await fetch(url, {
        headers: {
            Authorization: `Bearer ${token}`
        }
    });

    if (!response.ok) {
        throw new Error(`Ошибка API: ${response.status}`);
    }

    return response.json();
}

async function loadDashboard(userId, automatic = false) {
    // Не допускаем одновременного выполнения нескольких обновлений.
    if (isLoading) return;

    isLoading = true;
    refreshButton.disabled = true;

    // При автоматическом обновлении сохраняем текущую таблицу на экране.
    if (!automatic) {
        lotsMessage.hidden = false;
        lotsMessage.textContent = "Загружаем предложения...";
        lotsTable.hidden = true;
        lotsBody.replaceChildren();
    }

    try {
        const [weapons, lots] = await Promise.all([
            apiGet(`/api/users/${userId}/weapons`),
            apiGet(`/api/users/${userId}/lots`)
        ]);

        trackedCount.textContent = weapons.length;
        lotsCount.textContent = lots.length;
        checkForNewLots(lots);

        if (lots.length === 0) {
            lotsTable.hidden = true;
            lotsMessage.hidden = false;
            lotsMessage.textContent =
                "Пока нет подходящих предложений. Проверь настройки оружия или попробуй позже.";
            return;
        }

        // Создаём новую таблицу отдельно, чтобы не показывать
        // пользователю промежуточное состояние.
        const newBody = document.createDocumentFragment();

        for (const lot of lots) {
            const row = document.createElement("tr");

            addCell(row, lot.weaponName || "Неизвестное оружие");
            addCell(row, lot.sellerName || "Неизвестный продавец");
            addCell(row, `${lot.price} платины`, "lot-price");
            addCell(row, lot.status || "Неизвестно");
            addCell(row, formatDate(lot.checkedAt));

            newBody.appendChild(row);
        }

        lotsBody.replaceChildren(newBody);
        lotsMessage.hidden = true;
        lotsTable.hidden = false;
    } catch (error) {
        // При фоновой ошибке не убираем уже показанные данные.
        if (!automatic) {
            lotsMessage.hidden = false;
            lotsMessage.textContent =
                `${error.message}. Попробуй обновить страницу или войти снова.`;
            lotsTable.hidden = true;
            trackedCount.textContent = "—";
            lotsCount.textContent = "—";
        }

        if (error.message.includes("401") ||
            error.message.includes("403")) {
            sessionStorage.removeItem("rivenwatch_token");
            sessionStorage.removeItem("rivenwatch_user");
            window.location.replace("/");
        }
    } finally {
        isLoading = false;
        refreshButton.disabled = false;
    }
}

function addCell(row, text, className = "") {
    const cell = document.createElement("td");
    cell.textContent = text;

    if (className) {
        cell.className = className;
    }

    row.appendChild(cell);
}

function formatDate(value) {
    if (!value) return "—";

    const hasTimezone = /(?:Z|[+-]\d{2}:\d{2})$/i.test(value);
    const date = new Date(
        hasTimezone ? value : `${value}Z`
    );

    if (Number.isNaN(date.getTime())) return "—";

    return date.toLocaleString("ru-RU", {
        day: "2-digit",
        month: "2-digit",
        hour: "2-digit",
        minute: "2-digit",
        timeZone: "Asia/Krasnoyarsk"
    });
}



function playNotificationSound() {
    try {
        const AudioContextClass =
            window.AudioContext || window.webkitAudioContext;

        if (!AudioContextClass) return;

        if (!audioContext) {
            audioContext = new AudioContextClass();
        }

        if (audioContext.state === "suspended") {
            audioContext.resume();
        }

        const playTone = (frequency, startTime, duration) => {
            const oscillator = audioContext.createOscillator();
            const gain = audioContext.createGain();

            oscillator.type = "sine";
            oscillator.frequency.setValueAtTime(
                frequency,
                audioContext.currentTime + startTime
            );

            gain.gain.setValueAtTime(
                0.0001,
                audioContext.currentTime + startTime
            );
            gain.gain.exponentialRampToValueAtTime(
                0.3,
                audioContext.currentTime + startTime + 0.03
            );
            gain.gain.setValueAtTime(
                0.3,
                audioContext.currentTime + startTime + duration - 0.05
            );
            gain.gain.exponentialRampToValueAtTime(
                0.0001,
                audioContext.currentTime + startTime + duration
            );

            oscillator.connect(gain);
            gain.connect(audioContext.destination);

            oscillator.start(audioContext.currentTime + startTime);
            oscillator.stop(
                audioContext.currentTime + startTime + duration
            );
        };

        playTone(880, 0, 0.3);
        playTone(1100, 0.4, 0.4);
    } catch (error) {
        console.warn("Не удалось воспроизвести звук уведомления:", error);
    }
}


function checkForNewLots(lots) {
    const currentLotIds = new Set(
        lots.map(lot => String(lot.id))
    );

    // Первая загрузка — запоминаем лоты без уведомления.
    if (knownLotIds === null) {
        knownLotIds = currentLotIds;
        return;
    }

    // При выключенных уведомлениях обновляем список,
    // чтобы при включении старые лоты не вызвали звук.
    if (!soundToggle.checked) {
        knownLotIds = currentLotIds;
        return;
    }

    const hasNewLot = lots.some(
        lot => !knownLotIds.has(String(lot.id))
    );

    knownLotIds = currentLotIds;

    if (hasNewLot) {
        playNotificationSound();
    }
}
