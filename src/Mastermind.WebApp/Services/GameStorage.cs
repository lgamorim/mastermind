using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.JSInterop;

namespace Mastermind.WebApp.Services;

// Keeps the current game and the player's stats in the browser's
// localStorage so a reload does not lose them. Storage is a convenience,
// never a requirement: if it is blocked (private browsing, quota) or an entry
// is damaged, the player simply starts fresh instead of the app failing. Call
// only from event handlers or OnAfterRenderAsync, where JS interop is
// available.
public sealed class GameStorage(IJSRuntime jsRuntime)
{
    // Versioned so a future change to a stored shape can ignore old entries
    // rather than misread them.
    private const string GameKey = "mastermind.savedGame.v1";
    private const string StatsKey = "mastermind.stats.v1";
    private const string DailyKey = "mastermind.daily.v1";
    private const string EvilKey = "mastermind.evil.v1";
    private const string CoachKey = "mastermind.coach.v1";

    // Everything the game keeps, read afresh: another tab may have written any of it.
    public async Task<StoredState> LoadAsync() =>
        new(await LoadStatsAsync(), await LoadGameAsync(), await LoadDailyGameAsync(), await LoadEvilGameAsync());

    // Asks the browser to report when another tab changes one of the game's entries, by
    // calling the listener's OnStoredStateChanged; the tab that writes is never told.
    public async Task WatchAsync<T>(DotNetObjectReference<T> listener)
        where T : class =>
        await jsRuntime.InvokeVoidAsync("mastermindStorage.watch", listener, new[] { GameKey, StatsKey, DailyKey, EvilKey });

    public async Task UnwatchAsync() => await jsRuntime.InvokeVoidAsync("mastermindStorage.unwatch");

    public Task<SavedGame?> LoadGameAsync() => LoadAsync(GameKey, GameStorageJsonContext.Default.SavedGame);

    public Task SaveGameAsync(SavedGame savedGame) => SaveAsync(GameKey, savedGame, GameStorageJsonContext.Default.SavedGame);

    public Task<GameStats?> LoadStatsAsync() => LoadAsync(StatsKey, GameStorageJsonContext.Default.GameStats);

    // A finished game and the result it recorded are written by one call that stores both or
    // neither (wwwroot/js/storage.js): kept apart, a refused or interrupted write could keep
    // the finished game without its result, or count the result while the game reloads open.
    public async Task SaveGameAndStatsAsync(SavedGame savedGame, GameStats stats)
    {
        string[][] entries =
        [
            [GameKey, JsonSerializer.Serialize(savedGame, GameStorageJsonContext.Default.SavedGame)],
            [StatsKey, JsonSerializer.Serialize(stats, GameStorageJsonContext.Default.GameStats)],
        ];

        try
        {
            await jsRuntime.InvokeVoidAsync("mastermindStorage.setItems", (object)entries);
        }
        catch (JSException)
        {
            // Storage refused the write; the game carries on, just unsaved.
            await RemoveAsync(GameKey);
        }
    }

    // Whether the player last left the coach on; null when nothing usable is stored.
    public async Task<bool?> LoadCoachAsync()
    {
        try
        {
            return await jsRuntime.InvokeAsync<string?>("localStorage.getItem", CoachKey) switch
            {
                "true" => true,
                "false" => false,
                _ => null,
            };
        }
        catch (JSException)
        {
            return null;
        }
    }

    public async Task SaveCoachAsync(bool coachOn)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync("localStorage.setItem", CoachKey, coachOn ? "true" : "false");
        }
        catch (JSException)
        {
            // Storage refused the write; the coach stays as it is, just not remembered.
        }
    }

    public Task<SavedDailyGame?> LoadDailyGameAsync() => LoadAsync(DailyKey, GameStorageJsonContext.Default.SavedDailyGame);

    public Task SaveDailyGameAsync(SavedDailyGame savedDailyGame) =>
        SaveAsync(DailyKey, savedDailyGame, GameStorageJsonContext.Default.SavedDailyGame);

    public Task<SavedEvilGame?> LoadEvilGameAsync() => LoadAsync(EvilKey, GameStorageJsonContext.Default.SavedEvilGame);

    public Task SaveEvilGameAsync(SavedEvilGame savedEvilGame) =>
        SaveAsync(EvilKey, savedEvilGame, GameStorageJsonContext.Default.SavedEvilGame);

    private async Task<T?> LoadAsync<T>(string key, JsonTypeInfo<T> typeInfo)
        where T : class
    {
        try
        {
            var json = await jsRuntime.InvokeAsync<string?>("localStorage.getItem", key);
            return json is null ? null : JsonSerializer.Deserialize(json, typeInfo);
        }
        catch (Exception exception) when (exception is JSException or JsonException)
        {
            return null;
        }
    }

    private async Task SaveAsync<T>(string key, T value, JsonTypeInfo<T> typeInfo)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync("localStorage.setItem", key, JsonSerializer.Serialize(value, typeInfo));
        }
        catch (JSException)
        {
            // Storage refused the write; the game carries on, just unsaved.
            await RemoveAsync(key);
        }
    }

    // A refused save would leave the previous one behind, which a reload would bring back:
    // an earlier position of the game, with the guesses since then free to play again. The
    // stats are never removed, so they keep the last record that was saved.
    private async Task RemoveAsync(string key)
    {
        try
        {
            await jsRuntime.InvokeVoidAsync("localStorage.removeItem", key);
        }
        catch (JSException)
        {
            // Storage is blocked altogether, so there is no earlier save to come back either.
        }
    }
}

// What GameStorage.LoadAsync read; an entry is null when it is missing or damaged.
public sealed record StoredState(GameStats? Stats = null, SavedGame? Game = null, SavedDailyGame? Daily = null, SavedEvilGame? Evil = null);

// Source-generated so serialization survives the WebAssembly publish's
// trimming. Colors are stored by name, and missing or null fields fail
// deserialization instead of yielding a half-built entry.
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(SavedGame))]
[JsonSerializable(typeof(GameStats))]
[JsonSerializable(typeof(SavedDailyGame))]
[JsonSerializable(typeof(SavedEvilGame))]
internal sealed partial class GameStorageJsonContext : JsonSerializerContext;
