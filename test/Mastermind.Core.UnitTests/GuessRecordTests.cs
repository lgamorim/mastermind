using FluentAssertions;
using Xunit;
using static Mastermind.Core.CodePeg;

namespace Mastermind.Core.UnitTests;

public class GuessRecordTests
{
    [Fact]
    public void Should_BeEqual_When_TwoRecordsHoldTheSameGuessInDifferentLists()
    {
        var first = new GuessRecord(1, new[] { Red, Blue, Yellow, Green }, new Response(1, 2));
        var second = new GuessRecord(1, new[] { Red, Blue, Yellow, Green }, new Response(1, 2));

        first.Should().Be(second);
        first.GetHashCode().Should().Be(second.GetHashCode());
    }

    [Fact]
    public void Should_NotBeEqual_When_TheGuessesDiffer()
    {
        var first = new GuessRecord(1, new[] { Red, Blue, Yellow, Green }, new Response(1, 2));
        var second = new GuessRecord(1, new[] { Red, Blue, Green, Yellow }, new Response(1, 2));

        first.Should().NotBe(second);
    }

    [Fact]
    public void Should_NotBeEqual_When_TheAttemptOrResponseDiffers()
    {
        var record = new GuessRecord(1, new[] { Red, Blue, Yellow, Green }, new Response(1, 2));

        record.Should().NotBe(record with { Attempt = 2 });
        record.Should().NotBe(record with { Response = new Response(2, 1) });
    }
}
