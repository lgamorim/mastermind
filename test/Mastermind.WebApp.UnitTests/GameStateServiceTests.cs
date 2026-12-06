using System;
using System.Linq;
using FluentAssertions;
using Mastermind.Core;
using Bunit.TestDoubles;
using Mastermind.WebApp.Services;
using NSubstitute;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class GameStateServiceTests
{
    private static readonly CodePeg[] SecretCode = [CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green];

    [Fact]
    public void Should_RequestSecretOfShieldSize_When_StartNewGameCalled()
    {
        var secretCodeGenerator = CreateSecretCodeGenerator(SecretCode);
        var gameStateService = CreateGameStateService(secretCodeGenerator);

        gameStateService.StartNewGame();

        secretCodeGenerator.Received(1).Generate(gameStateService.BoardConfig.ShieldSize);
    }

    [Fact]
    public void Should_RecordGuessInHistory_When_GuessSubmitted()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out var response, out _);

        gameStateService.History.Should().HaveCount(1);
        gameStateService.History[0].Attempt.Should().Be(1);
        gameStateService.History[0].Guess.Should().Equal(CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red);
        gameStateService.History[0].Response.Should().Be(response);
    }

    [Fact]
    public void Should_SetHasWonAndGameOver_When_GuessMatchesSecretCodeExactly()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.HasWon.Should().BeTrue();
        gameStateService.IsGameOver.Should().BeTrue();
    }

    [Fact]
    public void Should_RevealSecretCode_When_PlayerWins()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.RevealedSecretCode.Should().Equal(SecretCode);
    }

    [Fact]
    public void Should_SetGameOverAndRevealSecretCode_When_AllGuessesExhaustedWithoutWinning()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        var wrongGuess = new[] { CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White };

        for (var attempt = 0; attempt < gameStateService.BoardConfig.TotalRows; attempt++)
        {
            gameStateService.TrySubmitGuess(wrongGuess, out _, out _);
        }

        gameStateService.IsGameOver.Should().BeTrue();
        gameStateService.HasWon.Should().BeFalse();
        gameStateService.RevealedSecretCode.Should().Equal(SecretCode);
    }

    [Fact]
    public void Should_RevealSecretCodeImmediately_When_DebugModeEnabledBeforeNewGame()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);

        gameStateService.StartNewGame();

        gameStateService.RevealedSecretCode.Should().Equal(SecretCode);
    }

    [Fact]
    public void Should_NotRevealSecretCode_When_DebugModeDisabledAndGameInProgress()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.StartNewGame();

        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Fact]
    public void Should_NotRevealSecretCode_When_DebugModeEnabledAfterGameStarted()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        gameStateService.RequestDebugMode(true);

        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Should_IgnoreTheDebugRequest_When_NotRunningInDevelopment(string environment)
    {
        var gameStateService = CreateGameStateService(environment);
        gameStateService.RequestDebugMode(true);

        gameStateService.StartNewGame();

        gameStateService.IsDebugMode.Should().BeFalse();
        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Fact]
    public void Should_CountTheGame_When_ADebugRequestIsIgnoredOutsideDevelopment()
    {
        var gameStateService = CreateGameStateService("Production");
        gameStateService.RequestDebugMode(true);
        gameStateService.StartNewGame();

        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.Stats.GamesPlayed.Should().Be(1);
    }

    [Fact]
    public void Should_LeaveDebugModeOff_When_ItIsNotRequested()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.RequestDebugMode(false);
        gameStateService.StartNewGame();

        gameStateService.IsDebugMode.Should().BeFalse();
        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Fact]
    public void Should_ReturnFalseWithError_When_GuessSubmittedBeforeAnyGameStarted()
    {
        var gameStateService = CreateGameStateService();

        var result = gameStateService.TrySubmitGuess(SecretCode, out _, out var error);

        result.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
        gameStateService.History.Should().BeEmpty();
        gameStateService.IsGameOver.Should().BeFalse();
    }

    [Fact]
    public void Should_ReturnFalseWithError_When_GuessHasWrongLength()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        var result = gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Blue], out _, out var error);

        result.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
        gameStateService.History.Should().BeEmpty();
    }

    [Fact]
    public void Should_ResetState_When_StartNewGameCalledAgainAfterGameOver()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.StartNewGame();

        gameStateService.History.Should().BeEmpty();
        gameStateService.IsGameOver.Should().BeFalse();
        gameStateService.HasWon.Should().BeFalse();
    }

    [Fact]
    public void Should_ReturnFalseWithoutMutatingState_When_GuessSubmittedAfterGameOver()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(SecretCode, out _, out _); // win -> game over

        var result = gameStateService.TrySubmitGuess(SecretCode, out _, out var error);

        result.Should().BeFalse();
        error.Should().NotBeNullOrEmpty();
        gameStateService.History.Should().HaveCount(1);
        gameStateService.HasWon.Should().BeTrue();
        gameStateService.IsGameOver.Should().BeTrue();
    }

    [Fact]
    public void Should_NotReflectSourceArrayMutation_When_GuessArrayModifiedAfterSubmit()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        var guess = new[] { CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red };

        gameStateService.TrySubmitGuess(guess, out _, out _);
        guess[0] = CodePeg.Blue;

        gameStateService.History[0].Guess[0].Should().Be(CodePeg.Red);
    }

    [Fact]
    public void Should_OfferAllSixCodePegColors_When_AvailableColorsAreRead()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.AvailableColors.Should().BeEquivalentTo(Enum.GetValues<CodePeg>());
    }

    [Fact]
    public void Should_RejectMutation_When_AvailableColorsIsCastBackToAnArray()
    {
        var gameStateService = CreateGameStateService();

        var mutate = new Action(() => ((CodePeg[])gameStateService.AvailableColors)[0] = CodePeg.Black);

        mutate.Should().Throw<InvalidCastException>();
        gameStateService.AvailableColors[0].Should().Be(CodePeg.Red);
    }

    [Fact]
    public void Should_RevealTheOriginalSecret_When_TheGeneratorReusesItsArray()
    {
        var generated = new[] { CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green };
        var gameStateService = CreateGameStateService(CreateSecretCodeGenerator(generated));
        gameStateService.StartNewGame();

        // A generator that reuses its buffer between calls must not be able to
        // change the code this game was started with.
        generated[0] = CodePeg.Black;
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green], out _, out _);

        gameStateService.HasWon.Should().BeTrue();
        gameStateService.RevealedSecretCode.Should().Equal(CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green);
    }

    [Fact]
    public void Should_HaveNothingToSave_When_NoGameHasStarted()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.CreateSavedGame().Should().BeNull();
    }

    [Fact]
    public void Should_CaptureTheSecretGuessesAndDebugReveal_When_ASavedGameIsCreated()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);
        gameStateService.TrySubmitGuess([CodePeg.White, CodePeg.Blue, CodePeg.White, CodePeg.White], out _, out _);

        var savedGame = gameStateService.CreateSavedGame();

        savedGame.Should().BeEquivalentTo(new
        {
            SecretCode,
            Guesses = new[]
            {
                new[] { CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red },
                new[] { CodePeg.White, CodePeg.Blue, CodePeg.White, CodePeg.White },
            },
            RevealSecretFromStart = true,
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public void Should_ReplayTheGuesses_When_ASavedGameInProgressIsRestored()
    {
        var gameStateService = CreateGameStateService();
        var savedGame = new SavedGame(SecretCode, [[CodePeg.Red, CodePeg.Yellow, CodePeg.White, CodePeg.White]], RevealSecretFromStart: false);

        var restored = gameStateService.TryRestore(savedGame);

        restored.Should().BeTrue();
        gameStateService.History.Should().ContainSingle();
        gameStateService.History[0].Guess.Should().Equal(CodePeg.Red, CodePeg.Yellow, CodePeg.White, CodePeg.White);
        gameStateService.History[0].Response.Should().Be(new Response(1, 1));
        gameStateService.IsGameOver.Should().BeFalse();
        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Fact]
    public void Should_RestoreTheOutcome_When_ASavedFinishedGameIsRestored()
    {
        var gameStateService = CreateGameStateService();
        var savedGame = new SavedGame(SecretCode, [[CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White], SecretCode], RevealSecretFromStart: false);

        gameStateService.TryRestore(savedGame);

        gameStateService.IsGameOver.Should().BeTrue();
        gameStateService.HasWon.Should().BeTrue();
        gameStateService.RevealedSecretCode.Should().Equal(SecretCode);
    }

    [Fact]
    public void Should_KeepRevealingTheSecret_When_ASavedDebugGameIsRestored()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.TryRestore(new SavedGame(SecretCode, [], RevealSecretFromStart: true));

        gameStateService.RevealedSecretCode.Should().Equal(SecretCode);
    }

    // Storage is the player's to edit, so a save that says "reveal" is no way round the
    // Development-only rule; the game still stays out of the stats, as its save says.
    [Fact]
    public void Should_HideTheSecretButNotCountTheGame_When_ASavedDebugGameIsRestoredOutsideDevelopment()
    {
        var gameStateService = CreateGameStateService("Production");
        gameStateService.TryRestore(new SavedGame(SecretCode, [], RevealSecretFromStart: true));

        var revealedBeforeTheEnd = gameStateService.RevealedSecretCode;
        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        revealedBeforeTheEnd.Should().BeNull();
        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_NotAskForANewSecret_When_ASavedGameIsRestored()
    {
        var secretCodeGenerator = CreateSecretCodeGenerator(SecretCode);
        var gameStateService = CreateGameStateService(secretCodeGenerator);

        gameStateService.TryRestore(new SavedGame([CodePeg.Black, CodePeg.Black, CodePeg.Black, CodePeg.Black], [], RevealSecretFromStart: false));

        secretCodeGenerator.DidNotReceiveWithAnyArgs().Generate(default);
    }

    [Fact]
    public void Should_PlayAgainstTheSavedSecret_When_AGuessFollowsARestore()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.TryRestore(new SavedGame([CodePeg.Black, CodePeg.Black, CodePeg.Black, CodePeg.Black], [], RevealSecretFromStart: false));

        gameStateService.TrySubmitGuess([CodePeg.Black, CodePeg.Black, CodePeg.Black, CodePeg.Black], out _, out _);

        gameStateService.HasWon.Should().BeTrue();
    }

    public static TheoryData<string, SavedGame> InvalidSavedGames => new()
    {
        { "secret too short", new SavedGame([CodePeg.Red, CodePeg.Blue], [], false) },
        { "undefined secret peg", new SavedGame([CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, (CodePeg)99], [], false) },
        { "guess too long", new SavedGame(SecretCode, [[CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red]], false) },
        { "undefined guess peg", new SavedGame(SecretCode, [[CodePeg.Red, CodePeg.Red, CodePeg.Red, (CodePeg)(-1)]], false) },
        { "guess after the win", new SavedGame(SecretCode, [SecretCode, SecretCode], false) },
        // JSON's nullable checks cover properties, not array items, so "guesses":[null] gets this far.
        { "null guess", new SavedGame(SecretCode, [null!], false) },
    };

    [Theory]
    [MemberData(nameof(InvalidSavedGames))]
    public void Should_RejectTheSaveAndKeepTheCurrentGame_When_ASavedGameIsInvalid(string scenario, SavedGame savedGame)
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);

        var restored = gameStateService.TryRestore(savedGame);

        restored.Should().BeFalse(scenario);
        gameStateService.History.Should().ContainSingle(scenario);
        gameStateService.IsGameOver.Should().BeFalse(scenario);
    }

    [Fact]
    public void Should_HaveEmptyStats_When_NothingHasBeenPlayed()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.Stats.Should().BeEquivalentTo(GameStats.Empty);
    }

    [Fact]
    public void Should_RecordTheWinWithItsGuessCount_When_TheCodeIsCracked()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White], out _, out _);

        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.Stats.GamesPlayed.Should().Be(1);
        gameStateService.Stats.Wins.Should().Be(1);
        gameStateService.Stats.WinsByGuessCount[1].Should().Be(1);
    }

    [Fact]
    public void Should_RecordALoss_When_EveryRowIsUsedWithoutCrackingTheCode()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        for (var attempt = 0; attempt < gameStateService.BoardConfig.TotalRows; attempt++)
        {
            gameStateService.TrySubmitGuess([CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White], out _, out _);
        }

        gameStateService.Stats.GamesPlayed.Should().Be(1);
        gameStateService.Stats.Wins.Should().Be(0);
    }

    [Fact]
    public void Should_NotRecordAnything_When_AGuessLeavesTheGameInProgress()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        gameStateService.TrySubmitGuess([CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White], out _, out _);

        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_RecordALoss_When_ANewGameAbandonsOneWithGuesses()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(SecretCode, out _, out _);
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White], out _, out _);

        gameStateService.StartNewGame();

        gameStateService.Stats.GamesPlayed.Should().Be(2);
        gameStateService.Stats.Wins.Should().Be(1);
        gameStateService.Stats.CurrentStreak.Should().Be(0);
    }

    [Fact]
    public void Should_NotRecordALoss_When_ANewGameReplacesOneWithNoGuesses()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        gameStateService.StartNewGame();

        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_NotRecordTheGameTwice_When_ANewGameFollowsAFinishedOne()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.StartNewGame();

        gameStateService.Stats.GamesPlayed.Should().Be(1);
    }

    [Fact]
    public void Should_NotRecordDebugGames_When_TheyAreWonOrAbandoned()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(SecretCode, out _, out _);
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White], out _, out _);

        gameStateService.StartNewGame();

        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_NotRecordAnything_When_AFinishedGameIsRestored()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.TryRestore(new SavedGame(SecretCode, [SecretCode], RevealSecretFromStart: false));

        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_RecordALoss_When_ANewGameAbandonsARestoredGameWithGuesses()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.TryRestore(new SavedGame(SecretCode, [[CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]], RevealSecretFromStart: false));

        gameStateService.StartNewGame();

        gameStateService.Stats.GamesPlayed.Should().Be(1);
    }

    [Fact]
    public void Should_AdoptTheStoredStats_When_TheyAreConsistent()
    {
        var gameStateService = CreateGameStateService();
        var stored = GameStats.Empty.RecordWin(3).RecordLoss().RecordWin(6);

        var restored = gameStateService.TryRestoreStats(stored);

        restored.Should().BeTrue();
        gameStateService.Stats.Should().BeEquivalentTo(stored);
    }

    [Fact]
    public void Should_KeepTheCurrentStats_When_TheStoredStatsAreInconsistent()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.TryRestoreStats(GameStats.Empty.RecordWin(3));

        var restored = gameStateService.TryRestoreStats(new GameStats(1, 5, 0, 0, [5, 0, 0, 0, 0, 0, 0, 0, 0, 0]));

        restored.Should().BeFalse();
        gameStateService.Stats.Wins.Should().Be(1);
    }

    [Fact]
    public void Should_HaveNoCoachNotes_When_NoGameHasStarted()
    {
        var gameStateService = CreateGameStateService();

        var coachNotes = gameStateService.CoachNotes;

        coachNotes.Should().BeEmpty();
    }

    [Fact]
    public void Should_KeepTheCoachNotes_When_ASavedGameIsRejected()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);
        var notesBefore = gameStateService.CoachNotes;

        // A guess after the winning one cannot be replayed, so the save is rejected.
        gameStateService.TryRestore(new SavedGame(SecretCode, [SecretCode, SecretCode], RevealSecretFromStart: false));

        gameStateService.CoachNotes.Should().BeSameAs(notesBefore);
    }

    [Fact]
    public void Should_ReviewEveryPlayedGuess_When_GuessesAreSubmitted()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);

        gameStateService.TrySubmitGuess([CodePeg.Blue, CodePeg.Blue, CodePeg.Blue, CodePeg.Blue], out _, out _);

        gameStateService.CoachNotes.Should().Equal(Coach.Review(gameStateService.History));
        gameStateService.CoachNotes[1].ContradictedAttempt.Should().Be(1);
    }

    [Fact]
    public void Should_KeepTheCoachNotes_When_AGuessIsRejected()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);

        gameStateService.TrySubmitGuess([CodePeg.Red], out _, out _);

        gameStateService.CoachNotes.Should().ContainSingle();
    }

    [Fact]
    public void Should_ClearTheCoachNotes_When_ANewGameStarts()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);

        gameStateService.StartNewGame();

        gameStateService.CoachNotes.Should().BeEmpty();
    }

    [Fact]
    public void Should_ReviewTheRestoredGuesses_When_ASavedGameIsRestored()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.TryRestore(new SavedGame(SecretCode, [[CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White]], RevealSecretFromStart: false));

        // Four Whites scored nothing, so White is nowhere: 5 colors in each of 4 holes.
        gameStateService.CoachNotes.Should().ContainSingle().Which.CodesRemaining.Should().Be(625);
    }

    [Fact]
    public void Should_ShowAFreePlayGameReadyToPlay_When_TheFirstGameOpens()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.OpenFirstGame();

        gameStateService.Mode.Should().Be(GameMode.FreePlay);
        gameStateService.CreateSavedGame().Should().NotBeNull();
        gameStateService.History.Should().BeEmpty();
        gameStateService.IsGameOver.Should().BeFalse();
    }

    [Fact]
    public void Should_RevealTheSecretCode_When_TheFirstGameOpensInDebugMode()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);

        gameStateService.OpenFirstGame();

        gameStateService.RevealedSecretCode.Should().Equal(SecretCode);
    }

    [Fact]
    public void Should_KeepTheGameBeingPlayed_When_TheFirstGameOpensAgain()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);

        gameStateService.OpenFirstGame();

        gameStateService.History.Should().ContainSingle();
    }

    // What storage holds may have been written by another tab: it replaces the game kept, and
    // the board is to be redrawn only when the game on screen changed.
    [Fact]
    public void Should_ReplaceTheGameOnScreen_When_StorageHoldsADifferentOne()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.OpenFirstGame();

        var replaced = gameStateService.ApplyStored(new StoredState(Game: new SavedGame(SecretCode, [NoGuess], RevealSecretFromStart: false)), Today);

        replaced.Should().BeTrue();
        gameStateService.History.Should().ContainSingle();
    }

    // Same guesses, so only the secret code or the debug flag tells the games apart.
    [Fact]
    public void Should_ReplaceTheGameOnScreen_When_TheStoredOneHasAnotherSecretCode()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        CodePeg[] otherCode = [CodePeg.Green, CodePeg.Yellow, CodePeg.Blue, CodePeg.Red];

        var replaced = gameStateService.ApplyStored(new StoredState(Game: new SavedGame(otherCode, [], RevealSecretFromStart: false)), Today);

        replaced.Should().BeTrue();
        gameStateService.CreateSavedGame().Should().BeOfType<SavedGame>().Which.SecretCode.Should().Equal(otherCode);
    }

    [Fact]
    public void Should_ReplaceTheGameOnScreen_When_TheStoredOneHasAnotherDebugFlag()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        var replaced = gameStateService.ApplyStored(new StoredState(Game: new SavedGame(SecretCode, [], RevealSecretFromStart: true)), Today);

        replaced.Should().BeTrue();
        gameStateService.CreateSavedGame().Should().BeOfType<SavedGame>().Which.RevealSecretFromStart.Should().BeTrue();
    }

    [Fact]
    public void Should_KeepTheGameOnScreen_When_StorageHoldsTheSameOne()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);

        var replaced = gameStateService.ApplyStored(new StoredState(Game: gameStateService.CreateSavedGame()), Today);

        replaced.Should().BeFalse();
        gameStateService.History.Should().ContainSingle();
    }

    // A tab whose own save failed is ahead of storage, which then holds no game at all.
    [Fact]
    public void Should_KeepEveryGame_When_StorageHoldsNothing()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);
        gameStateService.StartEvil();

        var replaced = gameStateService.ApplyStored(new StoredState(), Today);

        replaced.Should().BeFalse();
        gameStateService.Mode.Should().Be(GameMode.Evil);
        gameStateService.ShowFreePlay();
        gameStateService.History.Should().ContainSingle();
    }

    [Fact]
    public void Should_KeepTheGameKept_When_TheStoredOneIsNotPlayable()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();

        var replaced = gameStateService.ApplyStored(new StoredState(Game: new SavedGame(SecretCode, [[CodePeg.Red]], RevealSecretFromStart: false)), Today);

        replaced.Should().BeFalse();
        gameStateService.History.Should().BeEmpty();
    }

    // The free-play game changed, but the player is looking at Evil: nothing to redraw.
    [Fact]
    public void Should_ReportNoChangeOnScreen_When_OnlyAGameOffScreenIsReplaced()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.StartEvil();

        var replaced = gameStateService.ApplyStored(new StoredState(Game: new SavedGame(SecretCode, [NoGuess], RevealSecretFromStart: false)), Today);

        replaced.Should().BeFalse();
        gameStateService.ShowFreePlay();
        gameStateService.History.Should().ContainSingle();
    }

    [Fact]
    public void Should_ReplaceTheStats_When_StorageHoldsOthers()
    {
        var gameStateService = CreateGameStateService();
        var stored = GameStats.Empty.RecordWin(3).RecordLoss();

        gameStateService.ApplyStored(new StoredState(Stats: stored), Today);

        gameStateService.Stats.Should().BeSameAs(stored);
    }

    [Fact]
    public void Should_ReplaceTodaysPuzzle_When_StorageHoldsMoreOfIt()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);

        var replaced = gameStateService.ApplyStored(new StoredState(Daily: new SavedDailyGame(Today, [WrongGuessFor(Today)])), Today);

        replaced.Should().BeTrue();
        gameStateService.History.Should().ContainSingle();
    }

    // A page left open past midnight still shows yesterday's puzzle; another tab stored
    // today's, as yet unplayed, so only the date tells them apart.
    [Fact]
    public void Should_ReplaceAnEarlierDaysPuzzle_When_StorageHoldsTodaysWithTheSameGuesses()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today.AddDays(-1));

        var replaced = gameStateService.ApplyStored(new StoredState(Daily: new SavedDailyGame(Today, [])), Today);

        replaced.Should().BeTrue();
        gameStateService.DailyDate.Should().Be(Today);
    }

    [Fact]
    public void Should_ReplaceTodaysPuzzle_When_TheStoredOneHasAnotherDebugFlag()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);

        var replaced = gameStateService.ApplyStored(new StoredState(Daily: new SavedDailyGame(Today, [], RevealSecretFromStart: true)), Today);

        replaced.Should().BeTrue();
        gameStateService.CreateSavedDailyGame().Should().BeOfType<SavedDailyGame>().Which.RevealSecretFromStart.Should().BeTrue();
    }

    [Fact]
    public void Should_KeepTodaysPuzzle_When_StorageHoldsAnEarlierDays()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        var yesterday = Today.AddDays(-1);

        var replaced = gameStateService.ApplyStored(new StoredState(Daily: new SavedDailyGame(yesterday, [WrongGuessFor(yesterday)])), Today);

        replaced.Should().BeFalse();
        gameStateService.DailyDate.Should().Be(Today);
        gameStateService.History.Should().BeEmpty();
    }

    [Fact]
    public void Should_ReplaceTheEvilGameOnScreen_When_StorageHoldsADifferentOne()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();

        var replaced = gameStateService.ApplyStored(new StoredState(Evil: new SavedEvilGame([FourReds])), Today);

        replaced.Should().BeTrue();
        gameStateService.History.Should().ContainSingle();
    }

    private static readonly DateOnly Today = new(2026, 11, 3);
    private static readonly CodePeg[] NoGuess = [CodePeg.White, CodePeg.White, CodePeg.White, CodePeg.White];

    // A guess that cannot be the day's code: the first color its code doesn't use, four times.
    private static CodePeg[] WrongGuessFor(DateOnly date)
    {
        var code = DailyPuzzle.SecretCodeFor(date);
        var missing = Enum.GetValues<CodePeg>().First(color => !code.Contains(color));
        return [missing, missing, missing, missing];
    }

    [Fact]
    public void Should_StartInFreePlayWithNoGame_When_Created()
    {
        var gameStateService = CreateGameStateService();

        gameStateService.Mode.Should().Be(GameMode.FreePlay);
        gameStateService.CreateSavedGame().Should().BeNull();
        gameStateService.TrySubmitGuess(NoGuess, out _, out var error).Should().BeFalse();
        error.Should().Be("Start a new game to play.");
    }

    [Fact]
    public void Should_PlayTheDatesCode_When_TheDailyPuzzleStarts()
    {
        var secretCodeGenerator = CreateSecretCodeGenerator(SecretCode);
        var gameStateService = CreateGameStateService(secretCodeGenerator);

        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(DailyPuzzle.SecretCodeFor(Today), out _, out _);

        gameStateService.Mode.Should().Be(GameMode.Daily);
        gameStateService.DailyDate.Should().Be(Today);
        gameStateService.HasWon.Should().BeTrue();
        secretCodeGenerator.DidNotReceiveWithAnyArgs().Generate(default);
    }

    [Fact]
    public void Should_KeepTheFreePlayGame_When_SwitchingToTheDailyPuzzleAndBack()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red], out _, out _);
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);

        gameStateService.ShowFreePlay();

        gameStateService.Mode.Should().Be(GameMode.FreePlay);
        gameStateService.History.Should().ContainSingle()
            .Which.Guess.Should().Equal(CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red);
        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_ResumeTodaysPuzzle_When_TheDailyPuzzleIsStartedAgainTheSameDay()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);
        gameStateService.ShowFreePlay();

        gameStateService.StartDaily(Today);

        gameStateService.History.Should().ContainSingle();
    }

    [Fact]
    public void Should_StartTheNewDaysPuzzle_When_TheDailyPuzzleIsStartedOnALaterDate()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);
        var tomorrow = Today.AddDays(1);

        gameStateService.StartDaily(tomorrow);
        gameStateService.TrySubmitGuess(DailyPuzzle.SecretCodeFor(tomorrow), out _, out _);

        gameStateService.DailyDate.Should().Be(tomorrow);
        gameStateService.History.Should().ContainSingle();
        gameStateService.HasWon.Should().BeTrue();
    }

    [Fact]
    public void Should_LeaveTheStatsAlone_When_DailyGamesAreWonOrLost()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(DailyPuzzle.SecretCodeFor(Today), out _, out _);
        var tomorrow = Today.AddDays(1);
        gameStateService.StartDaily(tomorrow);

        for (var attempt = 0; attempt < BoardConfig.Standard.TotalRows; attempt++)
        {
            gameStateService.TrySubmitGuess(WrongGuessFor(tomorrow), out _, out _);
        }

        gameStateService.IsGameOver.Should().BeTrue();
        gameStateService.Stats.Should().BeEquivalentTo(GameStats.Empty);
    }

    [Fact]
    public void Should_NotRecordALoss_When_TheDailyPuzzleIsLeftInProgress()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);

        gameStateService.StartNewGame();

        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_KeepTheDailyPuzzle_When_ANewFreePlayGameStarts()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);
        gameStateService.ShowFreePlay();
        gameStateService.StartNewGame();

        gameStateService.StartDaily(Today);

        gameStateService.History.Should().ContainSingle();
    }

    // One puzzle a day: there is no new game to start, and nothing happens to the free-play
    // game the player can't see.
    [Fact]
    public void Should_DoNothing_When_ANewGameIsAskedForOnTheDailyPuzzle()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);

        gameStateService.StartNewGame();

        gameStateService.Mode.Should().Be(GameMode.Daily);
        gameStateService.History.Should().ContainSingle();
        gameStateService.Stats.GamesPlayed.Should().Be(0);
        gameStateService.ShowFreePlay();
        gameStateService.History.Should().ContainSingle();
    }

    [Fact]
    public void Should_StartANewEvilGameAndCountNothing_When_ANewGameIsStartedInEvil()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);
        gameStateService.StartEvil();
        gameStateService.TrySubmitGuess(FourReds, out _, out _);

        gameStateService.StartNewGame();

        gameStateService.Mode.Should().Be(GameMode.Evil);
        gameStateService.History.Should().BeEmpty();
        gameStateService.Stats.GamesPlayed.Should().Be(0);
        gameStateService.ShowFreePlay();
        gameStateService.History.Should().ContainSingle();
    }

    // A clock stepping back must not replace a later day's puzzle with an earlier one.
    [Fact]
    public void Should_KeepTheLaterPuzzle_When_TheDailyIsOpenedForAnEarlierDay()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);

        gameStateService.StartDaily(Today.AddDays(-1));

        gameStateService.DailyDate.Should().Be(Today);
        gameStateService.History.Should().ContainSingle();
    }

    [Fact]
    public void Should_CoachTheDailyPuzzle_When_ItIsOpenedFromAFreePlayGame()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);

        gameStateService.StartDaily(Today);

        gameStateService.CoachNotes.Should().BeEmpty();
    }

    [Fact]
    public void Should_CoachTheFreePlayGame_When_SwitchingBackFromTheDailyPuzzle()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);
        gameStateService.StartDaily(Today);

        gameStateService.ShowFreePlay();

        gameStateService.CoachNotes.Should().ContainSingle();
    }

    [Fact]
    public void Should_HaveNoDailySave_When_NoDailyPuzzleHasBeenOpened()
    {
        var gameStateService = CreateGameStateService();

        var savedDaily = gameStateService.CreateSavedDailyGame();

        savedDaily.Should().BeNull();
    }

    [Fact]
    public void Should_SaveTheDailyPuzzleSeparately_When_BothGamesHaveGuesses()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);
        gameStateService.StartDaily(Today);
        gameStateService.TrySubmitGuess(WrongGuessFor(Today), out _, out _);

        var savedDaily = gameStateService.CreateSavedDailyGame();
        var savedFreePlay = gameStateService.CreateSavedGame();

        savedDaily.Should().BeEquivalentTo(new { Date = Today, Guesses = new[] { WrongGuessFor(Today) } });
        savedFreePlay.Should().BeEquivalentTo(new { Guesses = new[] { NoGuess } });
    }

    [Fact]
    public void Should_RestoreTodaysPuzzleWithoutShowingIt_When_ItsSaveIsFromToday()
    {
        var gameStateService = CreateGameStateService();

        var restored = gameStateService.TryRestoreDaily(new SavedDailyGame(Today, [WrongGuessFor(Today)]), Today);

        restored.Should().BeTrue();
        gameStateService.DailyDate.Should().Be(Today);
        gameStateService.Mode.Should().Be(GameMode.FreePlay);
    }

    [Fact]
    public void Should_ResumeTheRestoredPuzzle_When_TheDailyPuzzleIsOpened()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.TryRestoreDaily(new SavedDailyGame(Today, [WrongGuessFor(Today)]), Today);

        gameStateService.StartDaily(Today);

        gameStateService.History.Should().ContainSingle();
        gameStateService.CoachNotes.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Should_SaveWhetherTheDailyPuzzleShowsItsCode_When_ItIsSaved(bool debug)
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(debug);
        gameStateService.StartDaily(Today);

        var savedDaily = gameStateService.CreateSavedDailyGame();

        savedDaily.Should().BeEquivalentTo(new { Date = Today, RevealSecretFromStart = debug });
    }

    // Debug mode is read once per game, so a reload keeps the daily puzzle as it was begun,
    // whatever the URL says now.
    [Fact]
    public void Should_KeepShowingTheDailyCode_When_ADebugDailyIsRestoredWithoutDebugMode()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.TryRestoreDaily(new SavedDailyGame(Today, [], RevealSecretFromStart: true), Today);

        gameStateService.StartDaily(Today);

        gameStateService.RevealedSecretCode.Should().Equal(DailyPuzzle.SecretCodeFor(Today));
    }

    [Fact]
    public void Should_KeepHidingTheDailyCode_When_ItsSaveWasPlayedWithoutDebugMode()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);
        gameStateService.TryRestoreDaily(new SavedDailyGame(Today, []), Today);

        gameStateService.StartDaily(Today);

        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Fact]
    public void Should_HideTheDailyCode_When_ADebugDailyIsRestoredOutsideDevelopment()
    {
        var gameStateService = CreateGameStateService("Production");
        gameStateService.TryRestoreDaily(new SavedDailyGame(Today, [], RevealSecretFromStart: true), Today);

        gameStateService.StartDaily(Today);

        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    public static TheoryData<string, SavedDailyGame> UnusableDailySaves => new()
    {
        { "yesterday's puzzle", new SavedDailyGame(Today.AddDays(-1), []) },
        { "undefined peg", new SavedDailyGame(Today, [[CodePeg.Red, CodePeg.Red, CodePeg.Red, (CodePeg)42]]) },
        // null! stands in for "guesses":[null] in an edited save, which JSON's nullable checks let through.
        { "null guess", new SavedDailyGame(Today, [null!]) },
        { "guess too short", new SavedDailyGame(Today, [[CodePeg.Red]]) },
        { "guess after the win", new SavedDailyGame(Today, [DailyPuzzle.SecretCodeFor(Today), DailyPuzzle.SecretCodeFor(Today)]) },
    };

    [Theory]
    [MemberData(nameof(UnusableDailySaves))]
    public void Should_IgnoreTheDailySave_When_ItIsNotAPlayableGameFromToday(string scenario, SavedDailyGame savedDailyGame)
    {
        var gameStateService = CreateGameStateService();

        var restored = gameStateService.TryRestoreDaily(savedDailyGame, Today);

        restored.Should().BeFalse(scenario);
        gameStateService.DailyDate.Should().BeNull(scenario);
    }

    // Always guessing the first code that still fits beats the evil code maker in 8 guesses
    // (values from an independent Python implementation of its rule).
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

    private static readonly CodePeg[] FourReds = [CodePeg.Red, CodePeg.Red, CodePeg.Red, CodePeg.Red];

    [Fact]
    public void Should_PlayTheEvilCodeMaker_When_EvilModeIsOpened()
    {
        var secretCodeGenerator = CreateSecretCodeGenerator(SecretCode);
        var gameStateService = CreateGameStateService(secretCodeGenerator);

        gameStateService.StartEvil();
        gameStateService.TrySubmitGuess([CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue], out var response, out _);

        gameStateService.Mode.Should().Be(GameMode.Evil);
        response.Should().Be(new Response(0, 0));
        secretCodeGenerator.DidNotReceiveWithAnyArgs().Generate(default);
    }

    [Fact]
    public void Should_LeaveTheStatsAlone_When_AnEvilGameIsWon()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();

        foreach (var guess in FirstFitEvilWin)
        {
            gameStateService.TrySubmitGuess(guess, out _, out _);
        }

        gameStateService.HasWon.Should().BeTrue();
        gameStateService.Stats.Should().BeEquivalentTo(GameStats.Empty);
    }

    [Fact]
    public void Should_LeaveTheStatsAlone_When_AnEvilGameIsLost()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();

        // Four Reds score nothing, after which no remaining code has a Red, so they keep scoring nothing.
        for (var attempt = 0; attempt < BoardConfig.Standard.TotalRows; attempt++)
        {
            gameStateService.TrySubmitGuess(FourReds, out _, out _);
        }

        gameStateService.IsGameOver.Should().BeTrue();
        gameStateService.HasWon.Should().BeFalse();
        gameStateService.Stats.Should().BeEquivalentTo(GameStats.Empty);
    }

    [Fact]
    public void Should_RevealTheCodeItSettledOn_When_AnEvilGameIsLost()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();

        for (var attempt = 0; attempt < BoardConfig.Standard.TotalRows; attempt++)
        {
            gameStateService.TrySubmitGuess(FourReds, out _, out _);
        }

        // The first code without a Red, in the fixed order the evil code maker keeps.
        gameStateService.RevealedSecretCode.Should().Equal(CodePeg.Blue, CodePeg.Blue, CodePeg.Blue, CodePeg.Blue);
    }

    [Fact]
    public void Should_RevealNothing_When_AnEvilGameIsInProgressEvenInDebugMode()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);

        gameStateService.StartEvil();

        gameStateService.RevealedSecretCode.Should().BeNull();
    }

    [Fact]
    public void Should_ResumeTheEvilGame_When_EvilModeIsOpenedAgain()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();
        gameStateService.TrySubmitGuess(FourReds, out _, out _);
        gameStateService.ShowFreePlay();

        gameStateService.StartEvil();

        gameStateService.History.Should().ContainSingle();
    }

    [Fact]
    public void Should_StartAFreshEvilGameWithoutRecordingALoss_When_TriedAgain()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();
        gameStateService.TrySubmitGuess(FourReds, out _, out _);

        gameStateService.StartNewEvilGame();

        gameStateService.Mode.Should().Be(GameMode.Evil);
        gameStateService.History.Should().BeEmpty();
        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_KeepTheFreePlayGame_When_SwitchingToEvilModeAndBack()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);
        gameStateService.StartEvil();
        gameStateService.TrySubmitGuess(FourReds, out _, out _);

        gameStateService.ShowFreePlay();

        gameStateService.History.Should().ContainSingle().Which.Guess.Should().Equal(NoGuess);
        gameStateService.Stats.GamesPlayed.Should().Be(0);
    }

    [Fact]
    public void Should_HaveNoEvilSave_When_NoEvilGameHasBeenPlayed()
    {
        var gameStateService = CreateGameStateService();

        var savedEvil = gameStateService.CreateSavedEvilGame();

        savedEvil.Should().BeNull();
    }

    [Fact]
    public void Should_SaveTheEvilGuesses_When_AnEvilGameHasGuesses()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();
        gameStateService.TrySubmitGuess(FourReds, out _, out _);

        var savedEvil = gameStateService.CreateSavedEvilGame();

        savedEvil.Should().BeEquivalentTo(new { Guesses = new[] { FourReds } });
    }

    [Fact]
    public void Should_ReplayTheEvilGameForLater_When_ItsSaveIsRestored()
    {
        var gameStateService = CreateGameStateService();

        var restored = gameStateService.TryRestoreEvil(new SavedEvilGame([[CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]]));

        restored.Should().BeTrue();
        gameStateService.HasEvilGame.Should().BeTrue();
        gameStateService.Mode.Should().Be(GameMode.FreePlay);
    }

    [Fact]
    public void Should_GiveTheSameAnswers_When_ARestoredEvilGameIsOpened()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.TryRestoreEvil(new SavedEvilGame([[CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]]));

        gameStateService.StartEvil();

        gameStateService.History.Should().ContainSingle().Which.Response.Should().Be(new Response(0, 0));
    }

    public static TheoryData<string, SavedEvilGame> UnusableEvilSaves => new()
    {
        { "undefined peg", new SavedEvilGame([[CodePeg.Red, CodePeg.Red, CodePeg.Red, (CodePeg)42]]) },
        // null! stands in for "guesses":[null] in an edited save, which JSON's nullable checks let through.
        { "null guess", new SavedEvilGame([null!]) },
        { "guess too short", new SavedEvilGame([[CodePeg.Red]]) },
        { "guess after the win", new SavedEvilGame([.. FirstFitEvilWin, FourReds]) },
    };

    [Theory]
    [MemberData(nameof(UnusableEvilSaves))]
    public void Should_IgnoreTheEvilSave_When_ItIsNotAPlayableGame(string scenario, SavedEvilGame savedEvilGame)
    {
        var gameStateService = CreateGameStateService();

        var restored = gameStateService.TryRestoreEvil(savedEvilGame);

        restored.Should().BeFalse(scenario);
        gameStateService.HasEvilGame.Should().BeFalse(scenario);
    }

    [Fact]
    public void Should_GiveTheWinsGuessCount_When_ACountedGameIsWon()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartNewGame();
        gameStateService.TrySubmitGuess(NoGuess, out _, out _);

        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.CountedWinGuessCount.Should().Be(2);
    }

    [Fact]
    public void Should_GiveNoCountedWin_When_TheGameIsInProgressOrLost()
    {
        var inProgress = CreateGameStateService();
        inProgress.StartNewGame();
        inProgress.TrySubmitGuess(NoGuess, out _, out _);
        var lost = CreateGameStateService();
        lost.StartNewGame();
        for (var row = 0; row < lost.BoardConfig.TotalRows; row++)
        {
            lost.TrySubmitGuess(NoGuess, out _, out _);
        }

        inProgress.CountedWinGuessCount.Should().BeNull();
        lost.CountedWinGuessCount.Should().BeNull();
    }

    // The chart shows free-play games played with the code hidden; a win it never counted
    // has no bar of its own to point at.
    [Fact]
    public void Should_GiveNoCountedWin_When_ADebugGameIsWon()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.RequestDebugMode(true);
        gameStateService.StartNewGame();

        gameStateService.TrySubmitGuess(SecretCode, out _, out _);

        gameStateService.HasWon.Should().BeTrue();
        gameStateService.CountedWinGuessCount.Should().BeNull();
    }

    [Fact]
    public void Should_GiveNoCountedWin_When_TheDailyPuzzleIsWon()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartDaily(Today);

        gameStateService.TrySubmitGuess(DailyPuzzle.SecretCodeFor(Today), out _, out _);

        gameStateService.HasWon.Should().BeTrue();
        gameStateService.CountedWinGuessCount.Should().BeNull();
    }

    [Fact]
    public void Should_GiveNoCountedWin_When_TheEvilCodeMakerIsBeaten()
    {
        var gameStateService = CreateGameStateService();
        gameStateService.StartEvil();

        foreach (var guess in FirstFitEvilWin)
        {
            gameStateService.TrySubmitGuess(guess, out _, out _);
        }

        gameStateService.HasWon.Should().BeTrue();
        gameStateService.CountedWinGuessCount.Should().BeNull();
    }

    // Development unless a test says otherwise, so debug mode is honored as in a local run.
    private static GameStateService CreateGameStateService(string environment = "Development") =>
        CreateGameStateService(CreateSecretCodeGenerator(SecretCode), environment);

    private static GameStateService CreateGameStateService(ISecretCodeGenerator secretCodeGenerator, string environment = "Development") =>
        new(secretCodeGenerator, new BunitWebAssemblyHostEnvironment { Environment = environment });

    private static ISecretCodeGenerator CreateSecretCodeGenerator(CodePeg[] secretCode)
    {
        var secretCodeGenerator = Substitute.For<ISecretCodeGenerator>();
        secretCodeGenerator.Generate(Arg.Any<int>()).Returns(secretCode);

        return secretCodeGenerator;
    }
}
