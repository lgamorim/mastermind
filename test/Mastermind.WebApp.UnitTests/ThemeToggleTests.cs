using Bunit;
using FluentAssertions;
using Mastermind.WebApp.Components;
using Microsoft.JSInterop;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class ThemeToggleTests : BunitContext
{
    [Theory]
    [InlineData("light", "Theme: Light")]
    [InlineData("dark", "Theme: Dark")]
    public void Should_ShowTheThemeOnScreen_When_Rendered(string theme, string label)
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult(theme);

        var cut = Render<ThemeToggle>();

        cut.WaitForAssertion(() => cut.Find(".theme-toggle").TextContent.Should().Be(label));
    }

    [Theory]
    [InlineData("system")]
    [InlineData("sepia")]
    [InlineData("")]
    [InlineData(null)]
    public void Should_ShowLight_When_TheThemeIsUnknown(string? theme)
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult(theme);

        var cut = Render<ThemeToggle>();

        cut.Find(".theme-toggle").TextContent.Should().Be("Theme: Light");
    }

    [Fact]
    public void Should_ShowLight_When_TheThemeCannotBeRead()
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetException(new JSException("Script not loaded."));

        var cut = Render<ThemeToggle>();

        cut.Find(".theme-toggle").TextContent.Should().Be("Theme: Light");
    }

    [Theory]
    [InlineData("light", "Theme: Dark", "dark")]
    [InlineData("dark", "Theme: Light", "light")]
    public void Should_SwitchToTheOtherTheme_When_Clicked(string theme, string label, string applied)
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult(theme);
        JSInterop.SetupVoid("mastermindTheme.set", _ => true).SetVoidResult();
        var cut = Render<ThemeToggle>();

        cut.Find(".theme-toggle").Click();

        cut.Find(".theme-toggle").TextContent.Should().Be(label);
        JSInterop.VerifyInvoke("mastermindTheme.set").Arguments.Should().Equal(applied);
    }

    [Fact]
    public void Should_ComeBackToTheFirstTheme_When_ClickedTwice()
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult("dark");
        JSInterop.SetupVoid("mastermindTheme.set", _ => true).SetVoidResult();
        var cut = Render<ThemeToggle>();

        cut.Find(".theme-toggle").Click();
        cut.Find(".theme-toggle").Click();

        cut.Find(".theme-toggle").TextContent.Should().Be("Theme: Dark");
        JSInterop.VerifyInvoke("mastermindTheme.set", calledTimes: 2)[1].Arguments.Should().Equal("dark");
    }

    [Fact]
    public void Should_KeepTheGameRunning_When_TheThemeCannotBeApplied()
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult("light");
        JSInterop.SetupVoid("mastermindTheme.set", _ => true).SetException(new JSException("Script not loaded."));
        var cut = Render<ThemeToggle>();

        var click = () => cut.Find(".theme-toggle").Click();

        click.Should().NotThrow();
    }

    [Fact]
    public void Should_SayWhatClickingDoes_When_Rendered()
    {
        JSInterop.Setup<string?>("mastermindTheme.get").SetResult("light");

        var cut = Render<ThemeToggle>();

        cut.Find(".theme-toggle").GetAttribute("title").Should().Be("Switch between light and dark");
    }
}
