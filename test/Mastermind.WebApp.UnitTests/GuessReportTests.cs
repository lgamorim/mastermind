using FluentAssertions;
using Mastermind.Core;
using Mastermind.WebApp.Components;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class GuessReportTests
{
    [Fact]
    public void Should_NameEachColorInOrder_When_DescribingACode()
    {
        var colors = GuessReport.Colors([CodePeg.White, CodePeg.Black, CodePeg.Red, CodePeg.Red]);

        colors.Should().Be("White, Black, Red, Red");
    }

    [Theory]
    [InlineData(0, 0, "No key pegs")]
    [InlineData(1, 0, "1 black key peg")]
    [InlineData(4, 0, "4 black key pegs")]
    [InlineData(0, 1, "1 white key peg")]
    [InlineData(0, 3, "3 white key pegs")]
    [InlineData(1, 2, "1 black key peg and 2 white key pegs")]
    [InlineData(2, 1, "2 black key pegs and 1 white key peg")]
    public void Should_CountEachKindOfKeyPeg_When_DescribingFeedback(int black, int white, string expected)
    {
        var keyPegs = GuessReport.KeyPegs(new Response(black, white), "black");

        keyPegs.Should().Be(expected);
    }

    // Electronic draws black key pegs as red lights.
    [Fact]
    public void Should_CallBlackKeyPegsByTheGivenWord_When_TheThemeDrawsThemInAnotherColor()
    {
        var keyPegs = GuessReport.KeyPegs(new Response(1, 2), "red");

        keyPegs.Should().Be("1 red key peg and 2 white key pegs");
    }

    [Fact]
    public void Should_GiveTheColorsThenTheFeedback_When_DescribingAGuess()
    {
        var report = GuessReport.Describe([CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green], new Response(1, 2), "black");

        report.Should().Be("Red, Blue, Yellow, Green. 1 black key peg and 2 white key pegs.");
    }
}
