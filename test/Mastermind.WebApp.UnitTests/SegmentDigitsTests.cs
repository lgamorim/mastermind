using System;
using System.Linq;
using Bunit;
using FluentAssertions;
using Mastermind.WebApp.Components;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class SegmentDigitsTests : BunitContext
{
    private IRenderedComponent<SegmentDigits> RenderWith(int value) =>
        Render<SegmentDigits>(parameters => parameters.Add(digits => digits.Value, value));

    private static string LitSegments(AngleSharp.Dom.IElement digit) =>
        string.Concat(digit.QuerySelectorAll("[data-segment].lit").Select(segment => segment.GetAttribute("data-segment")));

    [Theory]
    [InlineData(0, "abcdef")]
    [InlineData(1, "bc")]
    [InlineData(2, "abdeg")]
    [InlineData(3, "abcdg")]
    [InlineData(4, "bcfg")]
    [InlineData(5, "acdfg")]
    [InlineData(6, "acdefg")]
    [InlineData(7, "abc")]
    [InlineData(8, "abcdefg")]
    [InlineData(9, "abcdfg")]
    public void Should_LightTheSegmentsOfTheDigit_When_GivenASingleFigure(int value, string lit)
    {
        var cut = RenderWith(value);

        LitSegments(cut.Find(".segment-digit")).Should().Be(lit);
    }

    // An SVG with no size of its own fills its container, so without the stylesheet
    // (an old copy cached, say) each digit would cover the board.
    [Fact]
    public void Should_GiveEachDigitASizeOfItsOwn_When_Rendered()
    {
        var cut = RenderWith(10);

        cut.FindAll(".segment-digit").Select(digit => (digit.GetAttribute("width"), digit.GetAttribute("height")))
            .Should().Equal(("7", "12"), ("7", "12"));
    }

    [Fact]
    public void Should_DrawEverySegmentOfEachDigit_When_Rendered()
    {
        var cut = RenderWith(7);

        cut.FindAll(".segment-digit [data-segment]").Select(segment => segment.GetAttribute("data-segment"))
            .Should().Equal("a", "b", "c", "d", "e", "f", "g");
    }

    [Fact]
    public void Should_DrawOneDigitPerFigure_When_TheNumberHasTwo()
    {
        var cut = RenderWith(10);

        var digits = cut.FindAll(".segment-digit");
        digits.Should().HaveCount(2);
        LitSegments(digits[0]).Should().Be("bc");
        LitSegments(digits[1]).Should().Be("abcdef");
    }

    [Fact]
    public void Should_HideTheDrawingFromScreenReaders_When_Rendered()
    {
        var cut = RenderWith(3);

        cut.Find(".segment-digits").GetAttribute("aria-hidden").Should().Be("true");
    }

    [Fact]
    public void Should_Throw_When_TheNumberIsNegative()
    {
        var render = () => RenderWith(-1);

        render.Should().Throw<ArgumentOutOfRangeException>();
    }
}
