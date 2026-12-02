
const authForm = document.getElementById("auth-form");
const authTabs = document.querySelectorAll(".auth-tab");

const loginInput = document.getElementById("login");
const passwordInput = document.getElementById("password");
const confirmPasswordGroup = document.getElementById("confirm-password-group");
const confirmPasswordInput = document.getElementById("confirm-password");

const submitLabel = document.getElementById("submit-label");
const footerLabel = document.getElementById("footer-label");
const switchModeButton = document.getElementById("switch-mode");
const authMessage = document.getElementById("auth-message");

let currentMode = "login";
let isSubmitting = false;

function setMode(mode) {
    currentMode = mode;

    const isLogin = mode === "login";

    authTabs.forEach(tab => {
        tab.classList.toggle("active", tab.dataset.mode === mode);
    });

    confirmPasswordGroup.hidden = isLogin;
    confirmPasswordInput.required = !isLogin;

    passwordInput.autocomplete = isLogin
        ? "current-password"
        : "new-password";

    submitLabel.textContent = isLogin ? "Войти" : "Создать аккаунт";
    footerLabel.textContent = isLogin
        ? "Ещё нет аккаунта?"
        : "Уже есть аккаунт?";

    switchModeButton.textContent = isLogin
        ? "Зарегистрироваться"
        : "Войти";

    authMessage.textContent = "";
    authMessage.style.color = "";
}

authTabs.forEach(tab => {
    tab.addEventListener("click", () => {
        setMode(tab.dataset.mode);
    });
});

switchModeButton.addEventListener("click", () => {
    setMode(currentMode === "login" ? "register" : "login");
});

function validateRegistration(password, confirmation) {
    if (password.length < 8) {
        return "Пароль должен содержать не менее 8 символов.";
    }

    if (!/[A-Z]/.test(password)) {
        return "Добавь хотя бы одну заглавную латинскую букву (A–Z).";
    }

    if (!/[0-9]/.test(password)) {
        return "Добавь хотя бы одну цифру (0–9).";
    }

    if (!/[^a-zA-Z0-9]/.test(password)) {
        return "Добавь хотя бы один специальный символ.";
    }

    if (password !== confirmation) {
        return "Пароли не совпадают.";
    }

    return null;
}

async function sendRequest(url, data) {
    const response = await fetch(url, {
        method: "POST",
        headers: {
            "Content-Type": "application/json"
        },
        body: JSON.stringify(data)
    });

    const result = await response.json().catch(() => ({}));

    if (!response.ok) {
        throw new Error(
            result.error || "Не удалось выполнить запрос."
        );
    }

    return result;
}

authForm.addEventListener("submit", async event => {
    event.preventDefault();

    if (isSubmitting) {
        return;
    }

    const login = loginInput.value.trim();
    const password = passwordInput.value;

    if (!login) {
        authMessage.textContent = "Введи логин.";
        return;
    }

    if (currentMode === "register") {
        const validationError = validateRegistration(
            password,
            confirmPasswordInput.value
        );

        if (validationError) {
            authMessage.textContent = validationError;
            return;
        }
    }

    isSubmitting = true;
    const submittedMode = currentMode;
    const originalLabel = submitLabel.textContent;
    submitLabel.textContent = "Подожди...";
    authMessage.textContent = "";

    try {
        if (currentMode === "register") {
            await sendRequest("/api/users", {
                login: login,
                password: password
            });

            setMode("login");
            authMessage.style.color = "#c8a5ff";
            authMessage.textContent =
                "Аккаунт создан! Теперь можешь войти.";
            passwordInput.value = "";
            confirmPasswordInput.value = "";
        } else {
            const result = await sendRequest("/api/users/login", {
                login: login,
                password: password
            });

            if (!result.token) {
                throw new Error("Сервер не вернул токен авторизации.");
            }

            sessionStorage.setItem("rivenwatch_token", result.token);
            sessionStorage.setItem("rivenwatch_user", JSON.stringify({
                id: result.id,
                login: result.login
            }));

            window.location.href = "/dashboard.html";
        }
    } catch (error) {
        authMessage.style.color = "#ffaaaa";
        authMessage.textContent = error.message;
    } finally {
        isSubmitting = false;
        if (submittedMode === currentMode) {
            submitLabel.textContent = originalLabel;
        }
    }
});

setMode("login");
