using Bunit;
using FluentAssertions;
using Mastermind.WebApp.Layout;
using Mastermind.WebApp.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class MainLayoutTests : BunitContext
{
    public MainLayoutTests()
    {
        JSInterop.Setup<string?>("mastermindTheme.current").SetResult("classic");
        JSInterop.SetupVoid("mastermindTheme.watch", _ => true).SetVoidResult();
        Services.AddSingleton(new CurrentTheme());
    }

    [Fact]
    public void Should_OfferTheThemeMenuInTheFooter_When_Rendered()
    {
        var cut = Render<MainLayout>(parameters => parameters
            .Add(layout => layout.Body, (RenderFragment)(builder => builder.AddContent(0, "The page"))));

        cut.FindAll("footer .theme-picker-button").Should().ContainSingle();
    }

    [Fact]
    public void Should_ShowTheAppVersion_When_Rendered()
    {
        var cut = Render<MainLayout>(parameters => parameters
            .Add(layout => layout.Body, (RenderFragment)(builder => builder.AddContent(0, "The page"))));

        cut.Find(".app-version").TextContent.Should().Be($"Version {AppVersion.Current}");
    }

    [Fact]
    public void Should_RenderThePage_When_Rendered()
    {
        var cut = Render<MainLayout>(parameters => parameters
            .Add(layout => layout.Body, (RenderFragment)(builder => builder.AddContent(0, "The page"))));

        cut.Markup.Should().Contain("The page");
    }
}
