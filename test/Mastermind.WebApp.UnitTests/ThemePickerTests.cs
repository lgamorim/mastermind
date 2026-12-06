using System.Linq;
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

    private IRenderedComponent<ThemePicker> RenderWith(string? theme)
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult(theme);
        JSInterop.SetupVoid("mastermindTheme.set", _ => true).SetVoidResult();
        var cut = Render<ThemePicker>();
        cut.WaitForAssertion(() => cut.Find(".theme-picker-button").Should().NotBeNull());
        return cut;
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
        JSInterop.Setup<string?>("mastermindTheme.get").SetException(new JSException("Script not loaded."));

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

    [Fact]
    public void Should_TickTheThemeOnScreen_When_Opened()
    {
        var cut = RenderWith("game-night");
        cut.WaitForAssertion(() => cut.Find(".theme-picker-button").TextContent.Trim().Should().Be("Theme: Game night"));

        cut.Find(".theme-picker-button").Click();

        cut.FindAll("[role=menuitemradio]").Select(item => item.GetAttribute("aria-checked"))
            .Should().Equal("false", "true", "false", "false", "false", "false", "false");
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
    public void Should_KeepTheGameRunning_When_TheThemeCannotBeApplied()
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult("classic");
        JSInterop.SetupVoid("mastermindTheme.set", _ => true).SetException(new JSException("Script not loaded."));
        var cut = Render<ThemePicker>();
        cut.Find(".theme-picker-button").Click();

        var choose = () => cut.FindAll("[role=menuitemradio]")[1].Click();

        choose.Should().NotThrow();
    }
}
