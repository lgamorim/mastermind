using Mastermind.Core;
using Mastermind.WebApp.Components;
using Mastermind.WebApp.Services;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Mastermind.WebApp.Pages;

public partial class Game : IAsyncDisposable
{
    private CodePeg?[] _guessSlots = new CodePeg?[BoardConfig.Standard.ShieldSize];
    private string? _submitError;
    private CodePeg? _draggedColor;
    private CodePeg? _selectedColor;
    private int? _dragOverSlot;

    // What the page's live region last said; cleared when the board is, so the same words
    // about the next game are still read out.
    private string? _announcement;

    // Focus moves after a guess is played: the Submit button it was on is disabled once the
    // row clears, and gone once the game ends. It goes to the next row's first hole, or to
    // the result.
    private readonly ElementReference[] _activeHoles = new ElementReference[BoardConfig.Standard.ShieldSize];
    private ElementReference _resultBanner;
    private bool _focusAfterGuess;

    // Off by default so the classic game stays unaided; the player opts in to
    // the coach's counts and contradiction warnings.
    private bool _coachOn;

    // The outcome of the last Share click; the fallback text is shown when the
    // browser would not let the page write to the clipboard.
    private string? _shareStatus;
    private string? _shareFallbackText;

    // Until the saved games and stats have loaded, the page offers no way to play: a game
    // started, a mode opened or a result recorded meanwhile would be overwritten by the
    // save, or overwrite it.
    private bool _isLoadingSavedState = true;

    // Lets the browser call the page when another tab changes the saved state.
    private DotNetObjectReference<Game>? _storageListener;

    // Cancelled when the page closes, so a first load still running then stops short of
    // listening for other tabs: nothing would ever stop that listener.
    private readonly CancellationTokenSource _closing = new();

    // The player's local date, read from the clock once and kept, so every part of a render
    // agrees on it even across midnight. It is read again when the page renders with new
    // parameters, before each move, and at local midnight, when the timer re-renders the
    // page so the Daily button and banner move on without a click.
    private DateOnly _today;
    private ITimer? _midnightTimer;

    // Read as text, not bool: a typed-in ?debug=1 or ?debug=yes would otherwise fail to bind
    // and take the page down.
    [SupplyParameterFromQuery(Name = "debug")]
    [Parameter]
    public string? Debug { get; set; }

    // default!: the framework assigns every [Inject] property before any member of the component
    // runs, so this is never observed null.
    [Inject]
    private GameStateService GameState { get; set; } = default!;

    // default!: assigned by the framework before use, as GameState above.
    [Inject]
    private GameStorage Storage { get; set; } = default!;

    // default!: assigned by the framework before use, as GameState above.
    [Inject]
    private TimeProvider Clock { get; set; } = default!;

    // default!: assigned by the framework before use, as GameState above.
    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    // default!: assigned by the framework before use, as GameState above.
    [Inject]
    private CurrentTheme CurrentTheme { get; set; } = default!;

    private bool AllSlotsFilled => _guessSlots.All(slot => slot is not null);

    // Switched on, the Coach button's label is a bare count. Its name stays Coach, so it
    // doesn't change with every count; the coach's count sentence describes it, and its
    // tooltip says the same.
    private string? CoachTooltip => _coachOn ? CoachCount.Sentence(GameState.CoachNotes) : null;

    private string NewPuzzleMessage => $"A new puzzle is out: Daily #{DailyPuzzle.NumberFor(Today)}. Choose it above when you're ready.";

    // The daily puzzle follows the player's own calendar, changing at their local midnight.
    private DateOnly Today => _today;

    // Hidden if the clock reads earlier than the first puzzle, which has no number.
    private bool DailyAvailable => Today >= DailyPuzzle.FirstDate;

    private bool IsFreePlay => GameState.Mode is GameMode.FreePlay;

    private bool IsDaily => GameState.Mode is GameMode.Daily;

    private bool IsEvil => GameState.Mode is GameMode.Evil;

    // A page left open past local midnight can still be showing yesterday's puzzle. The
    // player may finish it, but the Daily button then stands for the new day's puzzle, and
    // yesterday's game is no longer saved: its save would be dropped on the next load anyway.
    // A later day's puzzle, left by a clock that stepped back, still counts as today's.
    private bool IsShowingTodaysDaily => IsDaily && !IsShowingAnEarlierDaily;

    private bool IsShowingAnEarlierDaily => IsDaily && GameState.DailyDate < Today;

    protected override void OnInitialized()
    {
        var now = Clock.GetLocalNow();
        _today = DateOnly.FromDateTime(now.DateTime);
        _midnightTimer = Clock.CreateTimer(_ => _ = InvokeAsync(OnMidnight), null, UntilMidnight(now), Timeout.InfiniteTimeSpan);
        CurrentTheme.Changed += OnThemeChanged;
    }

    // The played rows call black key pegs by the theme's word for them. The theme menu sets
    // it outside this page's event handlers.
    private void OnThemeChanged() => _ = InvokeAsync(StateHasChanged);

    // ?debug=true (or 1, yes, on) asks to show the secret code; GameStateService honors it
    // only in a Development build, so the online version ignores it.
    //
    // The first game opens here, after debug mode is known, so the board is ready
    // from the first render. It is not saved: a saved game may still be loading,
    // and replaces it if the player has not guessed in it yet.
    protected override void OnParametersSet()
    {
        ReadToday();
        GameState.RequestDebugMode(IsSwitchedOn(Debug));
        GameState.OpenFirstGame();
    }

    private void ReadToday() => _today = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);

    // A timer that fires a little early or late only shifts when the page catches up: each
    // firing reads the clock again and aims at the next midnight from there.
    private void OnMidnight()
    {
        var now = Clock.GetLocalNow();
        _today = DateOnly.FromDateTime(now.DateTime);
        _midnightTimer?.Change(UntilMidnight(now), Timeout.InfiniteTimeSpan);
        if (IsShowingAnEarlierDaily)
        {
            _announcement = NewPuzzleMessage;
        }

        // Fired by a timer, outside any event handler Blazor would re-render after.
        StateHasChanged();
    }

    private static TimeSpan UntilMidnight(DateTimeOffset now) => now.Date.AddDays(1) - now.DateTime;

    private static bool IsSwitchedOn(string? value) =>
        value?.ToLowerInvariant() is "true" or "1" or "yes" or "on";

    private static string ToPegClass(CodePeg color) => $"peg--{color.ToString().ToLowerInvariant()}";

    private static string ToSlotLabel(int slotIndex, CodePeg? color) =>
        $"Hole {slotIndex + 1}, {(color is { } peg ? peg.ToString() : "empty")}";

    private static IReadOnlyList<string> GetKeyPegDots(Response response, int pegCount)
    {
        var dots = new string[pegCount];
        var i = 0;
        for (; i < response.BlackKeyPegs; i++) dots[i] = "key-black";
        for (; i < response.BlackKeyPegs + response.WhiteKeyPegs; i++) dots[i] = "key-white";
        for (; i < pegCount; i++) dots[i] = "key-empty";
        return dots;
    }

    // localStorage is reached through JS interop, which is only available once
    // the page has rendered, so the stats and saved games are picked up here
    // rather than in OnInitialized; play stays disabled until they are in. From
    // then on the page listens for other tabs writing to storage.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await LoadSavedStateAsync();
        }
        else if (_focusAfterGuess)
        {
            _focusAfterGuess = false;
            await (GameState.IsGameOver ? _resultBanner : _activeHoles[0]).FocusAsync();
        }
    }

    private async Task LoadSavedStateAsync()
    {
        await SyncWithStorageAsync();
        var coachOn = await Storage.LoadCoachAsync();
        if (_closing.IsCancellationRequested) return;

        _coachOn = coachOn ?? false;

        _isLoadingSavedState = false;
        _storageListener = DotNetObjectReference.Create(this);
        await Storage.WatchAsync(_storageListener);

        // Loaded outside any event handler, so Blazor does not re-render on its own.
        await InvokeAsync(StateHasChanged);
    }

    // Called by the browser when another tab has written to storage; the page listens only
    // once its first load is done.
    [JSInvokable("OnStoredStateChanged")]
    public async Task OnStoredStateChangedAsync()
    {
        await SyncWithStorageAsync();

        // Called from JavaScript, outside any event handler Blazor would re-render after.
        await InvokeAsync(StateHasChanged);
    }

    public async ValueTask DisposeAsync()
    {
        _closing.Cancel();
        _closing.Dispose();
        _midnightTimer?.Dispose();
        CurrentTheme.Changed -= OnThemeChanged;
        if (_storageListener is null) return;

        try
        {
            await Storage.UnwatchAsync();
        }
        catch (JSDisconnectedException)
        {
            // The page is already gone, and its listener with it.
        }

        _storageListener.Dispose();
    }

    // Two tabs share one storage, and the browser's report of the other tab's writes can
    // come late or not at all (a tab restored from the back-forward cache misses them). So
    // every move reads storage first and plays on what it holds, rather than writing over
    // it. Returns whether the game on screen changed, in which case its board is cleared.
    private async Task<bool> SyncWithStorageAsync()
    {
        ReadToday();
        var replaced = GameState.ApplyStored(await Storage.LoadAsync(), Today);
        if (replaced)
        {
            ResetBoardInput();
        }

        return replaced;
    }

    private async Task StartNewGame()
    {
        await SyncWithStorageAsync();
        var statsBefore = GameState.Stats;
        GameState.StartNewGame();
        ResetBoardInput();
        await SaveProgressAsync(statsBefore);
    }

    // Remembered in storage, like the game, so a reload doesn't switch the coach off.
    private async Task ToggleCoach()
    {
        _coachOn = !_coachOn;
        await Storage.SaveCoachAsync(_coachOn);
    }

    // Pressing the mode already on screen changes nothing, the pegs placed included.
    private async Task OpenFreePlay()
    {
        if (IsFreePlay) return;

        await SyncWithStorageAsync();
        GameState.ShowFreePlay();
        ResetBoardInput();
    }

    private async Task OpenEvil()
    {
        if (IsEvil) return;

        await SyncWithStorageAsync();
        GameState.StartEvil();
        ResetBoardInput();
    }

    private async Task StartNewEvilGame()
    {
        await SyncWithStorageAsync();
        var statsBefore = GameState.Stats;
        GameState.StartNewEvilGame();
        ResetBoardInput();
        await SaveProgressAsync(statsBefore);
    }

    // Storage is read first, so a puzzle another tab has played or finished today opens as
    // it stands rather than afresh.
    private async Task OpenDaily()
    {
        // Read first: the puzzle on screen may have become yesterday's since the last read.
        ReadToday();
        if (IsShowingTodaysDaily) return;

        await SyncWithStorageAsync();
        GameState.StartDaily(Today);
        ResetBoardInput();
    }

    private void ResetBoardInput()
    {
        _guessSlots = new CodePeg?[GameState.BoardConfig.ShieldSize];
        _submitError = null;
        _draggedColor = null;
        _selectedColor = null;
        _dragOverSlot = null;
        _shareStatus = null;
        _shareFallbackText = null;
        _announcement = null;
    }

    private string ResultMessage()
    {
        var guesses = GameState.History.Count;
        var plural = guesses == 1 ? "" : "es";

        return (GameState.Mode, GameState.DailyDate, GameState.HasWon) switch
        {
            (GameMode.Daily, { } date, true) => $"You cracked Daily #{DailyPuzzle.NumberFor(date)} in {guesses} guess{plural}!",
            // After midnight the banner above already says the new puzzle is out.
            (GameMode.Daily, { } date, false) when date < Today => $"Daily #{DailyPuzzle.NumberFor(date)} kept its secret.",
            (GameMode.Daily, { } date, false) => $"Daily #{DailyPuzzle.NumberFor(date)} kept its secret. A new puzzle starts at midnight.",
            (GameMode.Evil, _, true) => $"You beat the Evil Code Maker in {guesses} guess{plural}!",
            (GameMode.Evil, _, false) => "The Evil Code Maker got away. It settled on the code shown above.",
            (_, _, true) => $"You cracked the code in {guesses} guess{plural}!",
            _ => "The Code Maker wins — better luck next time!",
        };
    }

    // Copies the spoiler-free result. The clipboard can refuse (permissions, an
    // insecure page), so on failure the text is shown for the player to copy by hand.
    private async Task ShareResultAsync()
    {
        if (GameState.DailyDate is not { } date) return;

        var text = DailyShareText.Create(DailyPuzzle.NumberFor(date), GameState.History, GameState.HasWon);

        // Cleared first, so a second click with the same outcome is read out again: the page
        // renders while the browser answers.
        _announcement = null;
        try
        {
            await JS.InvokeVoidAsync("navigator.clipboard.writeText", text);
            _shareStatus = "Copied to your clipboard.";
            _shareFallbackText = null;
        }
        catch (JSException)
        {
            _shareStatus = "Your browser didn't allow copying, so copy it from the box below.";
            _shareFallbackText = text;
        }

        _announcement = _shareStatus;
    }

    // Saves the game on screen after every move, and the stats only when the
    // move changed them (a game ended or was abandoned). GameStats is immutable,
    // so a changed record is a different instance. Only free-play games change the
    // stats, and New Game, which can abandon one, always shows free play, so changed
    // stats are saved with the free-play game in a single write.
    private async Task SaveProgressAsync(GameStats statsBefore)
    {
        var statsChanged = !ReferenceEquals(GameState.Stats, statsBefore);

        if (IsDaily)
        {
            if (IsShowingTodaysDaily && GameState.CreateSavedDailyGame() is { } savedDaily)
            {
                await Storage.SaveDailyGameAsync(savedDaily);
            }
        }
        else if (IsEvil)
        {
            if (GameState.CreateSavedEvilGame() is { } savedEvil)
            {
                await Storage.SaveEvilGameAsync(savedEvil);
            }
        }
        else if (GameState.CreateSavedGame() is { } savedGame)
        {
            await (statsChanged ? Storage.SaveGameAndStatsAsync(savedGame, GameState.Stats) : Storage.SaveGameAsync(savedGame));
        }
    }

    // Tapping is the only way in on a touch device, where HTML5 drag events are
    // never emitted: pick a color, then tap holes to fill them. Tapping the
    // selected color again puts tapping back into clear-the-hole mode.
    private void OnPaletteClick(CodePeg color)
    {
        _selectedColor = _selectedColor == color ? null : color;
    }

    private void OnPaletteDragStart(CodePeg color)
    {
        _draggedColor = color;
    }

    private void OnPaletteDragEnd()
    {
        _draggedColor = null;
        _dragOverSlot = null;
    }

    // dragenter on the slot being entered fires before dragleave on the one
    // being left, so only the slot that still owns the highlight may clear it --
    // otherwise the ring vanishes for the whole sweep across a row.
    private void OnSlotDragLeave(int slotIndex)
    {
        if (_dragOverSlot == slotIndex)
        {
            _dragOverSlot = null;
        }
    }

    private void OnSlotDrop(int slotIndex)
    {
        if (_draggedColor.HasValue)
        {
            _guessSlots[slotIndex] = _draggedColor;
        }

        _dragOverSlot = null;
        ClearSubmitError();
    }

    // With a color selected the tap places it (and keeps the selection, so the
    // rest of the row can be filled with one tap each); with none selected it
    // clears the hole, which is what a click did before tapping existed.
    private void OnSlotClick(int slotIndex)
    {
        _guessSlots[slotIndex] = _selectedColor;
        ClearSubmitError();
    }

    // The message describes the board as it was at the last submit; the moment
    // the player edits a slot it is stale, so it must not linger next to a
    // Submit button that may already be enabled again.
    private void ClearSubmitError()
    {
        _submitError = null;
    }

    private async Task SubmitGuess()
    {
        // The disabled Submit button is UX only -- it is the caller's courtesy,
        // not a guarantee. Without this guard an empty slot throws out of
        // Nullable<T>.Value, and on WebAssembly there is no circuit to recover:
        // the whole app drops into the unhandled-error banner.
        if (!AllSlotsFilled)
        {
            _submitError = "Fill every hole before submitting.";
            return;
        }

        // Every slot is non-null here, guarded immediately above.
        var guess = _guessSlots.Select(slot => slot!.Value).ToArray();

        // The guess was made on a board another tab has since played on.
        if (await SyncWithStorageAsync())
        {
            _submitError = "This game was played on in another tab, so your guess was not submitted.";
            return;
        }

        var statsBefore = GameState.Stats;

        if (GameState.TrySubmitGuess(guess, out var response, out var error))
        {
            Array.Clear(_guessSlots);
            _submitError = null;
            _draggedColor = null;
            _selectedColor = null;
            _dragOverSlot = null;
            _announcement = $"Guess {GameState.History.Count}: {GuessReport.Describe(guess, response, CurrentTheme.BlackKeyPegWord)}"
                + (GameState.IsGameOver ? $" {ResultMessage()}" : "");
            _focusAfterGuess = true;
            await SaveProgressAsync(statsBefore);
        }
        else
        {
            _submitError = error;
        }
    }
}
