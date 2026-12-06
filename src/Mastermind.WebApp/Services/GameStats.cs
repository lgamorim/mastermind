using System.Collections.Immutable;
using System.Text.Json.Serialization;

using Mastermind.Core;

namespace Mastermind.WebApp.Services;

// The player's record across games, kept in the browser next to the saved
// game. Immutable all the way down (the counts are an ImmutableArray):
// recording a game returns new stats, so a value read for rendering never
// changes underneath the page, and a changed record is a new instance.
// WinsByGuessCount[i] counts the wins that took i + 1 guesses, one bucket per
// board row.
public sealed record GameStats(int GamesPlayed, int Wins, int CurrentStreak, int MaxStreak, ImmutableArray<int> WinsByGuessCount)
{
    public static GameStats Empty => new(0, 0, 0, 0, ImmutableArray.Create(new int[BoardConfig.Standard.TotalRows]));

    // Derived from the stored counts, so it is never stored itself. Rounded to a whole percent,
    // except that a record with a loss never reads 100% and one with a win never reads 0%.
    [JsonIgnore]
    public int WinRatePercent => GamesPlayed == 0
        ? 0
        : Math.Clamp(
            (int)Math.Round(100.0 * Wins / GamesPlayed, MidpointRounding.AwayFromZero),
            Wins > 0 ? 1 : 0,
            Wins < GamesPlayed ? 99 : 100);

    public GameStats RecordWin(int guessCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(guessCount, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(guessCount, WinsByGuessCount.Length);

        var winsByGuessCount = WinsByGuessCount.SetItem(guessCount - 1, WinsByGuessCount[guessCount - 1] + 1);
        var currentStreak = CurrentStreak + 1;

        return new GameStats(GamesPlayed + 1, Wins + 1, currentStreak, Math.Max(MaxStreak, currentStreak), winsByGuessCount);
    }

    public GameStats RecordLoss() => this with { GamesPlayed = GamesPlayed + 1, CurrentStreak = 0 };

    // Stats come back from browser storage, which the player can edit, so
    // they are checked for numbers that could not have come from playing
    // before they are shown or added to. The distribution is summed as a long so
    // huge counts cannot overflow the check, and GamesPlayed must leave room for one
    // more game; every other count is at most GamesPlayed, so recording a game can
    // never wrap any of them.
    public bool IsConsistent() =>
        !WinsByGuessCount.IsDefault
        && WinsByGuessCount.Length == BoardConfig.Standard.TotalRows
        && WinsByGuessCount.All(count => count >= 0)
        && WinsByGuessCount.Sum(count => (long)count) == Wins
        && GamesPlayed < int.MaxValue
        && Wins >= 0
        && Wins <= GamesPlayed
        && CurrentStreak >= 0
        && CurrentStreak <= MaxStreak
        && MaxStreak <= Wins
        && StreaksFitTheGames();

    // The losses split the games into runs of wins: one run per loss, plus the run since
    // the last loss, which is the current streak. The other runs must hold the remaining
    // wins without any of them passing the best streak, and if the current streak is not
    // the best one, one of those runs must reach it.
    private bool StreaksFitTheGames()
    {
        long losses = GamesPlayed - Wins;
        long otherWins = Wins - CurrentStreak;

        return otherWins <= losses * MaxStreak
            && (CurrentStreak == MaxStreak || otherWins >= MaxStreak);
    }
}
