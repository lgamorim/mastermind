using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using FluentAssertions;
using Mastermind.WebApp.Components;
using Mastermind.WebApp.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class ThemePickerTests : BunitContext
{
    private readonly CurrentTheme _currentTheme = new();

    public ThemePickerTests()
    {
        Services.AddSingleton(_currentTheme);
    }

    private static readonly string[] ThemeIds =
        ["classic", "game-night", "walnut", "black-plastic", "travel", "electronic", "high-contrast"];

    // The page applies whichever theme is chosen, and answers with the theme it then has.
    private IRenderedComponent<ThemePicker> RenderWith(string? theme)
    {
        JSInterop.Setup<string?>("mastermindTheme.current").SetResult(theme);
        foreach (var id in ThemeIds)
        {
            JSInterop.Setup<string?>("mastermindTheme.set", id).SetResult(id);
        }

        JSInterop.SetupVoid("mastermindTheme.watch", _ => true).SetVoidResult();
        JSInterop.SetupVoid("mastermindTheme.unwatch").SetVoidResult();
        return Render<ThemePicker>();
    }

    // Calls the menu as theme.js does when the page changes theme on its own.
    private async Task ReportThemeAppliedAsync(IRenderedComponent<ThemePicker> cut, string? id)
    {
        var listener = JSInterop.VerifyInvoke("mastermindTheme.watch").Arguments[0].Should().BeOfType<DotNetObjectReference<ThemePicker>>().Subject;
        await cut.InvokeAsync(() => listener.Value.OnThemeAppliedAsync(id));
    }

    // bUnit writes an element's reference into the markup only in the render
    // that creates the element, so tests read it then, before acting.
    private static string? ReferenceOf(IElement element) => element.GetAttribute("blazor:elementReference");

    private void ShouldHaveFocused(int call, int calls, string? reference) =>
        JSInterop.VerifyFocusAsyncInvoke(calledTimes: calls)[call].Arguments[0]
            .Should().BeOfType<ElementReference>().Which.Id.Should().Be(reference);

    private static string[] ItemNames(IRenderedComponent<ThemePicker> cut) =>
        cut.FindAll("[role=menuitemradio]").Select(item => item.TextContent.Trim()).ToArray();

    [Theory]
    [InlineData("classic", "Theme: Classic")]
    [InlineData("game-night", "Theme: Game night")]
    [InlineData("walnut", "Theme: Walnut")]
    [InlineData("black-plastic", "Theme: Black plastic")]
    [InlineData("travel", "Theme: Travel")]
    [InlineData("electronic", "Theme: Electronic")]
    [InlineData("high-contrast", "Theme: High contrast")]
    public void Should_ShowTheThemeOnScreen_When_Rendered(string theme, string label)
    {
        var cut = RenderWith(theme);

        cut.WaitForAssertion(() => cut.Find(".theme-picker-button").TextContent.Trim().Should().Be(label));
    }

    [Theory]
    [InlineData("light")]
    [InlineData("sepia")]
    [InlineData("")]
    [InlineData(null)]
    public void Should_ShowClassic_When_TheThemeIsUnknown(string? theme)
    {
        var cut = RenderWith(theme);

        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Classic");
    }

    // Other components word things by theme, so the picker passes on the theme it reads.
    [Fact]
    public void Should_ShareTheThemeOnScreen_When_Rendered()
    {
        var cut = RenderWith("electronic");

        cut.WaitForAssertion(() => _currentTheme.Id.Should().Be("electronic"));
    }

    [Fact]
    public void Should_ShareClassic_When_TheThemeOnScreenIsClassic()
    {
        var cut = RenderWith("classic");

        cut.WaitForAssertion(() => _currentTheme.Id.Should().Be("classic"));
    }

    [Fact]
    public void Should_ShareTheChosenTheme_When_AThemeIsChosen()
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menuitemradio]")[5].Click();

        _currentTheme.Id.Should().Be("electronic");
    }

    [Fact]
    public void Should_ShowClassic_When_TheThemeCannotBeRead()
    {
        JSInterop.Setup<string?>("mastermindTheme.current").SetException(new JSException("Script not loaded."));

        var cut = Render<ThemePicker>();

        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Classic");
    }

    [Fact]
    public void Should_KeepTheMenuClosed_When_Rendered()
    {
        var cut = RenderWith("classic");

        cut.FindAll("[role=menu]").Should().BeEmpty();
        cut.Find(".theme-picker-button").GetAttribute("aria-expanded").Should().Be("false");
    }

    [Fact]
    public void Should_ListEveryTheme_When_Opened()
    {
        var cut = RenderWith("classic");

        cut.Find(".theme-picker-button").Click();

        cut.Find(".theme-picker-button").GetAttribute("aria-expanded").Should().Be("true");
        ItemNames(cut).Should().Equal("Classic", "Game night", "Walnut", "Black plastic", "Travel", "Electronic", "High contrast");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void Should_TickTheThemeOnScreen_When_Opened(int index)
    {
        var cut = RenderWith(ThemeIds[index]);

        cut.Find(".theme-picker-button").Click();

        var expected = ThemeIds.Select((_, i) => i == index ? "true" : "false");
        cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("aria-checked")).Should().Equal(expected);
    }

    [Fact]
    public void Should_PreviewEachThemeInItsSwatch_When_Opened()
    {
        var cut = RenderWith("classic");

        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menuitemradio] .theme-swatch").Select(swatch => swatch.GetAttribute("data-theme"))
            .Should().Equal("classic", "game-night", "walnut", "black-plastic", "travel", "electronic", "high-contrast");
    }

    [Fact]
    public void Should_FocusTheThemeOnScreen_When_Opened()
    {
        var cut = RenderWith("classic");

        cut.Find(".theme-picker-button").Click();

        var items = cut.FindAll("[role=menuitemradio]");
        items.Select(item => item.GetAttribute("tabindex")).Should().Equal("0", "-1", "-1", "-1", "-1", "-1", "-1");
        ShouldHaveFocused(0, 1, ReferenceOf(items[0]));
    }

    [Fact]
    public void Should_ApplyTheTheme_When_Chosen()
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menuitemradio]")[1].Click();

        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Game night");
        cut.FindAll("[role=menu]").Should().BeEmpty();
        JSInterop.VerifyInvoke("mastermindTheme.set").Arguments.Should().Equal("game-night");
    }

    [Fact]
    public void Should_CloseTheMenu_When_TheButtonIsClickedAgain()
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();

        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menu]").Should().BeEmpty();
        JSInterop.VerifyNotInvoke("mastermindTheme.set");
    }

    [Fact]
    public void Should_CloseWithoutChanging_When_ClickingOutsideTheMenu()
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();

        cut.Find(".theme-picker-backdrop").Click();

        cut.FindAll("[role=menu]").Should().BeEmpty();
        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Classic");
        JSInterop.VerifyNotInvoke("mastermindTheme.set");
    }

    [Fact]
    public void Should_CloseWithoutChangingAndRefocusTheButton_When_EscapeIsPressed()
    {
        var cut = RenderWith("classic");
        var button = ReferenceOf(cut.Find(".theme-picker-button"));
        cut.Find(".theme-picker-button").Click();

        cut.Find("[role=menu]").KeyDown("Escape");

        cut.FindAll("[role=menu]").Should().BeEmpty();
        JSInterop.VerifyNotInvoke("mastermindTheme.set");
        ShouldHaveFocused(1, 2, button);
    }

    [Fact]
    public void Should_CloseWithoutChangingAndRefocusTheButton_When_TabIsPressed()
    {
        var cut = RenderWith("classic");
        var button = ReferenceOf(cut.Find(".theme-picker-button"));
        cut.Find(".theme-picker-button").Click();

        cut.Find("[role=menu]").KeyDown("Tab");

        cut.FindAll("[role=menu]").Should().BeEmpty();
        JSInterop.VerifyNotInvoke("mastermindTheme.set");
        ShouldHaveFocused(1, 2, button);
    }

    [Fact]
    public void Should_MoveTheFocusToTheNextTheme_When_ArrowDownIsPressed()
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();
        var next = ReferenceOf(cut.FindAll("[role=menuitemradio]")[1]);

        cut.Find("[role=menu]").KeyDown("ArrowDown");

        cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("tabindex")).Should().Equal("-1", "0", "-1", "-1", "-1", "-1", "-1");
        ShouldHaveFocused(1, 2, next);
    }

    [Theory]
    [InlineData("ArrowUp")]
    [InlineData("End")]
    public void Should_MoveTheFocusToTheLastTheme_When_ANavigationKeyIsPressedOnTheFirst(string key)
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();
        var last = ReferenceOf(cut.FindAll("[role=menuitemradio]")[^1]);

        cut.Find("[role=menu]").KeyDown(key);

        cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("tabindex")).Should().Equal("-1", "-1", "-1", "-1", "-1", "-1", "0");
        ShouldHaveFocused(1, 2, last);
    }

    [Theory]
    [InlineData("ArrowDown")]
    [InlineData("Home")]
    public void Should_MoveTheFocusToTheFirstTheme_When_ANavigationKeyIsPressedOnTheLast(string key)
    {
        var cut = RenderWith("high-contrast");
        cut.WaitForAssertion(() => cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: High contrast"));
        cut.Find(".theme-picker-button").Click();
        var first = ReferenceOf(cut.FindAll("[role=menuitemradio]")[0]);

        cut.Find("[role=menu]").KeyDown(key);

        cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("tabindex")).Should().Equal("0", "-1", "-1", "-1", "-1", "-1", "-1");
        ShouldHaveFocused(1, 2, first);
    }

    [Theory]
    [InlineData("Enter")]
    [InlineData(" ")]
    public void Should_ApplyTheFocusedTheme_When_EnterOrSpaceIsPressed(string key)
    {
        var cut = RenderWith("classic");
        cut.Find(".theme-picker-button").Click();
        cut.Find("[role=menu]").KeyDown("ArrowDown");

        cut.Find("[role=menu]").KeyDown(key);

        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Game night");
        cut.FindAll("[role=menu]").Should().BeEmpty();
        JSInterop.VerifyInvoke("mastermindTheme.set").Arguments.Should().Equal("game-night");
    }

    [Fact]
    public void Should_KeepTheGameRunningOnTheThemeItHas_When_TheThemeCannotBeApplied()
    {
        JSInterop.Setup<string?>("mastermindTheme.current").SetResult("classic");
        JSInterop.Setup<string?>("mastermindTheme.set", _ => true).SetException(new JSException("Script not loaded."));
        JSInterop.SetupVoid("mastermindTheme.watch", _ => true).SetVoidResult();
        var cut = Render<ThemePicker>();
        cut.Find(".theme-picker-button").Click();

        var choose = () => cut.FindAll("[role=menuitemradio]")[1].Click();

        choose.Should().NotThrow();
        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Classic");
        _currentTheme.Id.Should().Be("classic");
    }

    // A theme.js that doesn't know the theme leaves the page as it was; the menu shows
    // what the page has, not what was asked for.
    private IRenderedComponent<ThemePicker> RenderWhereHighContrastAnswers(string? applied)
    {
        JSInterop.Setup<string?>("mastermindTheme.current").SetResult("walnut");
        JSInterop.Setup<string?>("mastermindTheme.set", "high-contrast").SetResult(applied);
        JSInterop.SetupVoid("mastermindTheme.watch", _ => true).SetVoidResult();
        return Render<ThemePicker>();
    }

    [Theory]
    [InlineData("walnut")]
    [InlineData(null)]
    [InlineData("sepia")]
    public void Should_ShowTheThemeThePageKept_When_TheChosenThemeIsNotApplied(string? applied)
    {
        var cut = RenderWhereHighContrastAnswers(applied);
        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menuitemradio]")[6].Click();

        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Walnut");
        _currentTheme.Id.Should().Be("walnut");
    }

    [Fact]
    public void Should_KeepTheTickOnTheThemeThePageKept_When_TheChosenThemeIsNotApplied()
    {
        var cut = RenderWhereHighContrastAnswers("walnut");
        cut.Find(".theme-picker-button").Click();
        cut.FindAll("[role=menuitemradio]")[6].Click();

        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("aria-checked"))
            .Should().Equal("false", "false", "true", "false", "false", "false", "false");
    }

    // Until the player chooses, the page follows the device between light and dark.
    [Fact]
    public async Task Should_ShowTheNewTheme_When_ThePageFollowsTheDevice()
    {
        var cut = RenderWith("classic");

        await ReportThemeAppliedAsync(cut, "game-night");

        cut.WaitForAssertion(() => cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Game night"));
        _currentTheme.Id.Should().Be("game-night");
    }

    // theme.js answers with whatever the page has, which may be nothing it knows.
    [Theory]
    [InlineData(null)]
    [InlineData("sepia")]
    public async Task Should_KeepTheThemeOnShow_When_ThePageReportsAThemeTheMenuDoesNotKnow(string? id)
    {
        var cut = RenderWith("walnut");

        await ReportThemeAppliedAsync(cut, id);

        cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Walnut");
        _currentTheme.Id.Should().Be("walnut");
    }

    // Closed while it is still reading the theme, the menu must not start listening
    // afterwards: nothing would ever stop that listener.
    [Fact]
    public async Task Should_NotStartListening_When_ClosedBeforeTheThemeIsRead()
    {
        var read = JSInterop.Setup<string?>("mastermindTheme.current");
        JSInterop.SetupVoid("mastermindTheme.watch", _ => true).SetVoidResult();
        Render<ThemePicker>();

        await DisposeComponentsAsync();
        read.SetResult("classic");

        // The read resumes on the renderer's dispatcher; this waits behind it.
        await Renderer.Dispatcher.InvokeAsync(() => { });
        JSInterop.VerifyInvoke("mastermindTheme.current");
        JSInterop.VerifyNotInvoke("mastermindTheme.watch");
    }

    [Fact]
    public async Task Should_StopListening_When_Closed()
    {
        var cut = RenderWith("classic");
        cut.WaitForAssertion(() => JSInterop.VerifyInvoke("mastermindTheme.watch"));

        await DisposeComponentsAsync();

        JSInterop.VerifyInvoke("mastermindTheme.unwatch");
    }

    // The renderer catches what a closing component throws, so that is where to look.
    [Fact]
    public async Task Should_CloseQuietly_When_TheBrowserHasDisconnected()
    {
        var cut = RenderWith("classic");
        JSInterop.SetupVoid("mastermindTheme.unwatch").SetException(new JSDisconnectedException("The browser has gone."));
        cut.WaitForAssertion(() => JSInterop.VerifyInvoke("mastermindTheme.watch"));

        await DisposeComponentsAsync();

        JSInterop.VerifyInvoke("mastermindTheme.unwatch");
        Renderer.UnhandledException.IsCompleted.Should().BeFalse();
    }

    // theme.js cancels only the keys the menu handles; F5, Ctrl+F and zoom still work.
    [Fact]
    public void Should_LeaveKeysToTheBrowser_When_TheMenuIsOpen()
    {
        var cut = RenderWith("classic");

        cut.Find(".theme-picker-button").Click();

        cut.Find("[role=menu]").Attributes.Select(attribute => attribute.Name)
            .Should().NotContain(name => name.Contains("preventdefault", System.StringComparison.OrdinalIgnoreCase));
    }
}
