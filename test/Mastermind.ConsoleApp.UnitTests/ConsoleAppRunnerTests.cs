using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using FluentAssertions;
using Mastermind.Core;
using NSubstitute;
using Spectre.Console;
using Xunit;

namespace Mastermind.ConsoleApp.UnitTests;

public class ConsoleAppRunnerTests
{
    private static readonly CodePeg[] SecretCode = [CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green];

    [Fact]
    public void Should_ShowAvailableCodePegColors_When_GameStarts()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[i] There are Code Pegs with 6 different colors:");
    }

    [Fact]
    public void Should_RequestSecretFromGenerator_When_GameStarts()
    {
        var secretCodeGenerator = CreateSecretCodeGenerator(SecretCode);
        var runner = new ConsoleAppRunner(secretCodeGenerator, new StringReader(string.Empty), CreateConsole(new StringWriter()), new StringWriter());

        runner.Run([]);

        secretCodeGenerator.Received(1).Generate(4);
    }

    [Fact]
    public void Should_HideSecretCode_When_DebugArgumentIsNotProvided()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[X] [X] [X] [X]");
    }

    [Fact]
    public void Should_RevealSecretCode_When_DebugArgumentIsProvided()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run(["DEBUG"]);

        CollapseSpaces(LineAfter(output.ToString(), "[^] The Code Maker has played.")).Should().Be("● Red ● Blue ● Yellow ● Green");
        output.ToString().Should().NotContain("[X] [X] [X] [X]");
    }

    [Fact]
    public void Should_DeclareCodeBreakerWins_When_GuessMatchesSecretCode()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "Red Blue Yellow Green", output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_DeclareCodeMakerWins_When_GuessesAreExhausted()
    {
        var wrongGuesses = string.Join(Environment.NewLine, Enumerable.Repeat("Red Red Red Red", 10));
        var output = new StringWriter();
        var runner = CreateRunner(input: wrongGuesses, output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("[i] The secret code was:");
        output.ToString().Should().Contain("[^] Code Maker wins!");
    }

    [Fact]
    public void Should_PromptAgain_When_GuessHasWrongNumberOfColors()
    {
        var input = string.Join(Environment.NewLine, "Red Blue", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[!] The Code Breaker plays by typing 4 colors separated by a blank space.");
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_AcceptGuess_When_ColorsAreCaseInsensitive()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "red blue YELLOW green", output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_PromptAgain_When_GuessHasInvalidColor()
    {
        var input = string.Join(Environment.NewLine, "Red Blue Yellow Purple", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[!] The color Purple played is not a valid Code Peg color.");
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    // Enum.TryParse reads numbers and comma-separated names as enum values, defined or not;
    // only color names may be played.
    [Theory]
    [InlineData("7")]
    [InlineData("-1")]
    [InlineData("1")]
    [InlineData("Green,White")]
    [InlineData("red,BLUE")]
    public void Should_PromptAgain_When_AColorIsANumberOrAList(string color)
    {
        var input = string.Join(Environment.NewLine, $"Red Blue Yellow {color}", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain($"[!] The color {color} played is not a valid Code Peg color.");
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_ReprintGuessHistoryBoard_When_PlayingFurtherGuesses()
    {
        var input = string.Join(Environment.NewLine, "Red Red Red Red", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        // Collapse runs of spaces/tabs so the assertion is independent of the
        // board's column padding (the play echo uses single spaces).
        var text = Regex.Replace(output.ToString(), "[ \t]+", " ");
        text.Should().Contain("# Guess Feedback");
        // The first guess row is echoed once when played, then reprinted on the
        // history board for every subsequent render -> it must appear more than once.
        CountOccurrences(text, "● Red ● Red ● Red ● Red").Should().BeGreaterThan(1);
    }

    [Fact]
    public void Should_AcceptGuess_When_InputHasExtraWhitespace()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "  Red   Blue  Yellow Green ", output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_EndGame_When_QuitCommandIsEntered()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "/quit", output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("Thanks for playing");
    }

    [Fact]
    public void Should_NotScoreTheAbandonedRound_When_QuitCommandIsEntered()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "/quit", output: output);

        runner.Run([]);

        // Quitting is not a loss: the Code Maker must not be credited with a win.
        output.ToString().Should().NotContain("[^] Code Maker wins!");
        output.ToString().Should().NotContain("Better luck next time");
    }

    [Fact]
    public void Should_NotPromptToPlayAgain_When_QuitCommandIsEntered()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "/quit", output: output);

        runner.Run([]);

        output.ToString().Should().NotContain("Play again?");
    }

    [Fact]
    public void Should_KeepTheSessionScore_When_QuitCommandEndsALaterRound()
    {
        var input = string.Join(Environment.NewLine,
            "Red Blue Yellow Green", // win round 1
            "y",                     // play again
            "/history",              // tally before quitting
            "/quit");                // abandon round 2
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        // The abandoned round leaves the 1:0 tally from round 1 untouched.
        output.ToString().Should().Contain("Code Breaker wins: 1");
        output.ToString().Should().Contain("Code Maker wins: 0");
    }

    [Fact]
    public void Should_ShowTheFinalScore_When_QuitCommandEndsALaterRound()
    {
        var input = string.Join(Environment.NewLine,
            "Red Blue Yellow Green", // win round 1
            "y",                     // play again
            "/quit");                // abandon round 2
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[i] Final score - Code Breaker 1 : 0 Code Maker.");
    }

    [Fact]
    public void Should_DrawTheBoardOnce_When_QuitCommandFollowsAGuess()
    {
        var input = string.Join(Environment.NewLine, "Red Red Red Red", "/quit");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        CountOccurrences(output.ToString(), "[i] Board so far:").Should().Be(1);
    }

    [Fact]
    public void Should_RevealSecretCode_When_QuitCommandIsEntered()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "/quit", output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[i] The secret code was:");
    }

    [Fact]
    public void Should_RejectBareQuit_When_NotPrefixedWithSlash()
    {
        var input = string.Join(Environment.NewLine, "quit", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        // A bare "quit" is a single token -> treated as a wrong-count guess, not a command.
        output.ToString().Should().Contain("[!] The Code Breaker plays by typing 4 colors separated by a blank space.");
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_ShowHelpWithoutConsumingAttempt_When_HelpCommandIsEntered()
    {
        var input = string.Join(Environment.NewLine, "/help", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("How to play");
        output.ToString().Should().Contain("[~] Code Breaker wins!");
    }

    [Fact]
    public void Should_PlayAnotherRound_When_PlayerChoosesToPlayAgain()
    {
        var input = string.Join(Environment.NewLine,
            "Red Blue Yellow Green", // win round 1
            "y",                     // play again
            "Red Blue Yellow Green", // win round 2
            "n");                    // stop
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        CountOccurrences(output.ToString(), "[~] Code Breaker wins!").Should().Be(2);
    }

    [Fact]
    public void Should_ReportSessionScore_When_HistoryCommandIsEntered()
    {
        var input = string.Join(Environment.NewLine,
            "Red Blue Yellow Green", // win round 1
            "y",                     // play again
            "/history",              // ask for the session tally mid-round
            "Red Blue Yellow Green", // win round 2
            "n");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("Code Breaker wins: 1");
        output.ToString().Should().Contain("Code Maker wins: 0");
    }

    [Fact]
    public void Should_ReportZeroSessionScore_When_HistoryCommandIsEnteredBeforeAnyGameFinishes()
    {
        var input = string.Join(Environment.NewLine, "/history", "Red Blue Yellow Green", "n");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("Code Breaker wins: 0");
        output.ToString().Should().Contain("Code Maker wins: 0");
    }

    [Fact]
    public void Should_ShowBannerAndLegend_When_GameStarts()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run([]);

        var text = output.ToString();
        text.Should().Contain("MASTERMIND");
        text.Should().Contain("right color in the right position");
    }

    [Fact]
    public void Should_EncourageRetry_When_CodeMakerWins()
    {
        var wrongGuesses = string.Join(Environment.NewLine, Enumerable.Repeat("Red Red Red Red", 10));
        var output = new StringWriter();
        var runner = CreateRunner(input: wrongGuesses, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("Better luck next time");
    }

    [Fact]
    public void Should_EndTheSessionWithoutALoss_When_InputEndsAtAGuessPrompt()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "Red Red Red Red", output: output);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(0);
        output.ToString().Should().Contain("[i] The secret code was:");
        output.ToString().Should().NotContain("Code Maker wins!");
        output.ToString().Should().NotContain("Better luck next time");
        output.ToString().Should().NotContain("Play again?");
    }

    [Fact]
    public void Should_ShowTheFinalScore_When_InputEndsAtAGuessPrompt()
    {
        var input = string.Join(Environment.NewLine,
            "Red Blue Yellow Green", // win round 1
            "y");                    // play again, then input ends
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[i] Final score - Code Breaker 1 : 0 Code Maker.");
    }

    [Fact]
    public void Should_EndTheLastLine_When_InputEndsAtThePlayAgainPrompt()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "Red Blue Yellow Green", output: output);

        runner.Run([]);

        output.ToString().Should().EndWith(Environment.NewLine);
    }

    [Fact]
    public void Should_EndEveryLineTheSameWay_When_AGameIsPlayed()
    {
        var input = string.Join(Environment.NewLine, "/help", "Red Red Red Red", "Red Blue Yellow Green", "n");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Replace(Environment.NewLine, string.Empty).Should().NotContainAny("\r", "\n");
    }

    [Fact]
    public void Should_WriteEverythingThroughTheConsole_When_TheConsoleIsRecorded()
    {
        var input = string.Join(Environment.NewLine, "/help", "Red Blue Yellow Green", "n");
        var recorder = CreateConsole(new StringWriter()).CreateRecorder();
        var runner = new ConsoleAppRunner(CreateSecretCodeGenerator(SecretCode), new StringReader(input), recorder, new StringWriter());

        runner.Run([]);

        var recording = recorder.ExportText();
        recording.Should().Contain("Welcome to MASTERMIND!");
        recording.Should().Contain("How to play");
        recording.Should().Contain("Play again?");
    }

    [Fact]
    public void Should_RevealTheOriginalSecret_When_TheGeneratorReusesItsArray()
    {
        var generated = new[] { CodePeg.Red, CodePeg.Blue, CodePeg.Yellow, CodePeg.Green };
        var output = new StringWriter();
        // The reader mutates the generator's buffer before handing over /quit,
        // standing in for any host whose generator reuses its array while a
        // round is underway: the reveal must print the code the round started
        // with, not whatever the shared buffer holds by then.
        var input = new MutatingReader(new StringReader("/quit"), () => generated[0] = CodePeg.Black);
        var runner = new ConsoleAppRunner(CreateSecretCodeGenerator(generated), input, CreateConsole(output), new StringWriter());

        runner.Run([]);

        CollapseSpaces(output.ToString()).Should().Contain("● Red ● Blue ● Yellow ● Green");
    }

    [Fact]
    public void Should_WriteErrorAndReturnOne_When_SecretCodeGeneratorThrows()
    {
        var secretCodeGenerator = Substitute.For<ISecretCodeGenerator>();
        secretCodeGenerator.Generate(Arg.Any<int>()).Returns(_ => throw new InvalidOperationException("Generator failed"));

        var error = new StringWriter();
        var runner = new ConsoleAppRunner(secretCodeGenerator, new StringReader(string.Empty), CreateConsole(new StringWriter()), error);

        var exitCode = runner.Run([]);

        exitCode.Should().Be(1);
        error.ToString().Trim().Should().Be("Generator failed");
    }

    [Fact]
    public void Should_ListEachCodePegAsADotAndName_When_GameStarts()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run([]);

        var text = CollapseSpaces(output.ToString());
        foreach (var color in Enum.GetNames<CodePeg>())
        {
            text.Should().Contain($"● {color}");
        }
    }

    [Fact]
    public void Should_ExplainTheFeedbackDots_When_GameStarts()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("● = right color in the right position.");
        output.ToString().Should().Contain("○ = right color in the wrong position.");
    }

    [Fact]
    public void Should_ShowFilledThenHollowDots_When_AGuessIsScored()
    {
        // Secret is Red Blue Yellow Green: Red Red Blue Blue has Red in place once
        // and Blue out of place once.
        var input = string.Join(Environment.NewLine, "Red Red Blue Blue", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        LineAfter(output.ToString(), "[^] The Code Maker has responded:").Should().Be("● ○");
    }

    [Fact]
    public void Should_SayNone_When_AGuessEarnsNoKeyPegs()
    {
        var input = string.Join(Environment.NewLine, "White White White White", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        LineAfter(output.ToString(), "[^] The Code Maker has responded:").Should().Be("none");
    }

    [Fact]
    public void Should_ColorThePegs_When_TheConsoleSupportsColor()
    {
        var output = new StringWriter();
        var runner = new ConsoleAppRunner(
            CreateSecretCodeGenerator(SecretCode),
            new StringReader("Red Blue Yellow Green"),
            CreateConsole(output, color: true),
            new StringWriter());

        runner.Run([]);

        output.ToString().Should().Contain("\u001b[");
    }

    [Fact]
    public void Should_NotDrawTheWhitePegInATerminalWhite_When_TheConsoleSupportsColor()
    {
        // ANSI colors 7 and 15 follow the terminal's theme, and a light theme
        // draws them close to its own background.
        var output = new StringWriter();
        var runner = new ConsoleAppRunner(
            CreateSecretCodeGenerator(SecretCode),
            new StringReader("White White White White"),
            CreateConsole(output, color: true),
            new StringWriter());

        runner.Run([]);

        output.ToString().Should().NotContainAny("\u001b[38;5;7m", "\u001b[38;5;15m");
    }

    [Fact]
    public void Should_DrawGreenInBrightGreen_When_TheConsoleSupportsColor()
    {
        var output = new StringWriter();
        var runner = new ConsoleAppRunner(
            CreateSecretCodeGenerator(SecretCode),
            new StringReader("Red Blue Yellow Green"),
            CreateConsole(output, color: true),
            new StringWriter());

        runner.Run([]);

        output.ToString().Should().Contain("\u001b[38;5;10m");
        output.ToString().Should().NotContain("\u001b[38;5;2m");
    }

    [Fact]
    public void Should_KeepEachPegWhole_When_TheConsoleIsNarrow()
    {
        var input = string.Join(Environment.NewLine, "Yellow Yellow Yellow Yellow", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = new ConsoleAppRunner(
            CreateSecretCodeGenerator(SecretCode),
            new StringReader(input),
            CreateConsole(output, width: 30),
            new StringWriter());

        runner.Run([]);

        // A line that starts with a color name lost its dot to the line above.
        var startsWithAColor = new Regex($@"^\s*({string.Join("|", Enum.GetNames<CodePeg>())})\b");
        output.ToString().Split('\n').Should().NotContain(line => startsWithAColor.IsMatch(line));
    }

    [Fact]
    public void Should_WriteOnlyAscii_When_TheOutputCannotEncodeUnicode()
    {
        // Secret is Red Blue Yellow Green: Red Red Blue Blue scores one filled and one hollow dot.
        var input = string.Join(Environment.NewLine, "/help", "Red Red Blue Blue", "Red Blue Yellow Green");
        var output = new AsciiStringWriter();
        var runner = new ConsoleAppRunner(CreateSecretCodeGenerator(SecretCode), new StringReader(input), CreateConsole(output), new StringWriter());

        runner.Run([]);

        output.ToString().Should().MatchRegex(@"^[\x00-\x7F]*$");
        output.ToString().Should().Contain("* = right color in the right position.");
        output.ToString().Should().Contain("o = right color in the wrong position.");
        LineAfter(output.ToString(), "[^] The Code Maker has responded:").Should().Be("* o");
    }

    [Fact]
    public void Should_WritePlainText_When_TheConsoleHasNoColor()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "Red Blue Yellow Green", output: output);

        runner.Run([]);

        output.ToString().Should().NotContain("\u001b");
    }

    [Fact]
    public void Should_KeepEachMessageOnOneLine_When_ItIsWiderThanTheConsole()
    {
        // The help's "How to play" line is longer than the 80 columns a
        // redirected run gets; it must come out exactly as written, not
        // hard-wrapped with an inserted line break.
        var input = string.Join(Environment.NewLine, "/help", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain(
            "    How to play: type 4 color names separated by spaces (for example: Red Blue Yellow Green)." + Environment.NewLine);
    }

    [Fact]
    public void Should_NotCoach_When_TheCoachIsOff()
    {
        var input = string.Join(Environment.NewLine, "Red Red Red Red", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().NotContain("[c]");
    }

    [Fact]
    public void Should_SayHowManyCodesArePossible_When_TheCoachIsTurnedOnBeforeAGuess()
    {
        var input = string.Join(Environment.NewLine, "/coach", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[c] Coach on. 1,296 codes are possible.");
    }

    [Fact]
    public void Should_SayHowManyCodesStillFit_When_ACoachedGuessIsScored()
    {
        // Secret is Red Blue Yellow Green: four Reds score one black, which leaves the codes
        // with exactly one Red (4 places for it, 5 colors for each other hole).
        var input = string.Join(Environment.NewLine, "/coach", "Red Red Red Red", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[c] 500 codes still fit the feedback.");
        output.ToString().Should().Contain("[c] 1 code still fits the feedback.");
    }

    [Fact]
    public void Should_WarnAboutTheContradiction_When_ACoachedGuessCouldNotHaveBeenTheCode()
    {
        var input = string.Join(Environment.NewLine, "/coach", "Red Red Red Red", "Blue Blue Blue Blue", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[c] That guess couldn't have been the code: it contradicts the feedback on guess 1.");
        CountOccurrences(output.ToString(), "couldn't have been the code").Should().Be(1);
    }

    [Fact]
    public void Should_StopCoaching_When_TheCoachIsTurnedOffAgain()
    {
        var input = string.Join(Environment.NewLine, "/coach", "/coach", "Red Red Red Red", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[c] Coach off.");
        output.ToString().Should().NotContain("codes still fit");
    }

    [Fact]
    public void Should_KeepCoaching_When_ANewRoundStarts()
    {
        var input = string.Join(Environment.NewLine, "/coach", "Red Blue Yellow Green", "y", "Red Red Red Red", "Red Blue Yellow Green", "n");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("[c] 500 codes still fit the feedback.");
    }

    [Fact]
    public void Should_NotUseAnAttempt_When_TheCoachCommandIsEntered()
    {
        var input = string.Join(Environment.NewLine, "/coach", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        CountOccurrences(output.ToString(), "Code Breaker play 1/10").Should().Be(2);
        output.ToString().Should().NotContain("Code Breaker play 2/10");
    }

    [Fact]
    public void Should_ListTheCoachCommand_When_HelpIsShown()
    {
        var input = string.Join(Environment.NewLine, "/help", "Red Blue Yellow Green");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run([]);

        output.ToString().Should().Contain("Commands: /help, /history, /coach, /quit.");
    }

    [Fact]
    public void Should_ExplainEvilMode_When_TheEvilArgumentIsGiven()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: string.Empty, output: output);

        runner.Run(["EVIL"]);

        output.ToString().Should().Contain("[!] Evil mode: the Code Maker won't commit to a code.");
    }

    [Fact]
    public void Should_NeverAskForASecret_When_EvilModeIsOn()
    {
        var secretCodeGenerator = CreateSecretCodeGenerator(SecretCode);
        var runner = new ConsoleAppRunner(secretCodeGenerator, new StringReader("/quit"), CreateConsole(new StringWriter()), new StringWriter());

        runner.Run(["evil"]);

        secretCodeGenerator.DidNotReceiveWithAnyArgs().Generate(default);
    }

    [Fact]
    public void Should_AnswerAsTheEvilCodeMaker_When_EvilModeIsOn()
    {
        // Against the fixed secret Red Blue Yellow Green this guess would score one black and one
        // white; the evil code maker answers "nothing right", which keeps 256 codes alive.
        var input = string.Join(Environment.NewLine, "Red Red Blue Blue", "/quit");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run(["EVIL"]);

        LineAfter(output.ToString(), "[^] The Code Maker has responded:").Should().Be("none");
    }

    [Fact]
    public void Should_RevealTheCodeItSettledOn_When_AnEvilRoundIsQuit()
    {
        var input = string.Join(Environment.NewLine, "Red Red Blue Blue", "/quit");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run(["EVIL"]);

        CollapseSpaces(LineAfter(output.ToString(), "[i] The Code Maker settled on:")).Should().Be("● Yellow ● Yellow ● Yellow ● Yellow");
        output.ToString().Should().NotContain("The secret code was");
    }

    [Fact]
    public void Should_KeepTheCodeHidden_When_EvilModeRunsWithDebug()
    {
        var output = new StringWriter();
        var runner = CreateRunner(input: "/quit", output: output);

        runner.Run(["DEBUG", "EVIL"]);

        LineAfter(output.ToString(), "[^] The Code Maker is keeping its options open.").Should().StartWith("[>]");
    }

    [Fact]
    public void Should_LetTheCodeBreakerWin_When_TheFieldIsNarrowedToOneCodeAndGuessed()
    {
        // Always guessing the first code that still fits beats the evil code maker in 8.
        var input = string.Join(Environment.NewLine,
            "Red Red Red Red", "Blue Blue Blue Blue", "Yellow Yellow Yellow Yellow", "Yellow Green Green Green",
            "White Yellow White White", "White Black Yellow Black", "White Black Black Yellow", "Black Black Yellow White");
        var output = new StringWriter();
        var runner = CreateRunner(input: input, output: output);

        runner.Run(["EVIL"]);

        output.ToString().Should().Contain("[~] Code Breaker wins!");
        output.ToString().Should().Contain("Code Breaker play 8/10");
        output.ToString().Should().NotContain("Code Breaker play 9/10");
    }

    private static ConsoleAppRunner CreateRunner(string input, TextWriter output)
    {
        return new ConsoleAppRunner(
            CreateSecretCodeGenerator(SecretCode),
            new StringReader(input),
            CreateConsole(output),
            new StringWriter());
    }

    // A console writing to the given writer: plain text by default, as when
    // output is redirected, or ANSI-colored. Its width is set here, 80 columns
    // unless a test says otherwise, because Spectre would otherwise read it
    // from the terminal running the tests.
    private static IAnsiConsole CreateConsole(TextWriter writer, bool color = false, int width = 80)
    {
        var console = AnsiConsole.Create(new AnsiConsoleSettings
        {
            Ansi = color ? AnsiSupport.Yes : AnsiSupport.No,
            ColorSystem = color ? ColorSystemSupport.TrueColor : ColorSystemSupport.NoColors,
            Interactive = InteractionSupport.No,
            Out = new AnsiConsoleOutput(writer),
        });
        console.Profile.Width = width;
        return console;
    }

    // Collapses runs of spaces and tabs so assertions do not depend on padding.
    private static string CollapseSpaces(string text) =>
        Regex.Replace(text, "[ \t]+", " ");

    // The trimmed text of the first non-blank line after the first line containing marker.
    private static string LineAfter(string text, string marker)
    {
        var lines = text.Split('\n').Select(line => line.Trim()).ToList();
        var markerIndex = lines.FindIndex(line => line.Contains(marker, StringComparison.Ordinal));
        markerIndex.Should().BeGreaterThanOrEqualTo(0, $"the output should have a line containing \"{marker}\"");
        return lines.Skip(markerIndex + 1).First(line => line.Length > 0);
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
    }

    private static ISecretCodeGenerator CreateSecretCodeGenerator(CodePeg[] secretCode)
    {
        var secretCodeGenerator = Substitute.For<ISecretCodeGenerator>();
        secretCodeGenerator.Generate(Arg.Any<int>()).Returns(secretCode);

        return secretCodeGenerator;
    }

    // A writer whose encoding has no characters beyond ASCII, as when output is
    // redirected on a Windows console set to a legacy code page.
    private sealed class AsciiStringWriter : StringWriter
    {
        public override Encoding Encoding => Encoding.ASCII;
    }

    private sealed class MutatingReader(TextReader inner, Action onReadLine) : TextReader
    {
        public override string? ReadLine()
        {
            onReadLine();
            return inner.ReadLine();
        }
    }
}
