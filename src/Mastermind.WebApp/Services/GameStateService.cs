using Mastermind.Core;

using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace Mastermind.WebApp.Services;

// The player keeps three games: free play, the day's puzzle and Evil Mastermind. Mode says
// which one is on screen, and every board-facing member below reads that one, so switching
// never abandons the others. Only free-play games count toward the stats.
public sealed class GameStateService(ISecretCodeGenerator secretCodeGenerator, IWebAssemblyHostEnvironment hostEnvironment)
{
    // Debug mode shows the secret code, so only a Development build honors it. The environment
    // is fixed when the app is built: `dotnet run` and `dotnet build` (Debug or Release) bake in
    // Development, while `dotnet publish`, which deploys the online version, leaves it out and
    // the app falls back to Production. This hides the code from casual players, not from
    // anyone reading the app's memory or storage: the code lives in the browser either way.
    private readonly bool _isDebugAllowed = hostEnvironment.IsDevelopment();

    private Round? _freePlay;
    private Round? _daily;
    private Round? _evil;

    public GameMode Mode { get; private set; } = GameMode.FreePlay;

    public bool HasEvilGame => _evil is not null;

    // The date of the daily puzzle being kept, whether or not it is on screen.
    public DateOnly? DailyDate => _daily?.Date;

    public BoardConfig BoardConfig => Current?.Game.BoardConfig ?? BoardConfig.Standard;

    public IReadOnlyList<GuessRecord> History => Current?.Game.History ?? [];

    public bool IsGameOver => Current is { Game.Status: not GameStatus.InProgress };

    public bool HasWon => Current is { Game.Status: GameStatus.CodeBreakerWon };

    // How many guesses the win on screen took, for the stats chart to point at; null unless
    // the game is a win the stats counted (not a daily, Evil or debug game).
    public int? CountedWinGuessCount =>
        Current is { CountsTowardStats: true, Game.Status: GameStatus.CodeBreakerWon } round
            ? round.Game.History.Count
            : null;

    public bool IsDebugMode { get; private set; }

    // Debug mode is read once per game: toggling it mid-game must not reveal
    // (or hide) the code of a game already being played. A restored game keeps the flag it
    // was saved with, but storage is the player's to edit, so outside Development the flag
    // only keeps the game out of the stats and never shows the code.
    public IReadOnlyList<CodePeg>? RevealedSecretCode =>
        Current is { } round && ((round.RevealSecretFromStart && _isDebugAllowed) || IsGameOver)
            ? round.Game.SecretCode
            : null;

    public IReadOnlyList<CodePeg> AvailableColors { get; } = Array.AsReadOnly(Enum.GetValues<CodePeg>());

    // Only free-play games played without the secret showing count, and each is
    // recorded once, at the moment it ends: restoring a finished game from
    // storage records nothing, so a reload cannot count it again.
    public GameStats Stats { get; private set; } = GameStats.Empty;

    // Reviewed once per change to a game's history rather than on every render;
    // the page shows the notes only when the player has the coach switched on.
    public IReadOnlyList<CoachNote> CoachNotes => Current?.CoachNotes ?? [];

    private Round? Current => Mode switch
    {
        GameMode.Daily => _daily,
        GameMode.Evil => _evil,
        _ => _freePlay,
    };

    // Switches debug mode for the games started from now on; outside Development the request
    // is ignored.
    public void RequestDebugMode(bool requested) => IsDebugMode = requested && _isDebugAllowed;

    // Starts a new game of the mode on screen: a free-play game, or an Evil one. The day's
    // puzzle has no new game, so on it this does nothing; and no mode ever counts a loss
    // against a free-play game the player isn't looking at.
    public void StartNewGame()
    {
        switch (Mode)
        {
            case GameMode.Evil:
                StartNewEvilGame();
                return;
            case GameMode.Daily:
                return;
        }

        // Walking away from a game in progress counts as a loss, so restarting
        // cannot protect a streak. A game with no guesses yet was never played.
        if (_freePlay is { Game: { Status: GameStatus.InProgress, History.Count: > 0 }, CountsTowardStats: true })
        {
            Stats = Stats.RecordLoss();
        }

        _freePlay = new Round(GameMode.FreePlay, new Game(secretCodeGenerator), IsDebugMode);
        Mode = GameMode.FreePlay;
    }

    // Opens a free-play game for a player who has none, so the board is ready to play from
    // the start; a game already kept is left as it is. A saved game that loads afterwards
    // replaces this one.
    public void OpenFirstGame()
    {
        _freePlay ??= new Round(GameMode.FreePlay, new Game(secretCodeGenerator), IsDebugMode);
    }

    // Shows the free-play game, as it was left.
    public void ShowFreePlay() => Mode = GameMode.FreePlay;

    // Shows the given day's puzzle: the one already kept if it is that day's, otherwise a
    // fresh one, since a new day replaces yesterday's puzzle. A later day's puzzle is kept:
    // a clock that steps back must not swap it for an earlier one.
    public void StartDaily(DateOnly today)
    {
        if (_daily is not { Date: { } kept } || kept < today)
        {
            _daily = new Round(GameMode.Daily, new Game(DailyPuzzle.SecretCodeFor(today)), IsDebugMode, today);
        }

        Mode = GameMode.Daily;
    }

    // Shows the Evil Mastermind game, as it was left, or a new one if there is none yet.
    public void StartEvil()
    {
        _evil ??= NewEvilRound();
        Mode = GameMode.Evil;
    }

    // Replaces the Evil Mastermind game with a new one and shows it.
    public void StartNewEvilGame()
    {
        _evil = NewEvilRound();
        Mode = GameMode.Evil;
    }

    public bool TrySubmitGuess(CodePeg[] guess, out Response response, out string? error)
    {
        if (Current is not { } round)
        {
            response = default;
            error = "Start a new game to play.";
            return false;
        }

        try
        {
            response = round.Game.Guess(guess);
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            response = default;
            error = exception.Message;
            return false;
        }

        if (round.CountsTowardStats)
        {
            Stats = round.Game.Status switch
            {
                GameStatus.CodeBreakerWon => Stats.RecordWin(round.Game.History.Count),
                GameStatus.CodeMakerWon => Stats.RecordLoss(),
                _ => Stats,
            };
        }

        round.Review();
        error = null;
        return true;
    }

    // Brings in what storage holds, which another tab may have written since this one last
    // read it. A stored game that differs from the one kept replaces it, if it is playable; a
    // missing one leaves the kept game alone, since this tab's own save may have failed.
    // Returns whether the game on screen was replaced, so the page can clear its board.
    public bool ApplyStored(StoredState stored, DateOnly today)
    {
        if (stored.Stats is { } stats)
        {
            TryRestoreStats(stats);
        }

        var freePlayReplaced = stored.Game is { } game && !IsKept(_freePlay, game) && TryRestore(game);
        var dailyReplaced = stored.Daily is { } daily && !IsKept(_daily, daily) && TryRestoreDaily(daily, today);
        var evilReplaced = stored.Evil is { } evil && !HasTheGuesses(_evil, evil.Guesses) && TryRestoreEvil(evil);

        return Mode switch
        {
            GameMode.Daily => dailyReplaced,
            GameMode.Evil => evilReplaced,
            _ => freePlayReplaced,
        };
    }

    public bool TryRestoreStats(GameStats stats)
    {
        if (!stats.IsConsistent()) return false;

        Stats = stats;
        return true;
    }

    public SavedGame? CreateSavedGame() =>
        _freePlay is null
            ? null
            : new SavedGame([.. _freePlay.Game.SecretCode], GuessesOf(_freePlay), _freePlay.RevealSecretFromStart);

    public SavedDailyGame? CreateSavedDailyGame() =>
        _daily is { Date: { } date } ? new SavedDailyGame(date, GuessesOf(_daily), _daily.RevealSecretFromStart) : null;

    public SavedEvilGame? CreateSavedEvilGame() =>
        _evil is null ? null : new SavedEvilGame(GuessesOf(_evil));

    // A save comes from browser storage, which the player can edit, so it is
    // validated rather than trusted: every code must be present (JSON's
    // nullable checks stop at the properties, not the array items) and every
    // peg a real color (the enum would otherwise index past the board's color
    // counts), and replaying the guesses through Game rejects wrong lengths and
    // guesses after the end. A rejected save leaves the current game untouched.
    // A restored game is kept for its mode; the mode on screen is unchanged.
    public bool TryRestore(SavedGame savedGame)
    {
        if (!AreRealCodes(savedGame.Guesses.Prepend(savedGame.SecretCode))) return false;
        if (Replay(() => new Game(savedGame.SecretCode), savedGame.Guesses) is not { } game) return false;

        _freePlay = new Round(GameMode.FreePlay, game, savedGame.RevealSecretFromStart);
        return true;
    }

    // Validated like a free-play save, and only today's puzzle is restored: a save from
    // another day belongs to a puzzle that is no longer the daily one.
    public bool TryRestoreDaily(SavedDailyGame savedDailyGame, DateOnly today)
    {
        if (savedDailyGame.Date != today) return false;
        if (!AreRealCodes(savedDailyGame.Guesses)) return false;
        if (Replay(() => new Game(DailyPuzzle.SecretCodeFor(today)), savedDailyGame.Guesses) is not { } game) return false;

        _daily = new Round(GameMode.Daily, game, savedDailyGame.RevealSecretFromStart, today);
        return true;
    }

    // Validated like the others; replaying the guesses against a new evil code maker gives
    // back exactly the answers it gave the first time.
    public bool TryRestoreEvil(SavedEvilGame savedEvilGame)
    {
        if (!AreRealCodes(savedEvilGame.Guesses)) return false;
        if (Replay(() => new Game(new EvilCodeMaker()), savedEvilGame.Guesses) is not { } game) return false;

        _evil = new Round(GameMode.Evil, game, revealSecretFromStart: false);
        return true;
    }

    // The evil code maker has no code to reveal up front, so debug mode shows nothing.
    private static Round NewEvilRound() =>
        new(GameMode.Evil, new Game(new EvilCodeMaker()), revealSecretFromStart: false);

    private static CodePeg[][] GuessesOf(Round round) => [.. round.Game.History.Select(record => record.Guess.ToArray())];

    private static bool AreRealCodes(IEnumerable<CodePeg[]> codes) =>
        codes.All(code => code is not null && code.All(Enum.IsDefined));

    private static bool IsKept(Round? round, SavedGame savedGame) =>
        round is not null
        && round.Game.SecretCode.SequenceEqual(savedGame.SecretCode)
        && round.RevealSecretFromStart == savedGame.RevealSecretFromStart
        && HasTheGuesses(round, savedGame.Guesses);

    private static bool IsKept(Round? round, SavedDailyGame savedDailyGame) =>
        round is not null
        && round.Date == savedDailyGame.Date
        && round.RevealSecretFromStart == savedDailyGame.RevealSecretFromStart
        && HasTheGuesses(round, savedDailyGame.Guesses);

    // A stored guess can be null (JSON's nullable checks stop at the array), and then it is
    // not the kept game's.
    private static bool HasTheGuesses(Round? round, CodePeg[][] guesses) =>
        round is not null
        && round.Game.History.Count == guesses.Length
        && round.Game.History.Zip(guesses).All(pair => pair.Second is not null && pair.First.Guess.SequenceEqual(pair.Second));

    private static Game? Replay(Func<Game> startGame, CodePeg[][] guesses)
    {
        try
        {
            var game = startGame();
            foreach (var guess in guesses)
            {
                game.Guess(guess);
            }

            return game;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    // One of the player's games, with what the page needs alongside it. Date is set only for
    // the daily puzzle.
    private sealed class Round(GameMode kind, Game game, bool revealSecretFromStart, DateOnly? date = null)
    {
        public Game Game { get; } = game;

        public bool RevealSecretFromStart { get; } = revealSecretFromStart;

        public DateOnly? Date { get; } = date;

        public bool CountsTowardStats => kind is GameMode.FreePlay && !RevealSecretFromStart;

        public IReadOnlyList<CoachNote> CoachNotes { get; private set; } = Coach.Review(game.History);

        public void Review() => CoachNotes = Coach.Review(Game.History);
    }
}
