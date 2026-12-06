using System;
using System.Collections.Generic;

namespace Mastermind.Core;

// CodePeg is an enum, so any int can be cast to one, and Enum.TryParse accepts numbers. Every
// code entering Core goes through this check, so an undefined value fails as an
// ArgumentException at the door instead of an IndexOutOfRangeException deep inside scoring.
internal static class CodeColors
{
    public static void ThrowIfUndefined(IReadOnlyList<CodePeg> code, string paramName)
    {
        foreach (var peg in code)
        {
            if (!Enum.IsDefined(peg))
                throw new ArgumentException($"{(int)peg} is not a code peg color.", paramName);
        }
    }
}
