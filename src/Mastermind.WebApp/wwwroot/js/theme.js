// The page's theme, light or dark: the player's choice once they make one in the
// footer, and until then their device's setting as the page loads. This loads in
// <head>, ahead of the stylesheets, so the theme is on the page before its first
// paint rather than after Blazor starts. It reaches the CSS as data-theme on
// <html>. Storage is a convenience: when it is blocked, every visit starts from
// the device's setting.
(() => {
    const key = "mastermind.theme.v1";
    const themes = ["light", "dark"];

    const apply = (theme) => {
        document.documentElement.dataset.theme = theme;
    };

    const get = () => {
        try {
            const saved = localStorage.getItem(key);
            if (themes.includes(saved)) {
                return saved;
            }
        } catch {
            // Storage is blocked; fall back to the device.
        }
        return matchMedia("(prefers-color-scheme: dark)").matches ? "dark" : "light";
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
