using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Bunit.TestDoubles;
using FluentAssertions;
using Mastermind.Core;
using Mastermind.WebApp.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NSubstitute;
using Xunit;
using Game = Mastermind.WebApp.Pages.Game;

namespace Mastermind.WebApp.UnitTests;

public class GameTests : BunitContext
{
    private const string SavedGameKey = "mastermind.savedGame.v1";
    private const string StatsKey = "mastermind.stats.v1";
    private const string DailyKey = "mastermind.daily.v1";
    private const string CoachKey = "mastermind.coach.v1";

    // 3 November 2026: daily puzzle #9, counting 26 October as #1.
    private static readonly DateOnly Today = new(2026, 11, 3);

    private static readonly CodePeg[] SecretCode = [CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green];

    // Production by default, as the published site runs: `dotnet publish` leaves the
    // environment out of the build, so WebAssembly falls back to Production.
    private readonly BunitWebAssemblyHostEnvironment _hostEnvironment = new() { Environment = "Production" };

    private readonly FixedTimeProvider _clock = new()
    {
        UtcNow = new DateTimeOffset(2026, 11, 3, 12, 0, 0, TimeSpan.Zero),
        Zone = TimeZoneInfo.Utc,
    };

    private readonly CurrentTheme _currentTheme = new();

    public GameTests()
    {
        var secretCodeGenerator = Substitute.For<ISecretCodeGenerator>();
        secretCodeGenerator.Generate(Arg.Any<int>()).Returns(SecretCode);
        Services.AddSingleton(secretCodeGenerator);
        Services.AddSingleton<GameStateService>();
        Services.AddSingleton<IWebAssemblyHostEnvironment>(_hostEnvironment);
        Services.AddSingleton<GameStorage>();
        Services.AddSingleton<TimeProvider>(_clock);
        Services.AddSingleton(_currentTheme);

        // Loose: unplanned localStorage calls succeed with defaults, so getItem
        // finds no save and setItem is accepted. Persistence tests set up the
        // calls they care about explicitly.
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void Should_OpenABoardReadyToPlay_When_ThePageFirstRenders()
    {
        var cut = Render<Game>();

        cut.FindAll(".board-row").Should().HaveCount(10);
        cut.FindAll(".board-row.played").Should().BeEmpty();
        cut.FindAll(".drop-zone").Should().HaveCount(4);
        cut.Find(".mode-free").GetAttribute("aria-pressed").Should().Be("true");
    }

    [Fact]
    public void Should_DrawEachRowNumberAsSegmentDigitsBesideItsFigure_When_ThePageRenders()
    {
        var cut = Render<Game>();

        var numbers = cut.FindAll(".row-number");
        var firstFigure = numbers[0].QuerySelector(".row-number-figure")?.TextContent;
        var lastFigure = numbers[9].QuerySelector(".row-number-figure")?.TextContent;
        firstFigure.Should().Be("1");
        lastFigure.Should().Be("10");
        numbers[0].QuerySelectorAll(".segment-digits .segment-digit").Should().HaveCount(1);
        numbers[9].QuerySelectorAll(".segment-digits .segment-digit").Should().HaveCount(2);
    }

    [Fact]
    public void Should_LetterEachPaletteColorWithoutSpeakingIt_When_ThePageRenders()
    {
        var cut = Render<Game>();

        var letters = cut.FindAll(".palette-peg .peg-letter");

        letters.Select(letter => letter.TextContent).Should().Equal("R", "B", "Y", "G", "W", "K");
        letters.Should().OnlyContain(letter => letter.GetAttribute("aria-hidden") == "true");
    }

    [Fact]
    public void Should_LetterAPlacedPegButNotAnEmptyHole_When_AColorIsPlaced()
    {
        var cut = Render<Game>();

        cut.FindAll(".palette-peg")[(int)CodePeg.Green].Click();
        cut.FindAll(".drop-zone")[0].Click();

        var slots = cut.FindAll(".drop-zone");
        var placed = slots[0].QuerySelector(".peg-letter")?.TextContent;
        placed.Should().Be("G");
        slots[1].QuerySelector(".peg-letter").Should().BeNull();
    }

    [Fact]
    public void Should_LetterEachPegOfAPlayedGuess_When_TheGuessIsPlayed()
    {
        var cut = Render<Game>();

        PlayGuess(cut, [CodePeg.White, CodePeg.Black, CodePeg.Red, CodePeg.Blue]);

        cut.Find(".board-row.played").QuerySelectorAll(".peg-hole .peg-letter").Select(letter => letter.TextContent)
            .Should().Equal("W", "K", "R", "B");
    }

    [Fact]
    public void Should_LetterTheRevealedCode_When_TheGameEnds()
    {
        var cut = Render<Game>();

        PlayGuess(cut, SecretCode);

        cut.FindAll(".shield .peg-letter").Select(letter => letter.TextContent).Should().Equal("R", "B", "Y", "G");
    }

    [Fact]
    public void Should_ReadTheTitleAsMastermind_When_AScreenReaderReachesIt()
    {
        var cut = Render<Game>();

        var spoken = cut.Find("h1.game-title > .visually-hidden");
        var drawn = cut.Find("h1.game-title > .game-title-mark");

        spoken.TextContent.Should().Be("Mastermind");
        drawn.GetAttribute("aria-hidden").Should().Be("true");
    }

    [Fact]
    public void Should_DotTheTitlesIWithAPeg_When_ThePageRenders()
    {
        var cut = Render<Game>();

        var mark = cut.Find("h1.game-title > .game-title-mark");
        var peggedLetter = cut.Find(".game-title-mark > .game-title-peg");

        // A dotless i (U+0131), so the peg is the only dot the letter has.
        mark.TextContent.Should().Be("Masterm\u0131nd");
        peggedLetter.TextContent.Should().Be("\u0131");
    }

    [Fact]
    public void Should_FinishTheCodeAfterTheTitle_When_ThePageRenders()
    {
        var cut = Render<Game>();

        var pegs = cut.FindAll(".game-title-mark > .game-title-code > span");

        // With the red peg dotting the i, the title reads as a four-peg code.
        pegs.Select(peg => peg.ClassName).Should().Equal("peg--blue", "peg--yellow", "peg--green");
    }

    [Fact]
    public void Should_PutHowToPlayBeforeCoach_When_ThePageRenders()
    {
        var cut = Render<Game>();

        var controls = cut.FindAll(".options-end > .coach-toggle, .options-end > .btn-help");

        controls.Select(control => control.ClassList.First()).Should().Equal("btn-help", "coach-toggle");
    }

    [Fact]
    public void Should_FocusNothing_When_TheAppOpensOnTheGame()
    {
        Render<App>();

        // Blazor moves focus through this JS function; the page opens like any other, with none.
        JSInterop.Invocations.Should().NotContain(call => call.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Should_NotSaveTheFirstGame_When_ThePageOpensWithNoSavedGame()
    {
        var cut = Render<Game>();

        // Saving the board the page opened with would overwrite a save still loading.
        WaitForTheSavedStateToLoad(cut);
        JSInterop.Invocations["localStorage.setItem"].Should().BeEmpty();
    }

    // The board is drawn before the saved state arrives; a saved game that loads late still
    // replaces the first game, which nothing could have been played in meanwhile.
    [Fact]
    public async Task Should_RestoreTheSavedGame_When_ItLoadsAfterThePageHasRendered()
    {
        var pendingLoad = JSInterop.Setup<string?>("localStorage.getItem", SavedGameKey);
        var cut = Render<Game>();

        pendingLoad.SetResult("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Yellow","White","White"],["Red","Red","Red","Red"]],"revealSecretFromStart":false}""");
        // The page resumes after the load on the renderer's dispatcher; queue behind
        // it so the assertion sees the outcome rather than racing it.
        await cut.InvokeAsync(() => { });

        cut.FindAll(".board-row.played").Should().HaveCount(2);
    }

    // Anything played before the saved state arrives would be overwritten by it, or would
    // overwrite it: a result wiping the stored stats, New Game dropping a saved game
    // without its loss, Evil discarding the saved Evil game, pegs wiped by a late restore.
    [Fact]
    public void Should_DisableEveryWayToPlay_When_TheSavedStateIsStillLoading()
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey); // never answers

        var cut = Render<Game>();

        cut.Find(".btn-new-game").HasAttribute("disabled").Should().BeTrue();
        cut.FindAll(".mode-switch button").Should().HaveCount(3).And.OnlyContain(button => button.HasAttribute("disabled"));
        cut.FindAll(".drop-zone").Should().HaveCount(4).And.OnlyContain(slot => slot.HasAttribute("disabled"));
        cut.FindAll(".palette-peg").Should().HaveCount(6).And.OnlyContain(peg => peg.HasAttribute("disabled"));
    }

    // Empty stats shown while the stored ones load would flash the wrong numbers.
    [Fact]
    public void Should_HideTheStats_When_TheyAreStillLoading()
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey); // never answers

        var cut = Render<Game>();

        cut.Find(".stats-area").HasAttribute("hidden").Should().BeTrue();
    }

    [Fact]
    public async Task Should_EnablePlayAndShowTheStats_When_TheSavedStateHasLoaded()
    {
        var pendingLoad = JSInterop.Setup<string?>("localStorage.getItem", StatsKey);
        var cut = Render<Game>();

        pendingLoad.SetResult("""{"gamesPlayed":7,"wins":5,"currentStreak":2,"maxStreak":3,"winsByGuessCount":[0,1,2,1,1,0,0,0,0,0]}""");
        await cut.InvokeAsync(() => { });

        cut.Find(".btn-new-game").HasAttribute("disabled").Should().BeFalse();
        cut.FindAll(".mode-switch button").Should().OnlyContain(button => !button.HasAttribute("disabled"));
        cut.FindAll(".drop-zone").Should().OnlyContain(slot => !slot.HasAttribute("disabled"));
        cut.FindAll(".palette-peg").Should().OnlyContain(peg => !peg.HasAttribute("disabled"));
        cut.Find(".stats-area").HasAttribute("hidden").Should().BeFalse();
        PlayedTile(cut).Should().Be("7");
    }

    // A first visit restores nothing, and the page must still unlock once the load ends.
    [Fact]
    public async Task Should_EnablePlayAndShowTheStats_When_NothingIsSaved()
    {
        var cut = Render<Game>();

        await cut.InvokeAsync(() => { });

        cut.Find(".btn-new-game").HasAttribute("disabled").Should().BeFalse();
        cut.FindAll(".mode-switch button").Should().OnlyContain(button => !button.HasAttribute("disabled"));
        cut.FindAll(".drop-zone").Should().OnlyContain(slot => !slot.HasAttribute("disabled"));
        cut.FindAll(".palette-peg").Should().OnlyContain(peg => !peg.HasAttribute("disabled"));
        cut.Find(".stats-area").HasAttribute("hidden").Should().BeFalse();
        PlayedTile(cut).Should().Be("0");
    }

    [Fact]
    public void Should_RenderEveryBoardRow_When_ANewGameStarts()
    {
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        cut.FindAll(".board-row").Should().HaveCount(10);
        cut.FindAll(".drop-zone").Should().HaveCount(4);
    }

    [Fact]
    public void Should_FillTheSlot_When_APaletteColorIsDropped()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();

        cut.FindAll(".drop-zone")[0].ClassList.Should().Contain("peg--red");
    }

    [Fact]
    public void Should_KeepTheHighlight_When_TheDragMovesOnToTheNextSlot()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();

        // Browsers fire dragenter on the slot being entered before dragleave on
        // the one being left, so the stale leave must not clear the new slot.
        cut.FindAll(".drop-zone")[0].DragEnter();
        cut.FindAll(".drop-zone")[1].DragEnter();
        cut.FindAll(".drop-zone")[0].DragLeave();

        cut.FindAll(".drop-zone")[1].ClassList.Should().Contain("drag-over");
    }

    [Fact]
    public void Should_DropTheHighlight_When_TheDragLeavesTheHighlightedSlot()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].DragEnter();

        cut.FindAll(".drop-zone")[0].DragLeave();

        cut.FindAll(".drop-zone")[0].ClassList.Should().NotContain("drag-over");
    }

    [Fact]
    public void Should_ClearTheSlot_When_AFilledSlotIsClicked()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();

        cut.FindAll(".drop-zone")[0].Click();

        cut.FindAll(".drop-zone")[0].ClassList.Should().NotContain("peg--red");
    }

    [Fact]
    public void Should_RenderSlotsAndPaletteAsButtons_When_AGameIsInProgress()
    {
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        // Buttons are focusable and activate on Enter/Space, so the board stays
        // operable without a mouse -- and without a drag-capable pointer.
        cut.FindAll(".drop-zone").Should().OnlyContain(slot => slot.NodeName == "BUTTON");
        cut.FindAll(".palette-peg").Should().OnlyContain(peg => peg.NodeName == "BUTTON");
    }

    [Fact]
    public void Should_FillTheSlot_When_AColorIsSelectedAndTheSlotIsTapped()
    {
        // Touch browsers never emit HTML5 drag events, so tapping has to be a
        // complete path from palette to board on its own.
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].Click();
        cut.FindAll(".drop-zone")[0].Click();

        cut.FindAll(".drop-zone")[0].ClassList.Should().Contain("peg--red");
    }

    [Fact]
    public void Should_KeepTheColorSelected_When_FillingEverySlotByTapping()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].Click();
        for (var slot = 0; slot < SecretCode.Length; slot++)
        {
            cut.FindAll(".drop-zone")[slot].Click();
        }

        cut.Find(".btn-submit").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Should_MarkThePaletteColorAsPressed_When_ItIsSelected()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].Click();

        cut.FindAll(".palette-peg")[0].GetAttribute("aria-pressed").Should().Be("true");
        cut.FindAll(".palette-peg")[1].GetAttribute("aria-pressed").Should().Be("false");
    }

    [Fact]
    public void Should_DeselectTheColor_When_TheSelectedPaletteColorIsTappedAgain()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].Click();

        cut.FindAll(".palette-peg")[0].Click();

        // Deselecting puts tapping back into clear-the-slot mode.
        cut.FindAll(".palette-peg")[0].GetAttribute("aria-pressed").Should().Be("false");
    }

    [Fact]
    public void Should_ReplaceTheColor_When_AFilledSlotIsTappedWithAColorSelected()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].Click();
        cut.FindAll(".drop-zone")[0].Click();

        cut.FindAll(".palette-peg")[1].Click();
        cut.FindAll(".drop-zone")[0].Click();

        cut.FindAll(".drop-zone")[0].ClassList.Should().Contain("peg--blue");
        cut.FindAll(".drop-zone")[0].ClassList.Should().NotContain("peg--red");
    }

    [Fact]
    public void Should_LabelEachSlotWithItsContents_When_ThePegsAreRead()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].Click();

        cut.FindAll(".drop-zone")[0].Click();

        cut.FindAll(".drop-zone")[0].GetAttribute("aria-label").Should().Contain("Red");
        cut.FindAll(".drop-zone")[1].GetAttribute("aria-label").Should().Contain("empty");
    }

    [Fact]
    public void Should_DisableSubmit_When_NotEverySlotIsFilled()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();

        cut.Find(".btn-submit").HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Should_EnableSubmit_When_EverySlotIsFilled()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].DragStart();
        for (var slot = 0; slot < SecretCode.Length; slot++)
        {
            cut.FindAll(".drop-zone")[slot].Drop();
        }

        cut.Find(".btn-submit").HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Should_ReportAnErrorInsteadOfThrowing_When_SubmitRunsWithAnEmptySlot()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop(); // only one of the four slots is filled

        cut.Find(".btn-submit").Click();

        cut.Find(".submit-error").TextContent.Should().NotBeNullOrWhiteSpace();
        cut.FindAll(".board-row.played").Should().BeEmpty();
    }

    [Fact]
    public void Should_MarkTheSubmitErrorAsAnAlert_When_ItIsShown()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();

        cut.Find(".btn-submit").Click();

        // role="alert" makes a screen reader announce the message when it
        // appears; sighted users already see it next to the button.
        cut.Find(".submit-error").GetAttribute("role").Should().Be("alert");
    }

    [Fact]
    public void Should_ClearTheSubmitError_When_AColorIsDroppedOnTheBoard()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();
        cut.Find(".btn-submit").Click(); // "fill every hole" error appears

        cut.FindAll(".drop-zone")[1].Drop();

        // The player is fixing the board, so the stale message must not sit
        // next to a Submit that may already be enabled again.
        cut.FindAll(".submit-error").Should().BeEmpty();
    }

    [Fact]
    public void Should_ClearTheSubmitError_When_ASlotIsTapped()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].Click();
        cut.FindAll(".drop-zone")[0].Click();
        cut.Find(".btn-submit").Click(); // "fill every hole" error appears

        cut.FindAll(".drop-zone")[1].Click();

        cut.FindAll(".submit-error").Should().BeEmpty();
    }

    [Fact]
    public void Should_DeselectThePaletteColor_When_AGuessIsSubmitted()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].Click();
        for (var slot = 0; slot < SecretCode.Length; slot++)
        {
            cut.FindAll(".drop-zone")[slot].Click();
        }

        cut.Find(".btn-submit").Click();

        // Submit ends the guess, so the next row starts with a clean slate: no
        // armed color silently turning "tap a hole" into "place last row's color".
        cut.FindAll(".palette-peg")[0].GetAttribute("aria-pressed").Should().Be("false");
    }

    [Fact]
    public void Should_LeaveTheHoleEmpty_When_AHoleIsTappedRightAfterASubmit()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].Click();
        for (var slot = 0; slot < SecretCode.Length; slot++)
        {
            cut.FindAll(".drop-zone")[slot].Click();
        }
        cut.Find(".btn-submit").Click();

        cut.FindAll(".drop-zone")[0].Click();

        cut.FindAll(".drop-zone")[0].ClassList.Should().NotContain("peg--red");
    }

    [Fact]
    public void Should_MarkTheRowPlayedAndOfferTheNext_When_AGuessIsSubmitted()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        for (var slot = 0; slot < SecretCode.Length; slot++)
        {
            cut.FindAll(".drop-zone")[slot].Drop();
        }

        cut.Find(".btn-submit").Click();

        cut.FindAll(".board-row.played").Should().HaveCount(1);
        // The next row takes over as the active one, so its slots are droppable and empty again.
        cut.FindAll(".drop-zone").Should().HaveCount(4);
        cut.FindAll(".drop-zone").Should().OnlyContain(slot => !slot.ClassList.Contains("peg--red"));
    }

    [Fact]
    public void Should_OrderKeyPegsBlackThenWhiteThenEmpty_When_AGuessIsScored()
    {
        // Secret is Red, Blue, Yellow, Green. Guessing Red, Red, Blue, Blue puts Red in the right
        // place once and Blue in the wrong place once — one black peg, one white, two empty.
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();
        cut.FindAll(".drop-zone")[1].Drop();
        cut.FindAll(".palette-peg")[1].DragStart();
        cut.FindAll(".drop-zone")[2].Drop();
        cut.FindAll(".drop-zone")[3].Drop();
        cut.Find(".btn-submit").Click();

        var dots = cut.FindAll(".board-row.played .key-peg-dot")
            .Select(dot => dot.ClassList.Single(name => name != "key-peg-dot"));
        dots.Should().Equal("key-black", "key-white", "key-empty", "key-empty");
    }

    [Fact]
    public void Should_RevealTheSecretCode_When_DebugIsRequestedInDevelopment()
    {
        _hostEnvironment.Environment = "Development";
        RequestDebugMode();
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        var shield = cut.FindAll(".shield-hole")
            .Select(hole => hole.ClassList.Single(name => name != "shield-hole"));
        shield.Should().Equal("peg--red", "peg--blue", "peg--yellow", "peg--green");
    }

    [Fact]
    public void Should_RevealTheFirstGamesSecretCode_When_DebugIsRequestedInDevelopment()
    {
        _hostEnvironment.Environment = "Development";
        RequestDebugMode();

        var cut = Render<Game>();

        var shield = cut.FindAll(".shield-hole")
            .Select(hole => hole.ClassList.Single(name => name != "shield-hole"));
        shield.Should().Equal("peg--red", "peg--blue", "peg--yellow", "peg--green");
    }

    // ?debug is typed by hand, so the usual ways of saying "on" all work.
    [Theory]
    [InlineData("1")]
    [InlineData("yes")]
    [InlineData("on")]
    [InlineData("TRUE")]
    [InlineData("On")]
    public void Should_RevealTheFirstGamesSecretCode_When_DebugIsSwitchedOnInDevelopment(string value)
    {
        _hostEnvironment.Environment = "Development";
        RequestDebugMode(value);

        var cut = Render<Game>();

        var shield = cut.FindAll(".shield-hole")
            .Select(hole => hole.ClassList.Single(name => name != "shield-hole"));
        shield.Should().Equal("peg--red", "peg--blue", "peg--yellow", "peg--green");
    }

    // Any other value leaves debug mode off rather than failing to bind and taking the page down.
    [Theory]
    [InlineData("false")]
    [InlineData("0")]
    [InlineData("no")]
    [InlineData("off")]
    [InlineData("banana")]
    [InlineData("")]
    public void Should_RenderWithTheSecretCodeHidden_When_DebugHasAnyOtherValue(string value)
    {
        _hostEnvironment.Environment = "Development";
        RequestDebugMode(value);

        var cut = Render<Game>();

        cut.FindAll(".shield-hole").Should().HaveCount(4);
        cut.FindAll(".shield-hole").Should().OnlyContain(hole => hole.ClassList.Count() == 1);
    }

    [Theory]
    [InlineData("1")]
    [InlineData("banana")]
    public void Should_RenderWithTheSecretCodeHidden_When_DebugHasAnyValueInProduction(string value)
    {
        RequestDebugMode(value);

        var cut = Render<Game>();

        cut.FindAll(".shield-hole").Should().HaveCount(4);
        cut.FindAll(".shield-hole").Should().OnlyContain(hole => hole.ClassList.Count() == 1);
    }

    [Fact]
    public void Should_HideTheFirstGamesSecretCode_When_DebugIsRequestedInProduction()
    {
        RequestDebugMode();

        var cut = Render<Game>();

        cut.FindAll(".shield-hole").Should().HaveCount(4);
        cut.FindAll(".shield-hole").Should().OnlyContain(hole => hole.ClassList.Count() == 1);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Should_HideTheSecretCode_When_DebugIsRequestedOutsideDevelopment(string environment)
    {
        _hostEnvironment.Environment = environment;
        RequestDebugMode();
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        cut.FindAll(".shield-hole").Should().HaveCount(4);
        cut.FindAll(".shield-hole").Should().OnlyContain(hole => hole.ClassList.Count() == 1);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public void Should_HideTheSecretCode_When_DebugIsNotRequested(string environment)
    {
        _hostEnvironment.Environment = environment;
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        cut.FindAll(".shield-hole").Should().HaveCount(4);
        cut.FindAll(".shield-hole").Should().OnlyContain(hole => hole.ClassList.Count() == 1);
    }

    [Fact]
    public void Should_RestoreTheSavedGame_When_ThePageFirstRenders()
    {
        JSInterop.Setup<string?>("localStorage.getItem", SavedGameKey)
            .SetResult("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Yellow","White","White"]],"revealSecretFromStart":false}""");

        var cut = Render<Game>();

        cut.WaitForAssertion(() => cut.FindAll(".board-row.played").Should().HaveCount(1));
        cut.FindAll(".board-row.played .peg-hole").Select(peg => peg.ClassList.Last())
            .Should().Equal("peg--red", "peg--yellow", "peg--white", "peg--white");
        cut.FindAll(".drop-zone").Should().HaveCount(4);
    }

    [Fact]
    public void Should_KeepTheFirstGame_When_TheSavedGameIsInvalid()
    {
        // Two guesses of the secret: the game ended at the first, so the save cannot be replayed.
        JSInterop.Setup<string?>("localStorage.getItem", SavedGameKey)
            .SetResult("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Blue","Yellow","Green"],["Red","Blue","Yellow","Green"]],"revealSecretFromStart":false}""");

        var cut = Render<Game>();

        WaitForTheSavedStateToLoad(cut);
        cut.FindAll(".board-row.played").Should().BeEmpty();
        cut.FindAll(".drop-zone").Should().HaveCount(4);
    }

    [Fact]
    public void Should_KeepTheFirstGame_When_TheSavedGameHasANullGuess()
    {
        JSInterop.Setup<string?>("localStorage.getItem", SavedGameKey)
            .SetResult("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[null],"revealSecretFromStart":false}""");

        var cut = Render<Game>();

        WaitForTheSavedStateToLoad(cut);
        cut.FindAll(".board-row.played").Should().BeEmpty();
        cut.FindAll(".drop-zone").Should().HaveCount(4);
    }

    [Fact]
    public void Should_SaveTheGame_When_ANewGameStarts()
    {
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        var save = JSInterop.VerifyInvoke("localStorage.setItem");
        save.Arguments[0].Should().Be(SavedGameKey);
        save.Arguments[1].Should().Be("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[],"revealSecretFromStart":false}""");
    }

    [Fact]
    public void Should_SaveTheGuess_When_AGuessIsSubmitted()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.FindAll(".palette-peg")[0].DragStart();
        for (var slot = 0; slot < SecretCode.Length; slot++)
        {
            cut.FindAll(".drop-zone")[slot].Drop();
        }

        cut.Find(".btn-submit").Click();

        var saves = JSInterop.Invocations["localStorage.setItem"];
        saves.Should().HaveCount(2);
        saves[^1].Arguments[1].Should().Be("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Red","Red","Red"]],"revealSecretFromStart":false}""");
    }

    [Fact]
    public void Should_NotSave_When_AGuessIsRejected()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.Find(".btn-submit").Click(); // empty holes: "fill every hole" error, nothing played

        JSInterop.Invocations["localStorage.setItem"].Should().HaveCount(1);
    }

    [Fact]
    public void Should_ShowTheStatsPanel_When_ThePageFirstRenders()
    {
        var cut = Render<Game>();

        cut.FindAll(".stats").Should().HaveCount(1);
        PlayedTile(cut).Should().Be("0");
    }

    [Fact]
    public void Should_CountTheWinAndHighlightItsGuessCount_When_TheCodeIsCracked()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        PlayGuess(cut, SecretCode);

        PlayedTile(cut).Should().Be("1");
        cut.Find(".distribution-row.highlighted").TextContent.Should().Contain("1 guess");
    }

    [Fact]
    public void Should_NotHighlightTheChart_When_AnUncountedDebugGameIsWon()
    {
        _hostEnvironment.Environment = "Development";
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        PlayGuess(cut, SecretCode);
        RequestDebugMode();
        cut.Find(".btn-new-game").Click();

        PlayGuess(cut, SecretCode);

        PlayedTile(cut).Should().Be("1");
        cut.FindAll(".distribution-row.highlighted").Should().BeEmpty();
    }

    // The finished game and the result it recorded go to storage in one write, so neither
    // can be kept without the other.
    [Fact]
    public void Should_SaveTheGameAndTheStatsInOneWrite_When_AGameEnds()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        PlayGuess(cut, SecretCode);

        var write = JSInterop.Invocations["mastermindStorage.setItems"].Should().ContainSingle().Subject;
        write.Arguments[0].Should().BeEquivalentTo(new[]
        {
            new[] { SavedGameKey, """{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Blue","Yellow","Green"]],"revealSecretFromStart":false}""" },
            new[] { StatsKey, """{"gamesPlayed":1,"wins":1,"currentStreak":1,"maxStreak":1,"winsByGuessCount":[1,0,0,0,0,0,0,0,0,0]}""" },
        }, options => options.WithStrictOrdering());
        JSInterop.Invocations["localStorage.setItem"].Should().NotContain(call => (string?)call.Arguments[0] == StatsKey);
    }

    [Fact]
    public void Should_SaveALoss_When_ANewGameAbandonsOneInProgress()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        cut.Find(".btn-new-game").Click();

        var write = JSInterop.Invocations["mastermindStorage.setItems"].Should().ContainSingle().Subject;
        write.Arguments[0].Should().BeEquivalentTo(new[]
        {
            new[] { SavedGameKey, """{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[],"revealSecretFromStart":false}""" },
            new[] { StatsKey, """{"gamesPlayed":1,"wins":0,"currentStreak":0,"maxStreak":0,"winsByGuessCount":[0,0,0,0,0,0,0,0,0,0]}""" },
        }, options => options.WithStrictOrdering());
        PlayedTile(cut).Should().Be("1");
    }

    [Fact]
    public void Should_NotSaveTheStats_When_AGuessLeavesTheGameInProgress()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        JSInterop.Invocations["localStorage.setItem"].Should().NotContain(call => (string?)call.Arguments[0] == StatsKey);
        JSInterop.Invocations["mastermindStorage.setItems"].Should().BeEmpty();
    }

    [Fact]
    public void Should_ShowTheStoredStats_When_ThePageFirstRenders()
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey)
            .SetResult("""{"gamesPlayed":7,"wins":5,"currentStreak":2,"maxStreak":3,"winsByGuessCount":[0,1,2,1,1,0,0,0,0,0]}""");

        var cut = Render<Game>();

        cut.WaitForAssertion(() => PlayedTile(cut).Should().Be("7"));
    }

    [Fact]
    public void Should_IgnoreTheStoredStats_When_TheyAreInconsistent()
    {
        // Five wins out of two games cannot have come from playing.
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey)
            .SetResult("""{"gamesPlayed":2,"wins":5,"currentStreak":0,"maxStreak":0,"winsByGuessCount":[5,0,0,0,0,0,0,0,0,0]}""");

        var cut = Render<Game>();

        WaitForTheSavedStateToLoad(cut);
        PlayedTile(cut).Should().Be("0");
    }

    // Another tab saved a game: the browser reports it, and this tab shows it.
    [Fact]
    public async Task Should_ShowTheGameAnotherTabSaved_When_StorageReportsAChange()
    {
        var storage = UseFakeLocalStorage();
        var cut = Render<Game>();
        storage[SavedGameKey] = """{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Yellow","White","White"]],"revealSecretFromStart":false}""";

        await ReportStorageChangeAsync(cut);

        cut.FindAll(".board-row.played").Should().ContainSingle();
    }

    [Fact]
    public async Task Should_ShowTheStatsAnotherTabSavedAndKeepThePegs_When_OnlyTheStatsChange()
    {
        var storage = UseFakeLocalStorage();
        var cut = Render<Game>();
        cut.FindAll(".palette-peg")[(int)CodePeg.Green].Click();
        cut.FindAll(".drop-zone")[0].Click();
        storage[StatsKey] = """{"gamesPlayed":7,"wins":5,"currentStreak":2,"maxStreak":3,"winsByGuessCount":[0,1,2,1,1,0,0,0,0,0]}""";

        await ReportStorageChangeAsync(cut);

        PlayedTile(cut).Should().Be("7");
        cut.FindAll(".drop-zone")[0].ClassList.Should().Contain("peg--green");
    }

    // Another tab finished today's puzzle; opening Daily here must not offer it afresh.
    [Fact]
    public void Should_OpenTheDailyAnotherTabFinished_When_DailyIsOpened()
    {
        var storage = UseFakeLocalStorage();
        var cut = Render<Game>();
        var code = string.Join(",", DailyPuzzle.SecretCodeFor(Today).Select(peg => $"\"{peg}\""));
        storage[DailyKey] = $$"""{"date":"2026-11-03","guesses":[[{{code}}]]}""";

        cut.Find(".mode-daily").Click();

        cut.Find(".result-banner").ClassList.Should().Contain("result-win");
    }

    // The result goes on top of the stats another tab saved, not over them.
    [Fact]
    public void Should_CountTheResultOnTopOfAnotherTabsStats_When_AGameEnds()
    {
        var storage = UseFakeLocalStorage();
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        storage[StatsKey] = """{"gamesPlayed":7,"wins":5,"currentStreak":2,"maxStreak":3,"winsByGuessCount":[0,1,2,1,1,0,0,0,0,0]}""";

        PlayGuess(cut, SecretCode);

        PlayedTile(cut).Should().Be("8");
        storage[StatsKey].Should().Be("""{"gamesPlayed":8,"wins":6,"currentStreak":3,"maxStreak":3,"winsByGuessCount":[1,1,2,1,1,0,0,0,0,0]}""");
    }

    // The guess was made on a board another tab has since played on; it is not played on
    // top of a game the player has not seen.
    [Fact]
    public void Should_NotSubmitTheGuess_When_AnotherTabPlayedOnInTheGame()
    {
        var storage = UseFakeLocalStorage();
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        storage[SavedGameKey] = """{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["Red","Yellow","White","White"]],"revealSecretFromStart":false}""";

        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        cut.FindAll(".board-row.played .peg-hole").Select(peg => peg.ClassList.Last())
            .Should().Equal("peg--red", "peg--yellow", "peg--white", "peg--white");
        cut.Find(".submit-error").TextContent.Should().Be("This game was played on in another tab, so your guess was not submitted.");
        storage[SavedGameKey].Should().Contain("""[["Red","Yellow","White","White"]]""");
    }

    // Closed while its first load was still running, the page must not start listening
    // afterwards: nothing would ever stop it.
    [Fact]
    public async Task Should_NeverListenForOtherTabs_When_ThePageClosesDuringItsFirstLoad()
    {
        var pendingLoad = JSInterop.Setup<string?>("localStorage.getItem", StatsKey);
        Render<Game>();
        await DisposeComponentsAsync();

        pendingLoad.SetResult(null);
        await Renderer.Dispatcher.InvokeAsync(() => { });

        JSInterop.Invocations["mastermindStorage.watch"].Should().BeEmpty();
    }

    [Fact]
    public async Task Should_StopListeningForOtherTabs_When_ThePageCloses()
    {
        var cut = Render<Game>();
        cut.WaitForAssertion(() => JSInterop.VerifyInvoke("mastermindStorage.watch"));

        await DisposeComponentsAsync();

        JSInterop.VerifyInvoke("mastermindStorage.unwatch");
    }

    // The browser may already be gone when the page closes, taking its listener with it.
    // The renderer catches what a closing component throws, so that is where to look.
    [Fact]
    public async Task Should_CloseQuietly_When_TheBrowserHasDisconnected()
    {
        JSInterop.SetupVoid("mastermindStorage.unwatch").SetException(new JSDisconnectedException("The browser has gone."));
        var cut = Render<Game>();
        cut.WaitForAssertion(() => JSInterop.VerifyInvoke("mastermindStorage.watch"));

        await DisposeComponentsAsync();

        JSInterop.VerifyInvoke("mastermindStorage.unwatch");
        Renderer.UnhandledException.IsCompleted.Should().BeFalse();
    }

    [Fact]
    public void Should_KeepTheCoachOff_When_AGameStarts()
    {
        var cut = Render<Game>();

        cut.Find(".btn-new-game").Click();

        var coach = cut.Find(".coach-toggle");
        coach.GetAttribute("aria-pressed").Should().Be("false");
        coach.TextContent.Trim().Should().Be("Coach");
        cut.FindAll(".coach").Should().BeEmpty();
    }

    [Fact]
    public void Should_ShowHowManyCodesArePossibleOnTheCoachButton_When_ItIsSwitchedOn()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.Find(".coach-toggle").Click();

        var coach = cut.Find(".coach-toggle");
        coach.GetAttribute("aria-pressed").Should().Be("true");
        coach.TextContent.Trim().Should().Be("1,296");
        cut.Find(".coach-count").TextContent.Should().Be("1,296 codes are possible.");
    }

    [Fact]
    public void Should_DescribeWhatTheCoachButtonCounts_When_ItIsSwitchedOn()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();

        cut.Find(".coach-toggle").Click();

        // A bare number would leave screen-reader users and anyone hovering guessing what it
        // counts. The name stays Coach, so it doesn't change with every count.
        var coach = cut.Find(".coach-toggle");
        coach.GetAttribute("aria-label").Should().Be("Coach");
        cut.Find($"#{coach.GetAttribute("aria-describedby")}").TextContent.Should().Be("1,296 codes are possible.");
        coach.GetAttribute("title").Should().Be("1,296 codes are possible.");
    }

    [Fact]
    public void Should_CountDownOnTheCoachButton_When_AGuessIsPlayed()
    {
        // Secret is Red Blue Yellow Green: four Reds score one black, which 500 codes fit
        // (one Red in any of four places, any of the five other colors in the other three).
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.Find(".coach-toggle").Click();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);

        var coach = cut.Find(".coach-toggle");
        coach.TextContent.Trim().Should().Be("500");
        coach.GetAttribute("aria-label").Should().Be("Coach");
        cut.Find($"#{coach.GetAttribute("aria-describedby")}").TextContent.Should().Be("500 codes still fit the feedback.");
    }

    [Fact]
    public void Should_FlagTheRowAndExplain_When_ACoachedGuessContradictsEarlierFeedback()
    {
        // Secret is Red Blue Yellow Green: four Reds score one black, so four Blues cannot be the code.
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.Find(".coach-toggle").Click();
        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);

        PlayGuess(cut, [CodePeg.Blue, CodePeg.Blue, CodePeg.Blue, CodePeg.Blue]);

        var flagged = cut.FindAll(".board-row.contradicted");
        flagged.Should().ContainSingle();
        // Read into a variable first: a missing row number yields null, which fails the
        // assertion instead of skipping it the way ?.Should() would.
        var rowNumber = flagged[0].QuerySelector(".row-number")?.TextContent;
        rowNumber.Should().Contain("2").And.Contain("contradicts guess 1");
        cut.Find(".coach-warning").TextContent.Should().Contain("Guess 2 couldn't have been the code");
    }

    [Fact]
    public void Should_FlagNothing_When_TheCoachIsOff()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);

        PlayGuess(cut, [CodePeg.Blue, CodePeg.Blue, CodePeg.Blue, CodePeg.Blue]);

        cut.FindAll(".board-row.contradicted").Should().BeEmpty();
        cut.FindAll(".coach").Should().BeEmpty();
    }

    [Fact]
    public void Should_HideTheCoach_When_ItIsSwitchedOffAgain()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        cut.Find(".coach-toggle").Click();

        cut.Find(".coach-toggle").Click();

        var coach = cut.Find(".coach-toggle");
        coach.GetAttribute("aria-pressed").Should().Be("false");
        coach.TextContent.Trim().Should().Be("Coach");
        coach.GetAttribute("aria-label").Should().Be("Coach");
        coach.HasAttribute("aria-describedby").Should().BeFalse();
        cut.FindAll(".coach").Should().BeEmpty();
    }

    // On the page before the coach is switched on, so its first count is read out too: a
    // live region added already filled goes unread.
    [Fact]
    public void Should_KeepTheCoachsLiveRegionOnThePage_When_TheCoachIsOff()
    {
        var cut = Render<Game>();

        var region = cut.Find(".coach-area");
        region.GetAttribute("role").Should().Be("status");
        region.TextContent.Trim().Should().BeEmpty();
    }

    [Fact]
    public void Should_FillTheCoachsLiveRegion_When_TheCoachIsSwitchedOn()
    {
        var cut = Render<Game>();

        cut.Find(".coach-toggle").Click();

        cut.Find(".coach-area .coach-count").TextContent.Should().Be("1,296 codes are possible.");
    }

    // On the page from the start, for the same reason as the coach's.
    [Fact]
    public void Should_HaveAnEmptyLiveRegionReady_When_ThePageRenders()
    {
        var cut = Render<Game>();

        var announcer = cut.Find(".announcer");
        announcer.GetAttribute("role").Should().Be("status");
        announcer.TextContent.Should().BeEmpty();
    }

    [Fact]
    public void Should_AnnounceTheGuessAndItsFeedback_When_AGuessIsSubmitted()
    {
        // Secret is Red Blue Yellow Green: the first Red is in place, and one Blue is in the code elsewhere.
        var cut = Render<Game>();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]);

        cut.Find(".announcer").TextContent.Should().Be("Guess 1: Red, Red, Blue, Blue. 1 black key peg and 1 white key peg.");
    }

    [Fact]
    public void Should_AnnounceTheResultAfterTheGuess_When_TheGuessEndsTheGame()
    {
        var cut = Render<Game>();

        PlayGuess(cut, SecretCode);

        cut.Find(".announcer").TextContent.Should().Be("Guess 1: Red, Blue, Yellow, Green. 4 black key pegs. You cracked the code in 1 guess!");
    }

    // Otherwise the same first guess in the next game would leave the region unchanged, and unread.
    [Fact]
    public void Should_ClearTheAnnouncement_When_ANewGameStarts()
    {
        var cut = Render<Game>();
        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]);

        cut.Find(".btn-new-game").Click();

        cut.Find(".announcer").TextContent.Should().BeEmpty();
    }

    [Fact]
    public void Should_AnnounceRedKeyPegs_When_TheThemeIsElectronic()
    {
        _currentTheme.Set("electronic");
        var cut = Render<Game>();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]);

        cut.Find(".announcer").TextContent.Should().Contain("1 red key peg");
    }

    [Fact]
    public void Should_DescribeEachPlayedRowInWords_When_AScreenReaderReachesIt()
    {
        var cut = Render<Game>();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]);

        var report = cut.Find(".board-row.played .row-report");
        report.TextContent.Should().Be("Red, Red, Blue, Blue. 1 black key peg and 1 white key peg.");
        report.ClassList.Should().Contain("visually-hidden");
    }

    // The theme menu sets the theme outside the page's event handlers.
    [Fact]
    public async Task Should_RewordThePlayedRows_When_TheThemeTurnsElectronic()
    {
        var cut = Render<Game>();
        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]);

        await cut.InvokeAsync(() => _currentTheme.Set("electronic"));

        cut.WaitForAssertion(() => cut.Find(".row-report").TextContent.Should().Contain("1 red key peg"));
    }

    [Fact]
    public void Should_KeepTheSecretOutOfThePage_When_TheGameIsInProgress()
    {
        var cut = Render<Game>();

        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        cut.Find(".shield").TextContent.Trim().Should().BeEmpty();
        cut.FindAll(".shield .peg-letter").Should().BeEmpty();
    }

    [Fact]
    public void Should_NameTheSecretCodeInWords_When_ItIsRevealed()
    {
        var cut = Render<Game>();

        PlayGuess(cut, SecretCode);

        var report = cut.Find(".shield .shield-report");
        report.TextContent.Should().Be("Secret code: Red, Blue, Yellow, Green.");
        report.ClassList.Should().Contain("visually-hidden");
    }

    // Submit is disabled once the row is cleared, which would otherwise drop focus to the page.
    [Fact]
    public void Should_MoveFocusToTheNextRowsFirstHole_When_AGuessIsSubmitted()
    {
        var cut = Render<Game>();

        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        var focused = JSInterop.VerifyFocusAsyncInvoke().Arguments[0].Should().BeOfType<ElementReference>().Subject;
        var firstHole = cut.FindAll(".board-row")[1].QuerySelector(".drop-zone");
        focused.Id.Should().NotBeNullOrEmpty().And.Be(firstHole?.GetAttribute("blazor:elementReference"));
    }

    // The board's controls are gone once the game ends.
    [Fact]
    public void Should_MoveFocusToTheResult_When_TheGuessEndsTheGame()
    {
        var cut = Render<Game>();

        PlayGuess(cut, SecretCode);

        var banner = cut.Find(".result-banner");
        banner.GetAttribute("tabindex").Should().Be("-1");
        var focused = JSInterop.VerifyFocusAsyncInvoke().Arguments[0].Should().BeOfType<ElementReference>().Subject;
        focused.Id.Should().NotBeNullOrEmpty().And.Be(banner.GetAttribute("blazor:elementReference"));
    }

    [Fact]
    public void Should_LeaveFocusAlone_When_TheGuessIsTurnedAway()
    {
        var cut = Render<Game>();
        cut.FindAll(".palette-peg")[0].DragStart();
        cut.FindAll(".drop-zone")[0].Drop();

        cut.Find(".btn-submit").Click();

        JSInterop.Invocations.Should().NotContain(call => call.Identifier.Contains("focus", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Should_AnnounceTheShareOutcome_When_ShareIsClicked()
    {
        JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true).SetVoidResult();
        var cut = RenderAndOpenTheDailyPuzzle();
        PlayGuess(cut, DailyPuzzle.SecretCodeFor(Today));

        cut.Find(".btn-share").Click();

        cut.Find(".announcer").TextContent.Should().Be("Copied to your clipboard.");
        cut.Find(".share-status").HasAttribute("role").Should().BeFalse();
    }

    [Fact]
    public void Should_AnnounceTheNewPuzzle_When_MidnightPassesWithTheDailyOpen()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        _clock.MoveTo(new DateTimeOffset(2026, 11, 4, 0, 0, 1, TimeSpan.Zero));

        cut.WaitForAssertion(() => cut.Find(".announcer").TextContent.Should().Be("A new puzzle is out: Daily #10. Choose it above when you're ready."));
        cut.Find(".daily-new").HasAttribute("role").Should().BeFalse();
    }

    [Fact]
    public void Should_AnnounceNothing_When_MidnightPassesInFreePlay()
    {
        var cut = Render<Game>();

        _clock.MoveTo(new DateTimeOffset(2026, 11, 4, 0, 0, 1, TimeSpan.Zero));

        cut.WaitForAssertion(() => cut.Find(".mode-daily").GetAttribute("aria-label").Should().Be("Daily #10"));
        cut.Find(".announcer").TextContent.Should().BeEmpty();
    }

    // Play is enabled once every save has loaded.
    private static void WaitForTheSavedStateToLoad(IRenderedComponent<Game> cut) =>
        cut.WaitForAssertion(() => cut.Find(".coach-toggle").HasAttribute("disabled").Should().BeFalse());

    private FakeLocalStorage UseFakeLocalStorage()
    {
        var storage = new FakeLocalStorage();
        storage.AttachTo(JSInterop);
        return storage;
    }

    // Calls the page as the browser's storage event does when another tab writes.
    private async Task ReportStorageChangeAsync(IRenderedComponent<Game> cut)
    {
        var listener = JSInterop.VerifyInvoke("mastermindStorage.watch").Arguments[0].Should().BeOfType<DotNetObjectReference<Game>>().Subject;
        await cut.InvokeAsync(listener.Value.OnStoredStateChangedAsync);
    }

    private static string? PlayedTile(IRenderedComponent<Game> cut) =>
        cut.FindAll(".stat").Single(tile => tile.QuerySelector("dt")?.TextContent == "Played").QuerySelector("dd")?.TextContent;

    // Fills the active row by tapping a palette color and then each hole, and submits it.
    private static void PlayGuess(IRenderedComponent<Game> cut, CodePeg[] guess)
    {
        for (var slot = 0; slot < guess.Length; slot++)
        {
            var palette = cut.FindAll(".palette-peg")[(int)guess[slot]];
            if (palette.GetAttribute("aria-pressed") != "true") palette.Click();
            cut.FindAll(".drop-zone")[slot].Click();
        }

        cut.Find(".btn-submit").Click();
    }

    private IRenderedComponent<Game> RenderAndOpenTheDailyPuzzle()
    {
        var cut = Render<Game>();
        cut.Find(".mode-daily").Click();
        return cut;
    }

    [Fact]
    public void Should_OfferTodaysDailyPuzzleByNumber_When_ThePageRenders()
    {
        var cut = Render<Game>();

        cut.Find(".mode-daily").GetAttribute("aria-label").Should().Be("Daily #9");
        cut.Find(".mode-free").GetAttribute("aria-pressed").Should().Be("true");
        cut.Find(".mode-daily").GetAttribute("aria-pressed").Should().Be("false");
    }

    [Fact]
    public void Should_FollowThePlayersLocalDate_When_UtcHasAlreadyMovedOn()
    {
        // 03:00 UTC on 4 November is still 22:00 on 3 November five hours west of UTC.
        _clock.UtcNow = new DateTimeOffset(2026, 11, 4, 3, 0, 0, TimeSpan.Zero);
        _clock.Zone = TimeZoneInfo.CreateCustomTimeZone("UTC-5", TimeSpan.FromHours(-5), "UTC-5", "UTC-5");

        var cut = Render<Game>();

        cut.Find(".mode-daily").GetAttribute("aria-label").Should().Be("Daily #9");
    }

    [Fact]
    public void Should_LeaveOutTheDailyPuzzle_When_TheClockIsBeforeTheFirstPuzzle()
    {
        _clock.UtcNow = new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

        var cut = Render<Game>();

        cut.FindAll(".mode-daily").Should().BeEmpty();
    }

    // The button keeps one width whatever the number has grown to, so the mode
    // switch stays on one line on narrow phones; the number is in its name and
    // tooltip, and in the messages and share text that identify a puzzle.
    [Fact]
    public void Should_LabelTheDailyButtonWithoutItsNumber_When_ThePageRenders()
    {
        var cut = Render<Game>();

        cut.Find(".mode-daily").TextContent.Should().Be("Daily");
        cut.Find(".mode-daily").GetAttribute("title").Should().Be("Daily #9");
    }

    [Fact]
    public void Should_ShowTheDailyBoardAndHideTheStats_When_TheDailyPuzzleIsOpened()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        cut.FindAll(".board-row").Should().HaveCount(10);
        cut.Find(".mode-daily").GetAttribute("aria-pressed").Should().Be("true");
        cut.Find(".stats-area").HasAttribute("hidden").Should().BeTrue();
    }

    [Fact]
    public void Should_AnnounceTheDailyWin_When_TheDaysCodeIsCracked()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        PlayGuess(cut, DailyPuzzle.SecretCodeFor(Today));

        cut.Find(".result-banner").TextContent.Trim().Should().Be("You cracked Daily #9 in 1 guess!");
    }

    [Fact]
    public void Should_AnnounceTheDailyLoss_When_EveryRowIsUsed()
    {
        var code = DailyPuzzle.SecretCodeFor(Today);
        var missing = Enum.GetValues<CodePeg>().First(color => !code.Contains(color));
        var cut = RenderAndOpenTheDailyPuzzle();

        for (var row = 0; row < 10; row++)
        {
            PlayGuess(cut, [missing, missing, missing, missing]);
        }

        cut.Find(".result-banner").TextContent.Trim().Should().Be("Daily #9 kept its secret. A new puzzle starts at midnight.");
    }

    [Fact]
    public void Should_NotOfferToShare_When_TheDailyPuzzleIsInProgress()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        cut.FindAll(".btn-share").Should().BeEmpty();
    }

    [Fact]
    public void Should_CopyTheShareText_When_ShareIsClicked()
    {
        JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true).SetVoidResult();
        var cut = RenderAndOpenTheDailyPuzzle();
        PlayGuess(cut, DailyPuzzle.SecretCodeFor(Today));

        cut.Find(".btn-share").Click();

        var copied = (string?)JSInterop.VerifyInvoke("navigator.clipboard.writeText").Arguments[0];
        copied.Should().StartWith("Mastermind Daily #9 1/10\n\n🟩🟩🟩🟩");
        cut.Find(".share-status").TextContent.Should().Be("Copied to your clipboard.");
        cut.FindAll(".share-text").Should().BeEmpty();
    }

    [Fact]
    public void Should_ShowTheTextToCopyByHand_When_TheClipboardRefuses()
    {
        JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true).SetException(new JSException("Clipboard blocked."));
        var cut = RenderAndOpenTheDailyPuzzle();
        PlayGuess(cut, DailyPuzzle.SecretCodeFor(Today));

        cut.Find(".btn-share").Click();

        cut.Find(".share-status").TextContent.Should().Contain("copy it from the box below");
        cut.Find(".share-text").TextContent.Should().StartWith("Mastermind Daily #9 1/10");
    }

    [Fact]
    public void Should_SaveTheDailyGameUnderItsOwnKey_When_ADailyGuessIsSubmitted()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        var saves = JSInterop.Invocations["localStorage.setItem"];
        saves.Should().ContainSingle(call => (string?)call.Arguments[0] == DailyKey)
            .Which.Arguments[1].Should().Be("""{"date":"2026-11-03","guesses":[["White","White","White","White"]],"revealSecretFromStart":false}""");
        saves.Should().NotContain(call => (string?)call.Arguments[0] == SavedGameKey);
    }

    [Fact]
    public void Should_KeepTheFreePlayGame_When_SwitchingToTheDailyPuzzleAndBack()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);
        cut.Find(".mode-daily").Click();

        cut.Find(".mode-free").Click();

        cut.FindAll(".board-row.played").Should().ContainSingle();
        cut.Find(".stats-area").HasAttribute("hidden").Should().BeFalse();
    }

    private void MoveTheClockToTheNextDay() =>
        _clock.UtcNow = new DateTimeOffset(2026, 11, 4, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Should_AnnounceTheNewPuzzle_When_MidnightPassesWithYesterdaysPuzzleOpen()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        MoveTheClockToTheNextDay();

        cut.Render();

        cut.Find(".daily-new").TextContent.Should().Contain("A new puzzle is out: Daily #10");
        cut.Find(".mode-daily").GetAttribute("aria-label").Should().Be("Daily #10");
        cut.Find(".mode-daily").GetAttribute("title").Should().Be("Daily #10");
        cut.Find(".mode-daily").GetAttribute("aria-pressed").Should().Be("false");
    }

    [Fact]
    public void Should_LetYesterdaysPuzzleBeFinished_When_MidnightPassesMidGame()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        MoveTheClockToTheNextDay();

        PlayGuess(cut, DailyPuzzle.SecretCodeFor(Today));

        cut.Find(".result-banner").TextContent.Trim().Should().Be("You cracked Daily #9 in 1 guess!");
    }

    [Fact]
    public void Should_NotSaveYesterdaysPuzzle_When_ItIsPlayedAfterMidnight()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        MoveTheClockToTheNextDay();

        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);

        JSInterop.Invocations["localStorage.setItem"].Should().NotContain(call => (string?)call.Arguments[0] == DailyKey);
    }

    [Fact]
    public void Should_OpenTheNewDaysPuzzle_When_TheDailyButtonIsClickedAfterMidnight()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);
        MoveTheClockToTheNextDay();

        cut.Find(".mode-daily").Click();

        cut.FindAll(".board-row.played").Should().BeEmpty();
        cut.FindAll(".daily-new").Should().BeEmpty();
        cut.Find(".mode-daily").GetAttribute("aria-pressed").Should().Be("true");
    }

    // Left open overnight, the page catches up at midnight without waiting for a click.
    [Fact]
    public void Should_AnnounceEachNewPuzzle_When_MidnightPassesWithThePageOpen()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        _clock.MoveTo(new DateTimeOffset(2026, 11, 4, 0, 0, 1, TimeSpan.Zero));
        cut.WaitForAssertion(() => cut.Find(".daily-new").TextContent.Should().Contain("Daily #10"));
        _clock.MoveTo(new DateTimeOffset(2026, 11, 5, 0, 0, 1, TimeSpan.Zero));

        cut.WaitForAssertion(() => cut.Find(".daily-new").TextContent.Should().Contain("Daily #11"));
        cut.Find(".mode-daily").GetAttribute("aria-label").Should().Be("Daily #11");
    }

    // Read once, every part of the page agrees on the date, even across midnight.
    [Fact]
    public void Should_ReadTheClockAtMostOnce_When_ThePageRendersAgain()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        _clock.Reads = 0;

        cut.Render();

        _clock.Reads.Should().BeLessThanOrEqualTo(1);
    }

    [Fact]
    public void Should_NotPromiseAPuzzleAtMidnight_When_YesterdaysIsLostAfterIt()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        MoveTheClockToTheNextDay();

        for (var row = 0; row < BoardConfig.Standard.TotalRows; row++)
        {
            PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);
        }

        cut.Find(".result-banner").TextContent.Trim().Should().Be("Daily #9 kept its secret.");
    }

    // The clock stepping back (a time-zone change, a corrected clock) must not swap a later
    // day's puzzle for an earlier one, or call it yesterday's.
    [Fact]
    public void Should_KeepTheLaterPuzzle_When_TheClockStepsBack()
    {
        var cut = RenderAndOpenTheDailyPuzzle();
        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);
        _clock.UtcNow = new DateTimeOffset(2026, 11, 2, 12, 0, 0, TimeSpan.Zero);
        cut.Find(".mode-free").Click();

        cut.Find(".mode-daily").Click();

        cut.FindAll(".board-row.played").Should().ContainSingle();
        cut.FindAll(".daily-new").Should().BeEmpty();
        cut.Find(".mode-daily").GetAttribute("aria-pressed").Should().Be("true");
    }

    [Theory]
    [InlineData(".mode-free")]
    [InlineData(".mode-daily")]
    [InlineData(".mode-evil")]
    public void Should_KeepThePegsPlaced_When_TheModeOnScreenIsPressedAgain(string modeButton)
    {
        var cut = Render<Game>();
        cut.Find(modeButton).Click();
        cut.FindAll(".palette-peg")[(int)CodePeg.Green].Click();
        cut.FindAll(".drop-zone")[0].Click();

        cut.Find(modeButton).Click();

        cut.FindAll(".drop-zone")[0].ClassList.Should().Contain("peg--green");
    }

    // New Game starts over in the mode on screen, and never counts a loss against a free-play
    // game the player cannot see.
    [Fact]
    public void Should_StartANewEvilGameAndCountNothing_When_NewGameIsClickedInEvil()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);
        cut.Find(".mode-evil").Click();
        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);

        cut.Find(".btn-new-game").Click();

        cut.Find(".mode-evil").GetAttribute("aria-pressed").Should().Be("true");
        cut.FindAll(".board-row.played").Should().BeEmpty();
        PlayedTile(cut).Should().Be("0");
    }

    [Fact]
    public void Should_KeepTheFreePlayGame_When_NewGameWasClickedInEvil()
    {
        var cut = Render<Game>();
        cut.Find(".btn-new-game").Click();
        PlayGuess(cut, [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]);
        cut.Find(".mode-evil").Click();
        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);
        cut.Find(".btn-new-game").Click();

        cut.Find(".mode-free").Click();

        cut.FindAll(".board-row.played").Should().ContainSingle();
    }

    // One puzzle a day, so there is nothing to start over. The button keeps its place, so
    // the header doesn't shift.
    [Fact]
    public void Should_HideNewGame_When_TheDailyPuzzleIsOpen()
    {
        var cut = RenderAndOpenTheDailyPuzzle();

        var newGame = cut.Find(".btn-new-game");
        newGame.ClassList.Should().Contain("btn-new-game--away");
        newGame.HasAttribute("disabled").Should().BeTrue();
    }

    [Fact]
    public void Should_OfferNewGame_When_FreePlayIsOpen()
    {
        var cut = Render<Game>();
        WaitForTheSavedStateToLoad(cut);

        var newGame = cut.Find(".btn-new-game");
        newGame.ClassList.Should().NotContain("btn-new-game--away");
        newGame.HasAttribute("disabled").Should().BeFalse();
    }

    [Fact]
    public void Should_KeepTheCoachOn_When_ThePageOpensAgain()
    {
        var storage = UseFakeLocalStorage();
        storage[CoachKey] = "true";

        var cut = Render<Game>();

        cut.WaitForAssertion(() => cut.Find(".coach-toggle").GetAttribute("aria-pressed").Should().Be("true"));
    }

    [Fact]
    public void Should_SaveTheCoachSetting_When_TheCoachIsSwitched()
    {
        var storage = UseFakeLocalStorage();
        var cut = Render<Game>();

        cut.Find(".coach-toggle").Click();

        storage[CoachKey].Should().Be("true");
    }

    [Fact]
    public void Should_DisableTheCoach_When_TheSavedStateIsStillLoading()
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey); // never answers

        var cut = Render<Game>();

        cut.Find(".coach-toggle").HasAttribute("disabled").Should().BeTrue();
    }

    private const string EvilKey = "mastermind.evil.v1";

    // Always guessing the first code that still fits beats the evil code maker in 8 guesses.
    private static readonly CodePeg[][] FirstFitEvilWin =
    [
        [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red],
        [CodePeg.Blue, CodePeg.Blue, CodePeg.Blue, CodePeg.Blue],
        [CodePeg.Yellow, CodePeg.Yellow, CodePeg.Yellow, CodePeg.Yellow],
        [CodePeg.Yellow, CodePeg.Green, CodePeg.Green, CodePeg.Green],
        [CodePeg.White, CodePeg.Yellow, CodePeg.White, CodePeg.White],
        [CodePeg.White, CodePeg.Black, CodePeg.Yellow, CodePeg.Black],
        [CodePeg.White, CodePeg.Black, CodePeg.Black, CodePeg.Yellow],
        [CodePeg.Black, CodePeg.Black, CodePeg.Yellow, CodePeg.White],
    ];

    private IRenderedComponent<Game> RenderAndOpenEvilMode()
    {
        var cut = Render<Game>();
        cut.Find(".mode-evil").Click();
        return cut;
    }

    [Fact]
    public void Should_ExplainFreePlay_When_HowToPlayIsOpenedOnArrival()
    {
        var cut = Render<Game>();

        cut.Find(".btn-help").Click();

        cut.Find(".help-mode-title").TextContent.Should().Be("Free play");
    }

    [Fact]
    public void Should_ExplainTheModeOnScreen_When_HowToPlayIsOpenedInAnotherMode()
    {
        var cut = RenderAndOpenEvilMode();

        cut.Find(".btn-help").Click();

        cut.Find(".help-mode-title").TextContent.Should().Be("Evil Mastermind");
    }

    [Fact]
    public void Should_ShowTheEvilBoardAndHideTheStats_When_EvilModeIsOpened()
    {
        var cut = RenderAndOpenEvilMode();

        cut.FindAll(".board-row").Should().HaveCount(10);
        cut.Find(".mode-evil").GetAttribute("aria-pressed").Should().Be("true");
        cut.Find(".mode-free").GetAttribute("aria-pressed").Should().Be("false");
        cut.Find(".stats-area").HasAttribute("hidden").Should().BeTrue();
        cut.FindAll(".shield-hole").Should().OnlyContain(hole => hole.ClassList.Count() == 1);
    }

    [Fact]
    public void Should_AnswerAsTheEvilCodeMaker_When_AGuessIsPlayedInEvilMode()
    {
        // The fixed secret Red Blue Yellow Green would score this one black and one white.
        var cut = RenderAndOpenEvilMode();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]);

        cut.FindAll(".board-row.played .key-peg-dot").Should().OnlyContain(dot => dot.ClassList.Contains("key-empty"));
    }

    [Fact]
    public void Should_AnnounceTheWinAndOfferAnotherGame_When_TheEvilCodeMakerIsBeaten()
    {
        var cut = RenderAndOpenEvilMode();

        foreach (var guess in FirstFitEvilWin)
        {
            PlayGuess(cut, guess);
        }

        cut.Find(".result-banner").TextContent.Trim().Should().Be("You beat the Evil Code Maker in 8 guesses!");
        cut.FindAll(".btn-try-again").Should().ContainSingle();
    }

    [Fact]
    public void Should_ShowTheCodeItSettledOn_When_TheEvilCodeMakerWins()
    {
        var cut = RenderAndOpenEvilMode();

        for (var row = 0; row < 10; row++)
        {
            PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);
        }

        cut.Find(".result-banner").TextContent.Trim().Should().Be("The Evil Code Maker got away. It settled on the code shown above.");
        cut.FindAll(".shield-hole").Select(hole => hole.ClassList.Last()).Should().OnlyContain(name => name == "peg--blue");
    }

    [Fact]
    public void Should_StartAFreshEvilGame_When_TryAgainIsClicked()
    {
        var cut = RenderAndOpenEvilMode();
        foreach (var guess in FirstFitEvilWin)
        {
            PlayGuess(cut, guess);
        }

        cut.Find(".btn-try-again").Click();

        cut.FindAll(".board-row.played").Should().BeEmpty();
        cut.FindAll(".result-banner").Should().BeEmpty();
    }

    [Fact]
    public void Should_SaveTheFreshEvilGame_When_TryAgainIsClicked()
    {
        var cut = RenderAndOpenEvilMode();
        foreach (var guess in FirstFitEvilWin)
        {
            PlayGuess(cut, guess);
        }

        cut.Find(".btn-try-again").Click();

        var evilSaves = JSInterop.Invocations["localStorage.setItem"].Where(call => (string?)call.Arguments[0] == EvilKey).ToList();
        evilSaves[^1].Arguments[1].Should().Be("""{"guesses":[]}""");
    }

    [Fact]
    public void Should_NotOfferAnotherEvilGame_When_OneIsInProgress()
    {
        var cut = RenderAndOpenEvilMode();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);

        cut.FindAll(".btn-try-again").Should().BeEmpty();
    }

    [Fact]
    public void Should_SaveTheEvilGameUnderItsOwnKey_When_AnEvilGuessIsSubmitted()
    {
        var cut = RenderAndOpenEvilMode();

        PlayGuess(cut, [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]);

        var saves = JSInterop.Invocations["localStorage.setItem"];
        saves.Should().ContainSingle(call => (string?)call.Arguments[0] == EvilKey)
            .Which.Arguments[1].Should().Be("""{"guesses":[["Red","Red","Red","Red"]]}""");
        saves.Should().NotContain(call => (string?)call.Arguments[0] == SavedGameKey);
    }

    [Fact]
    public void Should_RestoreTheEvilGame_When_ThePageFirstRenders()
    {
        JSInterop.Setup<string?>("localStorage.getItem", EvilKey).SetResult("""{"guesses":[["Red","Red","Red","Red"]]}""");
        var cut = Render<Game>();
        WaitForTheSavedStateToLoad(cut);

        cut.Find(".mode-evil").Click();

        cut.FindAll(".board-row.played").Should().ContainSingle();
    }

    [Fact]
    public void Should_RestoreTodaysDailyGame_When_ThePageFirstRenders()
    {
        JSInterop.Setup<string?>("localStorage.getItem", DailyKey)
            .SetResult("""{"date":"2026-11-03","guesses":[["White","White","White","White"]]}""");
        var cut = Render<Game>();
        WaitForTheSavedStateToLoad(cut);

        cut.Find(".mode-daily").Click();

        cut.FindAll(".board-row.played").Should().ContainSingle();
    }

    // Debug arrives as a query parameter, so it is set by navigating rather than by passing
    // the parameter directly.
    private void RequestDebugMode(string value = "true")
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(navigation.GetUriWithQueryParameter("debug", value));
    }

    // A clock the tests set: the instant and the player's time zone, which together decide
    // the local date the daily puzzle follows. It counts how often it is read, and its timers
    // fire only when a test moves the clock past them.
    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly List<FixedTimer> _timers = [];

        public required DateTimeOffset UtcNow { get; set; }

        public required TimeZoneInfo Zone { get; set; }

        public int Reads { get; set; }

        public override DateTimeOffset GetUtcNow()
        {
            Reads++;
            return UtcNow;
        }

        public override TimeZoneInfo LocalTimeZone => Zone;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new FixedTimer(this, callback, state);
            timer.Change(dueTime, period);
            _timers.Add(timer);
            return timer;
        }

        // Moves the clock on and fires each timer that came due on the way, once.
        public void MoveTo(DateTimeOffset utcNow)
        {
            UtcNow = utcNow;
            foreach (var timer in _timers.Where(timer => timer.DueAt <= utcNow).ToList())
            {
                timer.DueAt = DateTimeOffset.MaxValue;
                timer.Fire();
            }
        }

        // Due times count from the clock's current instant; period is ignored, since a timer
        // that should fire again is changed by its owner.
        private sealed class FixedTimer(FixedTimeProvider clock, TimerCallback callback, object? state) : ITimer
        {
            public DateTimeOffset DueAt { get; set; } = DateTimeOffset.MaxValue;

            public void Fire() => callback(state);

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                DueAt = dueTime == Timeout.InfiniteTimeSpan ? DateTimeOffset.MaxValue : clock.UtcNow + dueTime;
                return true;
            }

            public void Dispose() => DueAt = DateTimeOffset.MaxValue;

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }

}
