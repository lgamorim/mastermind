using FluentAssertions;
using Mastermind.WebApp.Services;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class CurrentThemeTests
{
    [Fact]
    public void Should_KnowNoTheme_When_NothingHasSetOne()
    {
        var theme = new CurrentTheme();

        theme.Id.Should().BeNull();
    }

    [Fact]
    public void Should_HoldTheThemeAndSaySo_When_ANewThemeIsSet()
    {
        var theme = new CurrentTheme();
        var changes = 0;
        theme.Changed += () => changes++;

        theme.Set("electronic");

        theme.Id.Should().Be("electronic");
        changes.Should().Be(1);
    }

    [Fact]
    public void Should_StayQuiet_When_TheSameThemeIsSetAgain()
    {
        var theme = new CurrentTheme();
        theme.Set("walnut");
        var changes = 0;
        theme.Changed += () => changes++;

        theme.Set("walnut");

        changes.Should().Be(0);
    }

    // Electronic draws black key pegs as red lights, so the page calls them red there.
    [Fact]
    public void Should_CallBlackKeyPegsRed_When_TheThemeIsElectronic()
    {
        var theme = new CurrentTheme();

        theme.Set("electronic");

        theme.BlackKeyPegWord.Should().Be("red");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("classic")]
    [InlineData("high-contrast")]
    public void Should_CallBlackKeyPegsBlack_When_TheThemeDrawsThemBlack(string? id)
    {
        var theme = new CurrentTheme();
        if (id is not null) theme.Set(id);

        theme.BlackKeyPegWord.Should().Be("black");
    }
}
