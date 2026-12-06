using System;
using System.Collections.Generic;
using System.Linq;

namespace Mastermind.Core;

/// <summary>One played row of a <see cref="Game"/>: the guess and how the code maker scored it.</summary>
/// <param name="Attempt">One-based number of the guess within its game.</param>
/// <param name="Guess">The code pegs the code breaker played.</param>
/// <param name="Response">The key pegs the guess earned.</param>
public sealed record GuessRecord(int Attempt, IReadOnlyList<CodePeg> Guess, Response Response)
{
    /// <summary>
    /// Compares two records by value: the same attempt, the same response, and the same pegs in
    /// the same order, whichever list holds them.
    /// </summary>
    /// <param name="other">The record to compare with.</param>
    /// <returns><see langword="true"/> when the records match; otherwise <see langword="false"/>.</returns>
    public bool Equals(GuessRecord? other) =>
        other is not null
        && Attempt == other.Attempt
        && Response == other.Response
        && Guess.SequenceEqual(other.Guess);

    /// <summary>Hashes the attempt, the response and every peg of the guess.</summary>
    /// <returns>A hash code consistent with <see cref="Equals(GuessRecord)"/>.</returns>
    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(Attempt);
        hash.Add(Response);
        foreach (var peg in Guess)
        {
            hash.Add(peg);
        }

        return hash.ToHashCode();
    }
}
