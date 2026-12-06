using System.Globalization;

using Mastermind.Core;

using Spectre.Console;
using Spectre.Console.Rendering;

namespace Mastermind.ConsoleApp;

// Output goes through Spectre.Console, which decides whether color is
// possible (a redirected stream, NO_COLOR, or a console with no color support
// gets plain text), so the runner never touches the process-global
// Console colors itself. Spectre also reports whether the output's encoding
// has the dots and the board's lines.
public sealed class ConsoleAppRunner(
    ISecretCodeGenerator secretCodeGenerator,
    TextReader input,
    IAnsiConsole console,
    TextWriter error)
{
    public int Run(string[] args)
    {
        try
        {
            return RunGame(args);
        }
        catch (Exception exception)
        {
            error.WriteLine(exception.Message);
            return 1;
        }
    }

    private const string CodeBreakerWinsMessage = "[~] Code Breaker wins!";
    private const string CodeMakerWinsMessage = "[^] Code Maker wins!";
    private const string QuitMessage = "[~] Thanks for playing!";

    // Pads color names in the board so the pegs line up from row to row.
    private static readonly int LongestColorName = Enum.GetNames<CodePeg>().Max(name => name.Length);

    // Whether the output's encoding has the dots. Output redirected on a Windows
    // console set to a legacy code page does not, and gets ASCII stand-ins.
    private readonly bool _unicode = console.Profile.Capabilities.Unicode;

    private string BlackLegend => $"{ToSymbol(KeyPeg.Black)} = right color in the right position.";

    private string WhiteLegend => $"{ToSymbol(KeyPeg.White)} = right color in the wrong position.";

    private int _sessionBreakerWins;
    private int _sessionMakerWins;

    // Off by default so the classic game stays unaided; /coach switches it for the
    // rest of the session, across rounds.
    private bool _coachOn;

    private int RunGame(string[] args)
    {
        var flags = args.Select(arg => arg.ToUpperInvariant()).ToHashSet();
        var isDebug = flags.Contains("DEBUG");
        var isEvil = flags.Contains("EVIL");

        ShowBanner();
        ShowCodePegColors();
        ShowLegend();
        WriteLine();
        WriteLine($"[~] The Code Breaker plays by typing {BoardConfig.Standard.ShieldSize} colors separated by a blank space.");

        if (isEvil)
        {
            WriteLine();
            WriteLine("[!] Evil mode: the Code Maker won't commit to a code.");
            WriteLine("    It keeps every code that fits its answers and answers to keep as many as it can.");
            WriteLine("    To win, narrow it down to one code and guess that one.");
        }

        do
        {
            var outcome = RunSingleGame(isDebug, isEvil);

            // An abandoned round is neither a win nor a loss, and the player has
            // already said they are done (or input has ended) -- leave the tally
            // alone, show it one last time, and do not ask to play again.
            if (outcome is GameOutcome.Abandoned)
            {
                WriteLine();
                WriteLine($"[i] Final score - Code Breaker {_sessionBreakerWins} : {_sessionMakerWins} Code Maker.");
                WriteLine();
                WriteLineColored(QuitMessage, Color.Aqua);
                break;
            }

            if (outcome is GameOutcome.CodeBreakerWon)
            {
                _sessionBreakerWins++;
            }
            else
            {
                _sessionMakerWins++;
            }

            WriteLine();
            WriteLine($"[i] Score so far - Code Breaker {_sessionBreakerWins} : {_sessionMakerWins} Code Maker.");
        }
        while (PromptPlayAgain());

        return 0;
    }

    private bool PromptPlayAgain()
    {
        WriteLine();
        Write("[>] Play again? (y/n):\t");

        var line = input.ReadLine();
        if (line is null)
        {
            // Nothing echoed the end of input, so end the prompt's line here.
            WriteLine();
            return false;
        }

        var answer = line.Trim().ToLowerInvariant();
        return answer is "y" or "yes";
    }

    private GameOutcome RunSingleGame(bool isDebug, bool isEvil)
    {
        var game = isEvil ? new Game(new EvilCodeMaker()) : new Game(secretCodeGenerator);
        ShowCodeMakerPlayed(game.SecretCode, isDebug, isEvil);

        while (game.Status is GameStatus.InProgress)
        {
            RenderBoard(game.History);

            // No guess means /quit or the end of input; either way the player
            // has left the round, which is not a loss. The board is already on
            // screen, drawn just before the prompt.
            var codePlayed = PlayCodeBreaker(game.History);
            if (codePlayed is null)
            {
                RevealSecretCode(game.SecretCode, isEvil);
                return GameOutcome.Abandoned;
            }

            WriteLine("[~] The Code Breaker has played:");
            WritePegs(codePlayed);

            var response = game.Guess(codePlayed);

            WriteLine("[^] The Code Maker has responded:");
            WriteLine($"\t{KeyPegsText(response)}");

            if (_coachOn) ShowCoaching(game.History);
        }

        RenderBoard(game.History);

        if (game.Status is GameStatus.CodeBreakerWon)
        {
            WriteLine();
            WriteLineColored(CodeBreakerWinsMessage, Color.Lime);
            return GameOutcome.CodeBreakerWon;
        }

        RevealSecretCode(game.SecretCode, isEvil);
        WriteLine();
        WriteLineColored(CodeMakerWinsMessage, Color.Red);
        WriteLine("    Better luck next time!");
        return GameOutcome.CodeMakerWon;
    }

    // The evil code maker never had a secret, only a code that fits everything it answered.
    private void RevealSecretCode(IReadOnlyList<CodePeg> secretCode, bool isEvil)
    {
        WriteLine();
        WriteLine(isEvil ? "[i] The Code Maker settled on:" : "[i] The secret code was:");
        WritePegs(secretCode);
    }

    private void ShowBanner()
    {
        WriteLine("==============================");
        WriteLine("    Welcome to MASTERMIND!");
        WriteLine("==============================");
    }

    private void ShowLegend()
    {
        WriteLine();
        WriteLine("[i] Feedback legend:");
        WriteLine($"    {BlackLegend}");
        WriteLine($"    {WhiteLegend}");
    }

    private void ShowCodePegColors()
    {
        var codePegs = Enum.GetValues<CodePeg>();
        WriteLine($"[i] There are Code Pegs with {codePegs.Length} different colors:");
        foreach (var color in codePegs)
        {
            console.MarkupLine($"\t{PegMarkup(color)}");
        }
    }

    private static string[] GetCodePegColors()
    {
        return Enum.GetNames<CodePeg>();
    }

    // In evil mode there is no code to show, even in debug: the one that fits so far is just
    // the first of 1,296 candidates and changes with every answer.
    private void ShowCodeMakerPlayed(IReadOnlyList<CodePeg> secretCode, bool isDebug, bool isEvil)
    {
        if (isEvil)
        {
            WriteLine("[^] The Code Maker is keeping its options open.");
            return;
        }

        WriteLine("[^] The Code Maker has played.");

        if (isDebug)
        {
            WritePegs(secretCode);
        }
        else
        {
            WriteLine($"\t{string.Join(" ", Enumerable.Repeat("[X]", secretCode.Count))}");
        }
    }

    // The guess played, or null when the code breaker quit or input ended.
    private CodePeg[]? PlayCodeBreaker(IReadOnlyList<GuessRecord> history)
    {
        var play = history.Count + 1;

        while (true)
        {
            WriteLine();
            Write($"[>] Code Breaker play {play}/{BoardConfig.Standard.TotalRows}:\t");

            var line = input.ReadLine();
            if (line is null) return null;

            var trimmed = line.Trim();
            if (trimmed.StartsWith('/'))
            {
                if (TryRunCommand(trimmed, history, out var quit))
                {
                    if (quit) return null;
                    continue;
                }

                WriteLine($"[!] Unknown command '{trimmed}'. Type /help to see the available commands.");
                continue;
            }

            var colors = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (colors.Length != BoardConfig.Standard.ShieldSize)
            {
                WriteLine($"[!] The Code Breaker plays by typing {BoardConfig.Standard.ShieldSize} colors separated by a blank space.");
                WriteLine($"    You entered {colors.Length} color(s); {BoardConfig.Standard.ShieldSize} are required.");
                continue;
            }

            var codePlayed = new List<CodePeg>(colors.Length);
            var isValid = true;
            foreach (var color in colors)
            {
                if (!TryParseColor(color, out var peg))
                {
                    WriteLine($"[!] The color {color} played is not a valid Code Peg color.");
                    WriteLine($"    Valid colors: {string.Join(", ", GetCodePegColors())}.");
                    isValid = false;
                    break;
                }

                codePlayed.Add(peg);
            }

            if (isValid) return codePlayed.ToArray();
        }
    }

    // Color names only, in any case. Enum.TryParse would also take numbers ("7", "-1") and
    // comma-separated lists ("Green,White"), which name no single color.
    private static bool TryParseColor(string text, out CodePeg peg)
    {
        foreach (var color in Enum.GetValues<CodePeg>())
        {
            if (string.Equals(color.ToString(), text, StringComparison.OrdinalIgnoreCase))
            {
                peg = color;
                return true;
            }
        }

        peg = default;
        return false;
    }

    private bool TryRunCommand(string command, IReadOnlyList<GuessRecord> history, out bool quit)
    {
        quit = false;
        switch (command.ToLowerInvariant())
        {
            case "/quit":
            case "/exit":
            case "/q":
                quit = true;
                return true;
            case "/help":
                ShowHelp();
                return true;
            case "/history":
                ShowSessionHistory();
                return true;
            case "/coach":
                ToggleCoach(history);
                return true;
            default:
                return false;
        }
    }

    private void ShowHelp()
    {
        var shieldSize = BoardConfig.Standard.ShieldSize;
        var colors = GetCodePegColors();
        var example = string.Join(" ", Enumerable.Range(0, shieldSize).Select(hole => colors[hole % colors.Length]));
        WriteLine();
        WriteLine($"[?] Mastermind - break the secret code of {shieldSize} colors within {BoardConfig.Standard.TotalRows} attempts.");
        WriteLine($"    How to play: type {shieldSize} color names separated by spaces (for example: {example}).");
        WriteLine($"    {BlackLegend}");
        WriteLine($"    {WhiteLegend}");
        WriteLine($"    Valid colors: {string.Join(", ", colors)}.");
        WriteLine("    Commands: /help, /history, /coach, /quit.");
    }

    private void ShowSessionHistory()
    {
        WriteLine();
        WriteLine($"[i] Session history - Code Breaker wins: {_sessionBreakerWins}, Code Maker wins: {_sessionMakerWins}.");
    }

    private void ToggleCoach(IReadOnlyList<GuessRecord> history)
    {
        _coachOn = !_coachOn;
        WriteLine(_coachOn ? $"[c] Coach on. {CodesMessage(Coach.Review(history))}" : "[c] Coach off.");
    }

    private void ShowCoaching(IReadOnlyList<GuessRecord> history)
    {
        var notes = Coach.Review(history);
        WriteLine($"[c] {CodesMessage(notes)}");

        if (notes[^1].ContradictedAttempt is { } earlier)
        {
            WriteLine($"[c] That guess couldn't have been the code: it contradicts the feedback on guess {earlier}.");
        }
    }

    private static string CodesMessage(IReadOnlyList<CoachNote> notes) => notes.Count switch
    {
        0 => $"{Coach.TotalCodes.ToString("N0", CultureInfo.InvariantCulture)} codes are possible.",
        _ when notes[^1].CodesRemaining == 1 => "1 code still fits the feedback.",
        _ => $"{notes[^1].CodesRemaining.ToString("N0", CultureInfo.InvariantCulture)} codes still fit the feedback.",
    };

    private void RenderBoard(IReadOnlyList<GuessRecord> history)
    {
        if (history.Count == 0) return;

        // Simple's line has no ASCII form; Ascii draws the same table in - + |.
        var board = new Table()
            .Border(_unicode ? TableBorder.Simple : TableBorder.Ascii)
            .AddColumn(new TableColumn("#").RightAligned())
            .AddColumn("Guess")
            .AddColumn("Feedback");

        foreach (var (attempt, guess, response) in history)
        {
            board.AddRow(new Text(attempt.ToString()), PegsRow(guess, LongestColorName), new Text(KeyPegsText(response)));
        }

        WriteLine();
        WriteLine("[i] Board so far:");
        console.Write(board);
    }

    // Plain messages go through the console as text it does not wrap: Spectre's
    // own Text would hard-wrap them at the console width (80 columns when output
    // is redirected), inserting line breaks the game never wrote. Every line
    // break comes from the console, so the output never mixes line endings.
    private void Write(string text) => console.Write(new UnwrappedText(text));

    private void WriteLine(string text = "")
    {
        Write(text);
        console.WriteLine();
    }

    // Indented as far as a tab would take it.
    private void WritePegs(IEnumerable<CodePeg> pegs) =>
        console.Write(new Padder(PegsRow(pegs), new Padding(8, 0, 0, 0)) { Expand = false });

    private void WriteLineColored(string message, Color color) =>
        console.MarkupLine($"[{color.ToMarkup()}]{Markup.Escape(message)}[/]");

    // Pegs side by side, each one kept whole: where the line is too narrow for
    // all of them, whole pegs move to the next line, never a name without its dot.
    private IRenderable PegsRow(IEnumerable<CodePeg> pegs, int nameWidth = 0) =>
        new Columns(pegs.Select(color => new Markup(PegMarkup(color, nameWidth))))
            .Padding(0, 0, 2, 0)
            .Collapse();

    // A code peg as a colored dot followed by its name, so it still reads
    // without color (redirected output, NO_COLOR, color-blind players).
    private string PegMarkup(CodePeg color, int nameWidth = 0) =>
        $"[{ToSpectreColor(color).ToMarkup()}]{Dot}[/] {color.ToString().PadRight(nameWidth)}";

    // Key pegs need no color: filled and hollow dots tell them apart, and black
    // text would vanish on a dark terminal.
    private string KeyPegsText(Response response)
    {
        var pegs = Enumerable.Repeat(ToSymbol(KeyPeg.Black), response.BlackKeyPegs)
            .Concat(Enumerable.Repeat(ToSymbol(KeyPeg.White), response.WhiteKeyPegs))
            .ToList();
        return pegs.Count == 0 ? "none" : string.Join(" ", pegs);
    }

    // Explicit peg maps. These switch expressions have no discard arm, so adding
    // a CodePeg/KeyPeg member without a mapping fails the build (CS8509)
    // instead of throwing at runtime.
    private static Color ToSpectreColor(CodePeg color) => color switch
    {
        CodePeg.Red => Color.Red,
        CodePeg.Blue => Color.Blue,
        CodePeg.Yellow => Color.Yellow,
        // Lime is bright green, like the bright red, blue and yellow beside it.
        CodePeg.Green => Color.Lime,
        // A fixed light grey rather than white: ANSI white follows the theme,
        // and a light theme draws it all but invisible on its own background.
        CodePeg.White => Color.Grey74,
        // Grey rather than black, which would be invisible on a dark terminal.
        CodePeg.Black => Color.Grey,
    };

    // A code peg's dot, filled like the key peg for the right color in the right position.
    private string Dot => _unicode ? "●" : "*";

    private string ToSymbol(KeyPeg keyPeg) => keyPeg switch
    {
        KeyPeg.Black => Dot,
        KeyPeg.White => _unicode ? "○" : "o",
    };

    // How a round ended. Abandoned is deliberately distinct from CodeMakerWon:
    // quitting must not be scored as a loss.
    private enum GameOutcome
    {
        CodeBreakerWon,
        CodeMakerWon,
        Abandoned
    }

    // One line's worth of text, written as it is: a single segment the console
    // passes through without measuring it against its width.
    private sealed class UnwrappedText(string text) : IRenderable
    {
        public Measurement Measure(RenderOptions options, int maxWidth) => new(text.Length, text.Length);

        public IEnumerable<Segment> Render(RenderOptions options, int maxWidth) => [new Segment(text)];
    }
}
