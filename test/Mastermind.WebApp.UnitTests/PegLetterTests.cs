using System;
using FluentAssertions;
using Mastermind.Core;
using Mastermind.WebApp.Components;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class PegLetterTests
{
    [Theory]
    [InlineData(CodePeg.Red, "R")]
    [InlineData(CodePeg.Blue, "B")]
    [InlineData(CodePeg.Yellow, "Y")]
    [InlineData(CodePeg.Green, "G")]
    [InlineData(CodePeg.White, "W")]
    [InlineData(CodePeg.Black, "K")]
    public void Should_GiveTheColorsLetter_When_GivenAColor(CodePeg peg, string letter)
    {
        var result = PegLetter.For(peg);

        result.Should().Be(letter);
    }

    [Fact]
    public void Should_ThrowArgumentOutOfRangeException_When_GivenAnUndefinedColor()
    {
        var undefined = (CodePeg)99;

        var act = () => PegLetter.For(undefined);

        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("peg");
    }
}
