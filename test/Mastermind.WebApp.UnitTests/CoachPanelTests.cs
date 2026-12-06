using System.Linq;
using Bunit;
using FluentAssertions;
using Mastermind.Core;
using Mastermind.WebApp.Components;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class CoachPanelTests : BunitContext
{
    private IRenderedComponent<CoachPanel> RenderWith(params CoachNote[] notes) =>
        Render<CoachPanel>(parameters => parameters.Add(panel => panel.Notes, notes));

    [Fact]
    public void Should_SayHowManyCodesArePossible_When_NoGuessHasBeenPlayed()
    {
        var cut = RenderWith();

        cut.Find(".coach-count").TextContent.Should().Be("1,296 codes are possible.");
    }

    [Fact]
    public void Should_SayHowManyCodesStillFit_When_GuessesHaveBeenPlayed()
    {
        var cut = RenderWith(new CoachNote(1, 256, null), new CoachNote(2, 44, null));

        cut.Find(".coach-count").TextContent.Should().Be("44 codes still fit the feedback.");
    }

    [Fact]
    public void Should_UseTheSingular_When_OneCodeFits()
    {
        var cut = RenderWith(new CoachNote(1, 1, null));

        cut.Find(".coach-count").TextContent.Should().Be("1 code still fits the feedback.");
    }

    [Fact]
    public void Should_ExplainTheContradiction_When_TheLatestGuessCouldNotHaveBeenTheCode()
    {
        var cut = RenderWith(new CoachNote(1, 500, null), new CoachNote(2, 192, 1));

        cut.Find(".coach-warning").TextContent.Should()
            .Be("Guess 2 couldn't have been the code because it contradicts the feedback on guess 1.");
    }

    // Each flagged row's reason stays on screen, not only in the row number's tooltip,
    // which no keyboard or touch can reach.
    [Fact]
    public void Should_WarnAboutEveryContradictedGuess_When_SeveralCouldNotHaveBeenTheCode()
    {
        var cut = RenderWith(new CoachNote(1, 500, null), new CoachNote(2, 192, 1), new CoachNote(3, 12, null), new CoachNote(4, 3, 2));

        cut.FindAll(".coach-warning").Select(warning => warning.TextContent).Should().Equal(
            "Guess 2 couldn't have been the code because it contradicts the feedback on guess 1.",
            "Guess 4 couldn't have been the code because it contradicts the feedback on guess 2.");
    }

    [Fact]
    public void Should_KeepTheCountForScreenReadersOnly_When_Rendered()
    {
        var cut = RenderWith(new CoachNote(1, 256, null));

        // The Coach button shows the count; the sentence stays here so each new count is announced.
        cut.Find(".coach-count").ClassList.Should().Contain("visually-hidden");
    }

    // The page's live region around the panel announces it: a region of its own would be
    // added already filled when the coach is switched on, which screen readers miss.
    [Fact]
    public void Should_LeaveTheAnnouncingToThePage_When_Rendered()
    {
        var cut = RenderWith(new CoachNote(1, 256, null));

        cut.Find(".coach").HasAttribute("role").Should().BeFalse();
    }
}
