using Mastermind.Core;

namespace Mastermind.WebApp.Components;

// The letter a peg carries so its color can be told without seeing it, which
// High contrast prints on every peg: the color's initial, and K for black, as
// printers write it, since B is blue's.
public static class PegLetter
{
    public static string For(CodePeg peg) => peg switch
    {
        CodePeg.Red => "R",
        CodePeg.Blue => "B",
        CodePeg.Yellow => "Y",
        CodePeg.Green => "G",
        CodePeg.White => "W",
        CodePeg.Black => "K",
        _ => throw new ArgumentOutOfRangeException(nameof(peg), peg, null),
    };
}
