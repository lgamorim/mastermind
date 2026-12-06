// The page's theme: the player's choice once they make one in the footer's theme
// menu, and until then the theme that matches their device's light or dark
// setting, followed as the device switches. This loads in <head>, ahead of the
// stylesheets, so the theme is on the page before its first paint rather than
// after Blazor starts. It reaches the CSS as data-theme on <html>. Storage is a
// convenience: when it is blocked, every visit starts from the device's setting.
(() => {
    const key = "mastermind.theme.v1";
    // The ids the CSS and the theme menu know; keep the three in step.
    const themes = ["classic", "game-night", "walnut", "black-plastic", "travel", "electronic", "high-contrast"];
    // Before the menu, the footer switched between light and dark, and saved
    // those words; they are the themes now called Classic and Game night.
    const renamed = { light: "classic", dark: "game-night" };
    const dark = matchMedia("(prefers-color-scheme: dark)");

    // Whether the player has chosen a theme, now or on an earlier visit: from then
    // on the page no longer follows the device.
    let chosen = false;
    // The theme menu, told when the page changes theme on its own.
    let listener = null;

    const apply = (theme) => {
        document.documentElement.dataset.theme = theme;
    };

    const fromDevice = () => (dark.matches ? "game-night" : "classic");

    const saved = () => {
        try {
            const value = localStorage.getItem(key);
            const theme = renamed[value] ?? value;
            if (themes.includes(theme)) {
                return theme;
            }
        } catch {
            // Storage is blocked; fall back to the device.
        }
        return null;
    };

    // The theme on the page, which the menu shows.
    const current = () => document.documentElement.dataset.theme ?? null;

    // Answers with the theme the page then has, so the menu never shows a theme
    // that didn't take.
    const set = (theme) => {
        if (!themes.includes(theme)) {
            return current();
        }
        apply(theme);
        chosen = true;
        try {
            localStorage.setItem(key, theme);
        } catch {
            // Storage refused the write; the theme holds until the page is reloaded.
        }
        return current();
    };

    const watch = (dotNetObject) => {
        listener = dotNetObject;
    };

    const unwatch = () => {
        listener = null;
    };

    dark.addEventListener("change", () => {
        if (chosen) {
            return;
        }
        apply(fromDevice());
        listener?.invokeMethodAsync("OnThemeApplied", current());
    });

    // The menu handles these keys itself. Their defaults would scroll the page,
    // click the focused theme a second time or move the focus away, so they are
    // cancelled here, while every other key, F5, Ctrl+F and zoom among them,
    // keeps doing what the browser does with it.
    const menuKeys = new Set(["ArrowDown", "ArrowUp", "Home", "End", "Enter", " ", "Escape", "Tab"]);
    document.addEventListener("keydown", (event) => {
        if (event.ctrlKey || event.altKey || event.metaKey || !menuKeys.has(event.key)) {
            return;
        }
        if (event.target instanceof Element && event.target.closest(".theme-menu")) {
            event.preventDefault();
        }
    });

    window.mastermindTheme = { current, set, watch, unwatch };

    const theme = saved();
    chosen = theme !== null;
    apply(theme ?? fromDevice());
})();
