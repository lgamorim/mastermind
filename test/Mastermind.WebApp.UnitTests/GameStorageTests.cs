using System;
using System.Threading.Tasks;
using Bunit;
using FluentAssertions;
using Mastermind.Core;
using Mastermind.WebApp.Services;
using Microsoft.JSInterop;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class GameStorageTests : BunitContext
{
    private const string GameKey = "mastermind.savedGame.v1";
    private const string StatsKey = "mastermind.stats.v1";
    private const string DailyKey = "mastermind.daily.v1";
    private const string EvilKey = "mastermind.evil.v1";
    private const string CoachKey = "mastermind.coach.v1";

    private static readonly SavedGame SampleGame = new(
        [CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green],
        [[CodePeg.White, CodePeg.White, CodePeg.Black, CodePeg.Black]],
        RevealSecretFromStart: true);

    private GameStorage CreateStorage() => new(JSInterop.JSRuntime);

    [Fact]
    public async Task Should_ReturnNull_When_NothingIsSaved()
    {
        JSInterop.Setup<string?>("localStorage.getItem", GameKey).SetResult(null);

        var savedGame = await CreateStorage().LoadGameAsync();

        savedGame.Should().BeNull();
    }

    [Fact]
    public async Task Should_WriteColorsByNameUnderAVersionedKey_When_AGameIsSaved()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();

        await CreateStorage().SaveGameAsync(SampleGame);

        var invocation = JSInterop.VerifyInvoke("localStorage.setItem");
        invocation.Arguments[0].Should().Be(GameKey);
        invocation.Arguments[1].Should().BeOfType<string>().Which.Should().Contain("\"Red\"").And.Contain("\"White\"");
    }

    [Fact]
    public async Task Should_LoadWhatWasSaved_When_ASaveIsReadBack()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();
        var storage = CreateStorage();
        await storage.SaveGameAsync(SampleGame);
        var json = (string?)JSInterop.VerifyInvoke("localStorage.setItem").Arguments[1];
        JSInterop.Setup<string?>("localStorage.getItem", GameKey).SetResult(json);

        var savedGame = await storage.LoadGameAsync();

        savedGame.Should().BeEquivalentTo(SampleGame);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("""{"secretCode":["Red","Blue","Yellow","Purple"],"guesses":[],"revealSecretFromStart":false}""")]
    [InlineData("""{"secretCode":["Red","Blue","Yellow","Green"],"revealSecretFromStart":false}""")]
    [InlineData("""{"secretCode":null,"guesses":[],"revealSecretFromStart":false}""")]
    public async Task Should_ReturnNull_When_TheSaveIsDamaged(string json)
    {
        JSInterop.Setup<string?>("localStorage.getItem", GameKey).SetResult(json);

        var savedGame = await CreateStorage().LoadGameAsync();

        savedGame.Should().BeNull();
    }

    [Fact]
    public async Task Should_ReturnNull_When_StorageIsUnavailable()
    {
        JSInterop.Setup<string?>("localStorage.getItem", GameKey).SetException(new JSException("Storage is blocked."));

        var savedGame = await CreateStorage().LoadGameAsync();

        savedGame.Should().BeNull();
    }

    [Fact]
    public async Task Should_KeepPlayingUnsaved_When_StorageRejectsTheSave()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("Quota exceeded."));
        JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetVoidResult();

        var save = () => CreateStorage().SaveGameAsync(SampleGame);

        await save.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Should_ReturnNull_When_NoStatsAreSaved()
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey).SetResult(null);

        var stats = await CreateStorage().LoadStatsAsync();

        stats.Should().BeNull();
    }

    // One call, so the browser stores both entries or neither.
    [Fact]
    public async Task Should_WriteTheGameAndTheStatsInOneCall_When_BothAreSaved()
    {
        JSInterop.SetupVoid("mastermindStorage.setItems", _ => true).SetVoidResult();

        await CreateStorage().SaveGameAndStatsAsync(SampleGame, GameStats.Empty.RecordLoss());

        var write = JSInterop.VerifyInvoke("mastermindStorage.setItems");
        write.Arguments.Should().ContainSingle().Which.Should().BeEquivalentTo(new[]
        {
            new[] { GameKey, """{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[["White","White","Black","Black"]],"revealSecretFromStart":true}""" },
            new[] { StatsKey, """{"gamesPlayed":1,"wins":0,"currentStreak":0,"maxStreak":0,"winsByGuessCount":[0,0,0,0,0,0,0,0,0,0]}""" },
        }, options => options.WithStrictOrdering());
    }

    [Fact]
    public async Task Should_LoadTheStatsThatWereSaved_When_TheyAreReadBack()
    {
        JSInterop.SetupVoid("mastermindStorage.setItems", _ => true).SetVoidResult();
        var storage = CreateStorage();
        var stats = GameStats.Empty.RecordWin(4).RecordLoss().RecordWin(9);
        await storage.SaveGameAndStatsAsync(SampleGame, stats);
        var entries = JSInterop.VerifyInvoke("mastermindStorage.setItems").Arguments[0].Should().BeOfType<string[][]>().Subject;
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey).SetResult(entries[1][1]);

        var loaded = await storage.LoadStatsAsync();

        loaded.Should().BeEquivalentTo(stats);
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("""{"gamesPlayed":1,"wins":1,"currentStreak":1,"maxStreak":1}""")]
    [InlineData("""{"gamesPlayed":1,"wins":1,"currentStreak":1,"maxStreak":1,"winsByGuessCount":null}""")]
    public async Task Should_ReturnNull_When_TheSavedStatsAreDamaged(string json)
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey).SetResult(json);

        var stats = await CreateStorage().LoadStatsAsync();

        stats.Should().BeNull();
    }

    [Fact]
    public async Task Should_ReturnNull_When_StorageIsUnavailableForStats()
    {
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey).SetException(new JSException("Storage is blocked."));

        var stats = await CreateStorage().LoadStatsAsync();

        stats.Should().BeNull();
    }

    [Fact]
    public async Task Should_KeepPlaying_When_StorageRejectsTheStats()
    {
        JSInterop.SetupVoid("mastermindStorage.setItems", _ => true).SetException(new JSException("Quota exceeded."));
        JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetVoidResult();

        var save = () => CreateStorage().SaveGameAndStatsAsync(SampleGame, GameStats.Empty.RecordLoss());

        await save.Should().NotThrowAsync();
    }

    [Fact]
    public async Task Should_WriteTheDateAndGuessesUnderTheDailyKey_When_TheDailyGameIsSaved()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();

        await CreateStorage().SaveDailyGameAsync(new SavedDailyGame(new DateOnly(2026, 11, 3), [[CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]], RevealSecretFromStart: true));

        var save = JSInterop.VerifyInvoke("localStorage.setItem");
        save.Arguments[0].Should().Be(DailyKey);
        save.Arguments[1].Should().Be("""{"date":"2026-11-03","guesses":[["Red","Red","Blue","Blue"]],"revealSecretFromStart":true}""");
    }

    // A daily save written before the flag existed loads as a game played without debug mode.
    [Fact]
    public async Task Should_LoadADailySaveWithoutTheDebugFlagAsHidden_When_ItPredatesTheFlag()
    {
        JSInterop.Setup<string?>("localStorage.getItem", DailyKey)
            .SetResult("""{"date":"2026-11-03","guesses":[]}""");

        var saved = await CreateStorage().LoadDailyGameAsync();

        saved.Should().BeEquivalentTo(new { Date = new DateOnly(2026, 11, 3), RevealSecretFromStart = false });
    }

    [Fact]
    public async Task Should_LoadTheDailyGameThatWasSaved_When_ItIsReadBack()
    {
        JSInterop.Setup<string?>("localStorage.getItem", DailyKey)
            .SetResult("""{"date":"2026-11-03","guesses":[["Red","Red","Blue","Blue"]]}""");

        var saved = await CreateStorage().LoadDailyGameAsync();

        saved.Should().BeEquivalentTo(new { Date = new DateOnly(2026, 11, 3), Guesses = new[] { new[] { CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue } } });
    }

    [Fact]
    public async Task Should_WriteTheGuessesUnderTheEvilKey_When_TheEvilGameIsSaved()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();

        await CreateStorage().SaveEvilGameAsync(new SavedEvilGame([[CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue]]));

        var save = JSInterop.VerifyInvoke("localStorage.setItem");
        save.Arguments[0].Should().Be(EvilKey);
        save.Arguments[1].Should().Be("""{"guesses":[["Red","Red","Blue","Blue"]]}""");
    }

    [Fact]
    public async Task Should_LoadTheEvilGameThatWasSaved_When_ItIsReadBack()
    {
        JSInterop.Setup<string?>("localStorage.getItem", EvilKey).SetResult("""{"guesses":[["Red","Red","Blue","Blue"]]}""");

        var saved = await CreateStorage().LoadEvilGameAsync();

        saved.Should().BeEquivalentTo(new { Guesses = new[] { new[] { CodePeg.Red, CodePeg.Red, CodePeg.Blue, CodePeg.Blue } } });
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("{}")]
    [InlineData("""{"guesses":null}""")]
    [InlineData("""{"guesses":[["Red","Red","Blue","Purple"]]}""")]
    public async Task Should_ReturnNull_When_TheSavedEvilGameIsDamaged(string json)
    {
        JSInterop.Setup<string?>("localStorage.getItem", EvilKey).SetResult(json);

        var saved = await CreateStorage().LoadEvilGameAsync();

        saved.Should().BeNull();
    }

    [Theory]
    [InlineData("{not json")]
    [InlineData("""{"guesses":[]}""")]
    [InlineData("""{"date":"2026-13-40","guesses":[]}""")]
    [InlineData("""{"date":"2026-11-03","guesses":null}""")]
    public async Task Should_ReturnNull_When_TheSavedDailyGameIsDamaged(string json)
    {
        JSInterop.Setup<string?>("localStorage.getItem", DailyKey).SetResult(json);

        var saved = await CreateStorage().LoadDailyGameAsync();

        saved.Should().BeNull();
    }

    [Fact]
    public async Task Should_LoadEveryEntry_When_TheStoredStateIsRead()
    {
        JSInterop.Setup<string?>("localStorage.getItem", GameKey).SetResult("""{"secretCode":["Red","Blue","Yellow","Green"],"guesses":[],"revealSecretFromStart":false}""");
        JSInterop.Setup<string?>("localStorage.getItem", StatsKey).SetResult("""{"gamesPlayed":1,"wins":0,"currentStreak":0,"maxStreak":0,"winsByGuessCount":[0,0,0,0,0,0,0,0,0,0]}""");
        JSInterop.Setup<string?>("localStorage.getItem", DailyKey).SetResult("""{"date":"2026-11-03","guesses":[]}""");
        JSInterop.Setup<string?>("localStorage.getItem", EvilKey).SetResult("""{"guesses":[]}""");

        var stored = await CreateStorage().LoadAsync();

        stored.Game.Should().NotBeNull();
        stored.Stats.Should().BeEquivalentTo(GameStats.Empty.RecordLoss());
        stored.Daily.Should().BeEquivalentTo(new { Date = new DateOnly(2026, 11, 3) });
        stored.Evil.Should().NotBeNull();
    }

    // A refused save would leave the previous one, which a reload would bring back: an earlier
    // position of the game, with the guesses since then free to play again.
    public static TheoryData<string, Func<GameStorage, Task>> GameSaves => new()
    {
        { GameKey, storage => storage.SaveGameAsync(SampleGame) },
        { DailyKey, storage => storage.SaveDailyGameAsync(new SavedDailyGame(new DateOnly(2026, 11, 3), [])) },
        { EvilKey, storage => storage.SaveEvilGameAsync(new SavedEvilGame([])) },
        { GameKey, storage => storage.SaveGameAndStatsAsync(SampleGame, GameStats.Empty.RecordLoss()) },
    };

    [Theory]
    [MemberData(nameof(GameSaves))]
    public async Task Should_RemoveTheEarlierSave_When_StorageRefusesTheGamesSave(string key, Func<GameStorage, Task> save)
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("Quota exceeded."));
        JSInterop.SetupVoid("mastermindStorage.setItems", _ => true).SetException(new JSException("Quota exceeded."));
        JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetVoidResult();

        await save(CreateStorage());

        JSInterop.VerifyInvoke("localStorage.removeItem").Arguments.Should().Equal(key);
    }

    [Fact]
    public async Task Should_KeepPlaying_When_StorageRefusesToRemoveTheEarlierSave()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("Storage is blocked."));
        JSInterop.SetupVoid("localStorage.removeItem", _ => true).SetException(new JSException("Storage is blocked."));

        var save = () => CreateStorage().SaveGameAsync(SampleGame);

        await save.Should().NotThrowAsync();
    }

    // Only the game's own entries: the theme is kept in localStorage too.
    [Fact]
    public async Task Should_WatchTheGamesEntries_When_AskedToReportOtherTabsChanges()
    {
        using var listener = DotNetObjectReference.Create(new object());
        JSInterop.SetupVoid("mastermindStorage.watch", _ => true).SetVoidResult();

        await CreateStorage().WatchAsync(listener);

        var watch = JSInterop.VerifyInvoke("mastermindStorage.watch");
        watch.Arguments[0].Should().BeSameAs(listener);
        watch.Arguments[1].Should().BeEquivalentTo(new[] { GameKey, StatsKey, DailyKey, EvilKey });
    }

    [Fact]
    public async Task Should_StopWatching_When_Asked()
    {
        JSInterop.SetupVoid("mastermindStorage.unwatch").SetVoidResult();

        await CreateStorage().UnwatchAsync();

        JSInterop.VerifyInvoke("mastermindStorage.unwatch");
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public async Task Should_ReadTheCoachSetting_When_OneWasSaved(string stored, bool expected)
    {
        JSInterop.Setup<string?>("localStorage.getItem", CoachKey).SetResult(stored);

        var coachOn = await CreateStorage().LoadCoachAsync();

        coachOn.Should().Be(expected);
    }

    // Anything else, missing or edited by hand, leaves the page to its default.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("yes")]
    [InlineData("True")]
    public async Task Should_ReturnNoCoachSetting_When_TheStoredValueIsNotOneThePageWrites(string? stored)
    {
        JSInterop.Setup<string?>("localStorage.getItem", CoachKey).SetResult(stored);

        var coachOn = await CreateStorage().LoadCoachAsync();

        coachOn.Should().BeNull();
    }

    [Fact]
    public async Task Should_ReturnNoCoachSetting_When_StorageIsUnavailable()
    {
        JSInterop.Setup<string?>("localStorage.getItem", CoachKey).SetException(new JSException("Storage is blocked."));

        var coachOn = await CreateStorage().LoadCoachAsync();

        coachOn.Should().BeNull();
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, "false")]
    public async Task Should_WriteTheCoachSettingUnderItsKey_When_ItIsSaved(bool coachOn, string expected)
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetVoidResult();

        await CreateStorage().SaveCoachAsync(coachOn);

        var invocation = JSInterop.VerifyInvoke("localStorage.setItem");
        invocation.Arguments[0].Should().Be(CoachKey);
        invocation.Arguments[1].Should().Be(expected);
    }

    [Fact]
    public async Task Should_CarryOnWithoutRememberingTheCoach_When_StorageRejectsTheSave()
    {
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("Quota exceeded."));

        var save = () => CreateStorage().SaveCoachAsync(true);

        await save.Should().NotThrowAsync();
    }
}
