(() => {
    const STORAGE_KEY = "lms-theme";
    const root = document.documentElement;

    const getCurrentTheme = () =>
        root.getAttribute("data-theme") === "dark" ? "dark" : "light";

    const syncButtons = theme => {
        const isDark = theme === "dark";
        const label = isDark ? "Switch to Light Mode" : "Switch to Dark Mode";
        const tooltip = isDark ? "Current: Dark Mode (Switch to Light)" : "Current: Light Mode (Switch to Dark)";

        document.querySelectorAll("[data-theme-toggle]").forEach(button => {
            button.setAttribute("aria-pressed", String(isDark));
            button.setAttribute("aria-label", label);
            button.setAttribute("title", tooltip);
            const icon = button.querySelector("i");
            if (icon) {
                icon.classList.toggle("bi-sun-fill", isDark);
                icon.classList.toggle("bi-moon-stars-fill", !isDark);
            }
        });

        const themeColorMeta = document.querySelector('meta[name="theme-color"]');
        if (themeColorMeta) {
            themeColorMeta.setAttribute("content", isDark ? "#0B1120" : "#0F2137");
        }
    };

    const applyTheme = (theme, persist = true) => {
        const normalized = theme === "dark" ? "dark" : "light";
        root.setAttribute("data-theme", normalized);
        root.setAttribute("data-bs-theme", normalized);
        if (persist) {
            try {
                localStorage.setItem(STORAGE_KEY, normalized);
            } catch { }
        }
        syncButtons(normalized);
        window.dispatchEvent(new CustomEvent("lms:themechange", { detail: { theme: normalized } }));
    };

    syncButtons(getCurrentTheme());

    document.addEventListener("click", event => {
        const button = event.target.closest?.("[data-theme-toggle]");
        if (!button) return;
        const nextTheme = getCurrentTheme() === "dark" ? "light" : "dark";
        applyTheme(nextTheme, true);
    });

    window.addEventListener("storage", event => {
        if (event.key === STORAGE_KEY && (event.newValue === "dark" || event.newValue === "light")) {
            applyTheme(event.newValue, false);
        }
    });
})();
