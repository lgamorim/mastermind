using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

namespace Mastermind.WebApp.Components;

public partial class ThemePicker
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

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender) await ReadThemeAsync();

        // Focus moves once the menu is on the page (or off it), so after the render.
        var focus = _focus;
        _focus = FocusTarget.None;
        if (focus == FocusTarget.Item) await _items[_active].FocusAsync();
        else if (focus == FocusTarget.Button) await _button.FocusAsync();
    }

    private async Task ReadThemeAsync()
    {
        string? id;
        try
        {
            id = await JS.InvokeAsync<string?>("mastermindTheme.get");
        }
        catch (JSException)
        {
            // theme.js is missing, so nothing set a theme: the page is on its default.
            return;
        }

        var theme = Themes.FirstOrDefault(t => t.Id == id);
        if (theme is null) return;

        CurrentTheme.Set(theme.Id);
        if (theme == _current) return;

        // Read through JS after the first render, which Blazor does not re-render for.
        _current = theme;
        StateHasChanged();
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

    // The menu cancels every key's default (so the arrows don't scroll the page
    // and Enter doesn't also click), and handles the ones it uses here. Tab
    // closes it and leaves the focus on the button, where the menu came from.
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

    private async Task ChooseAsync(Theme theme)
    {
        _current = theme;
        CurrentTheme.Set(theme.Id);
        Close(FocusTarget.Button);

        try
        {
            await JS.InvokeVoidAsync("mastermindTheme.set", theme.Id);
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
