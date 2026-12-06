using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Mastermind.WebApp.Components;

public partial class ThemePicker : IAsyncDisposable
{
    private const string MenuId = "theme-menu";

    // The ids theme.js and app.css know; keep the three in step. The first is
    // the page's default when no theme can be read.
    private static readonly Theme[] Themes =
    [
        new("classic", "Classic"),
        new("game-night", "Game night"),
        new("walnut", "Walnut"),
        new("black-plastic", "Black plastic"),
        new("travel", "Travel"),
        new("electronic", "Electronic"),
        new("high-contrast", "High contrast"),
    ];

    private readonly ElementReference[] _items = new ElementReference[Themes.Length];
    private ElementReference _button;
    private Theme _current = Themes[0];
    private bool _open;
    private int _active;
    private FocusTarget _focus;

    // Lets theme.js tell the menu when the page follows the device to another theme.
    private DotNetObjectReference<ThemePicker>? _listener;

    // Cancelled when the menu closes for good, so a read still running then stops short
    // of listening: nothing would ever stop that listener.
    private readonly CancellationTokenSource _closing = new();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender) await ReadThemeAsync();

        // Focus moves once the menu is on the page (or off it), so after the render.
        var focus = _focus;
        _focus = FocusTarget.None;
        if (focus == FocusTarget.Item) await _items[_active].FocusAsync();
        else if (focus == FocusTarget.Button) await _button.FocusAsync();
    }

    // Reads the theme the page has, rather than working it out again.
    private async Task ReadThemeAsync()
    {
        string? id;
        try
        {
            id = await JS.InvokeAsync<string?>("mastermindTheme.current");
        }
        catch (JSException)
        {
            // theme.js is missing, so nothing set a theme: the page is on its default.
            return;
        }

        if (_closing.IsCancellationRequested) return;

        // Read through JS after the first render, which Blazor does not re-render for.
        if (Show(id)) StateHasChanged();

        _listener = DotNetObjectReference.Create(this);
        await JS.InvokeVoidAsync("mastermindTheme.watch", _listener);
    }

    // Called by theme.js when the page has followed the device to another theme.
    [JSInvokable("OnThemeApplied")]
    public async Task OnThemeAppliedAsync(string? id)
    {
        // Called from JavaScript, outside any event handler Blazor would re-render after.
        if (Show(id)) await InvokeAsync(StateHasChanged);
    }

    // Shows the theme the page has; an id the menu doesn't know leaves it as it is.
    // Returns whether the theme on show changed.
    private bool Show(string? id)
    {
        var theme = Themes.FirstOrDefault(t => t.Id == id);
        if (theme is null) return false;

        CurrentTheme.Set(theme.Id);
        if (theme == _current) return false;

        _current = theme;
        return true;
    }

    public async ValueTask DisposeAsync()
    {
        _closing.Cancel();
        _closing.Dispose();
        if (_listener is null) return;

        try
        {
            await JS.InvokeVoidAsync("mastermindTheme.unwatch");
        }
        catch (JSDisconnectedException)
        {
            // The page is already gone, and its listener with it.
        }

        _listener.Dispose();
    }

    private void ToggleMenu()
    {
        if (_open)
        {
            Close(FocusTarget.None);
            return;
        }

        _open = true;
        _active = Array.IndexOf(Themes, _current);
        _focus = FocusTarget.Item;
    }

    private void CloseFromOutside() => Close(FocusTarget.None);

    private void Close(FocusTarget then)
    {
        _open = false;
        _focus = then;
    }

    // theme.js cancels these keys' defaults (so the arrows don't scroll the page
    // and Enter doesn't also click), and leaves every other key to the browser.
    // Tab closes the menu and leaves the focus on the button, where it came from.
    private async Task OnMenuKeyDownAsync(KeyboardEventArgs e)
    {
        switch (e.Key)
        {
            case "ArrowDown":
                MoveTo(_active + 1);
                break;
            case "ArrowUp":
                MoveTo(_active - 1);
                break;
            case "Home":
                MoveTo(0);
                break;
            case "End":
                MoveTo(Themes.Length - 1);
                break;
            case "Enter":
            case " ":
                await ChooseAsync(Themes[_active]);
                break;
            case "Escape":
            case "Tab":
                Close(FocusTarget.Button);
                break;
        }
    }

    // Wraps around, so ArrowUp on the first theme goes to the last.
    private void MoveTo(int index)
    {
        _active = (index + Themes.Length) % Themes.Length;
        _focus = FocusTarget.Item;
    }

    // The menu then shows the theme the page has, which is the chosen one unless it
    // could not be applied.
    private async Task ChooseAsync(Theme theme)
    {
        Close(FocusTarget.Button);

        try
        {
            Show(await JS.InvokeAsync<string?>("mastermindTheme.set", theme.Id));
        }
        catch (JSException)
        {
            // A theme is a nicety; the game carries on in the colors it has.
        }
    }

    private sealed record Theme(string Id, string Name);

    private enum FocusTarget
    {
        None,
        Item,
        Button
    }
}
