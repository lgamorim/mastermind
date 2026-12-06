using Mastermind.Core;

namespace Mastermind.WebApp.Components;

// A guess and its feedback in words, for screen readers, which can't see the pegs. Black
// key pegs are called by the word the theme gives them, since Electronic draws them red.
public static class GuessReport
{
    public static string Colors(IReadOnlyList<CodePeg> code) => string.Join(", ", code);

    public static string KeyPegs(Response response, string blackWord) =>
        (response.BlackKeyPegs, response.WhiteKeyPegs) switch
        {
            (0, 0) => "No key pegs",
            (var black, 0) => Count(black, blackWord),
            (0, var white) => Count(white, "white"),
            var (black, white) => $"{Count(black, blackWord)} and {Count(white, "white")}",
        };

    public static string Describe(IReadOnlyList<CodePeg> guess, Response response, string blackWord) =>
        $"{Colors(guess)}. {KeyPegs(response, blackWord)}.";

    private static string Count(int pegs, string color) => $"{pegs} {color} key peg{(pegs == 1 ? "" : "s")}";
}
