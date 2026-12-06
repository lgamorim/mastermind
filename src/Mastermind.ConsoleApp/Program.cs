using System.Text;

using Mastermind.ConsoleApp;
using Mastermind.Core;

using Spectre.Console;

// The pegs and board are drawn with ● ○ and box-drawing characters, which a
// legacy Windows console code page would print as '?'. Set before
// AnsiConsole.Console is first touched, since Spectre reads the encoding then.
// Only for a console window, though: a program reading redirected output
// decodes it with its own code page, which would turn UTF-8 into mojibake, so
// redirected output keeps that encoding and the game falls back to ASCII when
// it has no dots.
if (!Console.IsOutputRedirected)
{
    Console.OutputEncoding = Encoding.UTF8;
}

var runner = new ConsoleAppRunner(
    new RandomSecretCodeGenerator(),
    Console.In,
    AnsiConsole.Console,
    Console.Error);

return runner.Run(args);
