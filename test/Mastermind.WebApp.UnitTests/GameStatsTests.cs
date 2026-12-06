using System;
using System.Collections.Generic;
using FluentAssertions;
using Mastermind.WebApp.Services;
using Xunit;

namespace Mastermind.WebApp.UnitTests;

public class GameStatsTests
{
    [Fact]
    public void Should_StartWithNothingRecorded_When_Empty()
    {
        var stats = GameStats.Empty;

        stats.GamesPlayed.Should().Be(0);
        stats.Wins.Should().Be(0);
        stats.CurrentStreak.Should().Be(0);
        stats.MaxStreak.Should().Be(0);
        stats.WinsByGuessCount.Should().HaveCount(10).And.OnlyContain(count => count == 0);
        stats.WinRatePercent.Should().Be(0);
    }

    [Fact]
    public void Should_CountTheWinAndExtendTheStreak_When_AWinIsRecorded()
    {
        var stats = GameStats.Empty.RecordWin(guessCount: 4);

        stats.GamesPlayed.Should().Be(1);
        stats.Wins.Should().Be(1);
        stats.CurrentStreak.Should().Be(1);
        stats.MaxStreak.Should().Be(1);
        stats.WinsByGuessCount.Should().Equal(0, 0, 0, 1, 0, 0, 0, 0, 0, 0);
    }

    [Fact]
    public void Should_ResetTheStreakButKeepTheBest_When_ALossFollowsWins()
    {
        var stats = GameStats.Empty.RecordWin(3).RecordWin(5).RecordLoss();

        stats.GamesPlayed.Should().Be(3);
        stats.Wins.Should().Be(2);
        stats.CurrentStreak.Should().Be(0);
        stats.MaxStreak.Should().Be(2);
    }

    [Fact]
    public void Should_RaiseTheBestStreak_When_TheCurrentStreakPassesIt()
    {
        var stats = GameStats.Empty.RecordWin(1).RecordLoss().RecordWin(2).RecordWin(2);

        stats.CurrentStreak.Should().Be(2);
        stats.MaxStreak.Should().Be(2);
        stats.WinsByGuessCount.Should().Equal(1, 2, 0, 0, 0, 0, 0, 0, 0, 0);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void Should_AcceptTheFirstAndLastRow_When_AWinIsRecorded(int guessCount)
    {
        var stats = GameStats.Empty.RecordWin(guessCount);

        stats.WinsByGuessCount[guessCount - 1].Should().Be(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void Should_ThrowArgumentOutOfRangeException_When_TheGuessCountIsOffTheBoard(int guessCount)
    {
        var record = () => GameStats.Empty.RecordWin(guessCount);

        record.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Should_LeaveTheOriginalUntouched_When_AWinIsRecorded()
    {
        var before = GameStats.Empty.RecordWin(2);

        before.RecordWin(2);

        before.Wins.Should().Be(1);
        before.WinsByGuessCount[1].Should().Be(1);
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(3, 2, 67)]
    [InlineData(3, 1, 33)]
    [InlineData(4, 4, 100)]
    [InlineData(8, 1, 13)]
    public void Should_RoundTheWinRateToAWholePercent_When_GamesWerePlayed(int played, int wins, int expected)
    {
        var stats = GameStats.Empty;
        for (var i = 0; i < wins; i++) stats = stats.RecordWin(1);
        for (var i = wins; i < played; i++) stats = stats.RecordLoss();

        stats.WinRatePercent.Should().Be(expected);
    }

    // Plain rounding would show 199 wins in 200 as 100% and 1 win in 1,000 as 0%.
    [Theory]
    [InlineData(200, 199, 99)]
    [InlineData(1000, 999, 99)]
    [InlineData(1000, 1, 1)]
    [InlineData(300, 1, 1)]
    public void Should_NotRoundToAPerfectOrEmptyRate_When_ThereIsALossOrAWin(int played, int wins, int expected)
    {
        var stats = GameStats.Empty;
        for (var i = 0; i < wins; i++) stats = stats.RecordWin(1);
        for (var i = wins; i < played; i++) stats = stats.RecordLoss();

        stats.WinRatePercent.Should().Be(expected);
    }

    [Fact]
    public void Should_BeConsistent_When_BuiltByRecordingGames()
    {
        var stats = GameStats.Empty.RecordWin(3).RecordLoss().RecordWin(7).RecordWin(7);

        stats.IsConsistent().Should().BeTrue();
    }

    public static TheoryData<string, GameStats> InconsistentStats => new()
    {
        { "negative games", new GameStats(-1, 0, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "more wins than games", new GameStats(1, 2, 0, 0, [2, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "distribution too short", new GameStats(1, 1, 1, 1, [1, 0, 0]) },
        { "distribution does not add up to the wins", new GameStats(2, 2, 2, 2, [1, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "negative bucket", new GameStats(2, 1, 1, 1, [2, -1, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "current streak above best", new GameStats(3, 3, 3, 2, [3, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "best streak above wins", new GameStats(3, 1, 0, 2, [1, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "missing distribution", new GameStats(0, 0, 0, 0, default) },
        { "negative current streak", new GameStats(1, 1, -1, 1, [1, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
        { "distribution too long", new GameStats(1, 1, 1, 1, [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]) },
    };

    [Theory]
    [MemberData(nameof(InconsistentStats))]
    public void Should_NotBeConsistent_When_TheNumbersContradictEachOther(string scenario, GameStats stats)
    {
        stats.IsConsistent().Should().BeFalse(scenario);
    }

    // Storage is the player's to edit: counts whose total passes int.MaxValue must be
    // turned away, not crash the check (and with it every page load).
    [Fact]
    public void Should_NotBeConsistent_When_TheDistributionAddsUpPastTheLargestCount()
    {
        var stats = new GameStats(5, 0, 0, 0, [int.MaxValue, 1, 0, 0, 0, 0, 0, 0, 0, 0]);

        var check = () => stats.IsConsistent();

        check.Should().NotThrow().Which.Should().BeFalse();
    }

    // Recording one more game would wrap the count to a negative number.
    [Fact]
    public void Should_NotBeConsistent_When_NoFurtherGameCouldBeCounted()
    {
        var full = new GameStats(int.MaxValue, 0, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        var oneShort = new GameStats(int.MaxValue - 1, 0, 0, 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);

        full.IsConsistent().Should().BeFalse();
        oneShort.IsConsistent().Should().BeTrue();
    }

    // A billion losses and a billion-game streak: the streak check multiplies the two,
    // which only fits in a long.
    [Fact]
    public void Should_BeConsistent_When_TheCountsRunIntoTheBillions()
    {
        var stats = new GameStats(2_000_000_000, 1_000_000_000, 1_000_000_000, 1_000_000_000,
            [1_000_000_000, 0, 0, 0, 0, 0, 0, 0, 0, 0]);

        stats.IsConsistent().Should().BeTrue();
    }

    // Plays every run of wins and losses up to seven games long, then checks every
    // combination of the four counts for those lengths: the record is consistent exactly
    // when some run of play produces it. This pins the streak rules from both sides.
    [Fact]
    public void Should_AcceptExactlyTheRecordsPlayCanProduce_When_UpToSevenGamesArePlayed()
    {
        const int MaxGames = 7;
        var reachable = new HashSet<(int Games, int Wins, int Current, int Best)>();
        for (var games = 0; games <= MaxGames; games++)
        {
            for (var outcomes = 0; outcomes < 1 << games; outcomes++)
            {
                var played = GameStats.Empty;
                for (var game = 0; game < games; game++)
                {
                    played = ((outcomes >> game) & 1) == 1 ? played.RecordWin(1) : played.RecordLoss();
                }

                reachable.Add((played.GamesPlayed, played.Wins, played.CurrentStreak, played.MaxStreak));
            }
        }

        var mismatches = new List<string>();
        for (var games = 0; games <= MaxGames; games++)
        {
            for (var wins = 0; wins <= games; wins++)
            {
                for (var current = 0; current <= games; current++)
                {
                    for (var best = 0; best <= games; best++)
                    {
                        var stats = new GameStats(games, wins, current, best, [wins, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
                        if (stats.IsConsistent() != reachable.Contains((games, wins, current, best)))
                        {
                            mismatches.Add($"played {games}, won {wins}, current {current}, best {best}");
                        }
                    }
                }
            }
        }

        mismatches.Should().BeEmpty();
    }
}
