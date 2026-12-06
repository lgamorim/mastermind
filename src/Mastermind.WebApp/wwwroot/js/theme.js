// The page's theme: the player's choice once they make one in the footer's theme
// menu, and until then the theme that matches their device's light or dark
// setting as the page loads. This loads in <head>, ahead of the stylesheets, so
// the theme is on the page before its first paint rather than after Blazor
// starts. It reaches the CSS as data-theme on <html>. Storage is a convenience:
// when it is blocked, every visit starts from the device's setting.
(() => {
    const key = "mastermind.theme.v1";
    // The ids the CSS and the theme menu know; keep the three in step.
    const themes = ["classic", "game-night", "walnut", "black-plastic", "travel", "electronic", "high-contrast"];
    // Before the menu, the footer switched between light and dark, and saved
    // those words; they are the themes now called Classic and Game night.
    const renamed = { light: "classic", dark: "game-night" };

    const apply = (theme) => {
        document.documentElement.dataset.theme = theme;
    };

    const get = () => {
        try {
            const saved = localStorage.getItem(key);
            const theme = renamed[saved] ?? saved;
            if (themes.includes(theme)) {
                return theme;
            }
        } catch {
            // Storage is blocked; fall back to the device.
        }
        return matchMedia("(prefers-color-scheme: dark)").matches ? "game-night" : "classic";
    };

    const set = (theme) => {
        if (!themes.includes(theme)) {
            return;
        }
        apply(theme);
        try {
            localStorage.setItem(key, theme);
        } catch {
            // Storage refused the write; the theme holds until the page is reloaded.
        }
    };

    window.mastermindTheme = { get, set };
    apply(get());
})();
