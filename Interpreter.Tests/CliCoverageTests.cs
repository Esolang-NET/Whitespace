namespace Esolang.Whitespace.Interpreter.Tests;

/// <summary>
/// CLI surface coverage: alphabets, the bounded root form, the step
/// subcommand (text and JSON), convert, console execution, and
/// cancellation. Every test drives the real command line through
/// <see cref="Program.RunAsync(string[], TextReader, TextWriter, CancellationToken)"/>.
/// </summary>
public sealed class CliCoverageTests
{
    [Test]
    [NotInParallel]
    public async Task Alphabets_RawSymbolsStlCaseAndWhitespace()
    {
        var raw = await Ws.RunCliAsync(
            ["--syntax", "raw", "--source", Ws.ToRaw(Ws.PrintA)]);
        await Assert.That(raw.ExitCode).IsEqualTo(0);
        await Assert.That(raw.Output).IsEqualTo("A");

        var symbols = await Ws.RunCliAsync(
            ["--syntax", "symbols", "--source", Ws.ToSymbols(Ws.PrintA)]);
        await Assert.That(symbols.ExitCode).IsEqualTo(0);
        await Assert.That(symbols.Output).IsEqualTo("A");

        // Syntax names are trimmed and case-insensitive.
        var stl = await Ws.RunCliAsync(
            ["--syntax", " StL ", "--source", Ws.PrintA]);
        await Assert.That(stl.ExitCode).IsEqualTo(0);
        await Assert.That(stl.Output).IsEqualTo("A");

        // Alphabet options are recursive: they may follow the subcommand.
        var step = await Ws.RunCliJsonAsync(
            ["step", "--source", Ws.PrintA, "--syntax", "stl",
             "--steps", "3", "--json"]);
        await Assert.That(step.ExitCode).IsEqualTo(0);
        await Assert.That(step.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");
    }

    [Test]
    [NotInParallel]
    public async Task AlphabetErrors_ConsoleForm()
    {
        // --syntax combined with a custom alphabet.
        var both = await Ws.RunCliAsync(
        [
            "--syntax", "stl", "--alphabet-space", "a",
            "--alphabet-tab", "b", "--alphabet-linefeed", "c",
            "--source", Ws.PrintA,
        ]);
        await Assert.That(both.ExitCode).IsEqualTo(1);
        await Assert.That(both.Error).Contains("cannot be specified together");

        // Only one or two of the three custom tokens.
        var one = await Ws.RunCliAsync(
            ["--alphabet-space", "a", "--source", Ws.PrintA]);
        await Assert.That(one.ExitCode).IsEqualTo(1);
        await Assert.That(one.Error).Contains("must be specified together");

        var two = await Ws.RunCliAsync(
        [
            "--alphabet-space", "a", "--alphabet-linefeed", "c",
            "--source", Ws.PrintA,
        ]);
        await Assert.That(two.ExitCode).IsEqualTo(1);
        await Assert.That(two.Error).Contains("must be specified together");

        // Duplicate and empty custom tokens are rejected by validation.
        var duplicate = await Ws.RunCliAsync(
        [
            "--alphabet-space", "a", "--alphabet-tab", "a",
            "--alphabet-linefeed", "c", "--source", Ws.PrintA,
        ]);
        await Assert.That(duplicate.ExitCode).IsEqualTo(1);
        await Assert.That(duplicate.Error).Contains("Invalid custom alphabet");

        var empty = await Ws.RunCliAsync(
        [
            "--alphabet-space", "", "--alphabet-tab", "b",
            "--alphabet-linefeed", "c", "--source", Ws.PrintA,
        ]);
        await Assert.That(empty.ExitCode).IsEqualTo(1);
        await Assert.That(empty.Error).Contains("Invalid custom alphabet");
    }

    [Test]
    [NotInParallel]
    public async Task RootBounded_ValidationErrors()
    {
        var path = Ws.TempFile(Ws.ToRaw(Ws.PrintA));
        try
        {
            // path and --source together (bounded form via --json).
            var both = await Ws.RunCliJsonAsync(
                [path, "--syntax", "stl", "--source", Ws.PrintA, "--json"]);
            await Assert.That(both.ExitCode).IsEqualTo(1);
            await Assert.That(both.Root.GetProperty("status").GetString())
                .IsEqualTo("invalid_request");
            await Assert.That(both.Root.GetProperty("error").GetString())
                .Contains("cannot be specified together");
        }
        finally
        {
            File.Delete(path);
        }

        // No path, source, or state at all.
        var neither = await Ws.RunCliJsonAsync(["--json"]);
        await Assert.That(neither.ExitCode).IsEqualTo(1);
        await Assert.That(neither.Root.GetProperty("error").GetString())
            .Contains("Specify either path, --source, or --state");

        // Non-positive bounds, one at a time.
        string[][] bounds =
        [
            ["--max-steps", "0"],
            ["--timeout-ms", "0"],
            ["--max-output-bytes", "-1"],
        ];
        foreach (var bound in bounds)
        {
            var result = await Ws.RunCliJsonAsync(
                ["--syntax", "stl", "--source", Ws.PrintA, "--json", .. bound]);
            await Assert.That(result.ExitCode).IsEqualTo(1);
            await Assert.That(result.Root.GetProperty("status").GetString())
                .IsEqualTo("invalid_request");
            await Assert.That(result.Root.GetProperty("error").GetString())
                .Contains("must be positive");
        }

        // Alphabet errors surface as invalid_request in the bounded form.
        var alphabet = await Ws.RunCliJsonAsync(
            ["--syntax", "bogus", "--source", Ws.PrintA, "--json"]);
        await Assert.That(alphabet.ExitCode).IsEqualTo(1);
        await Assert.That(alphabet.Root.GetProperty("status").GetString())
            .IsEqualTo("invalid_request");
    }

    [Test]
    [NotInParallel]
    public async Task RootBounded_LoadParseAndRuntimeErrors()
    {
        // Missing file: parse_error result, JSON and text forms.
        var missingJson = await Ws.RunCliJsonAsync([Ws.MissingFile(), "--json"]);
        await Assert.That(missingJson.ExitCode).IsEqualTo(1);
        await Assert.That(missingJson.Root.GetProperty("status").GetString())
            .IsEqualTo("parse_error");
        await Assert.That(missingJson.Root.GetProperty("error").GetString())
            .IsNotNull();

        var missingText = await Ws.RunCliAsync([Ws.MissingFile(), "--max-steps", "10"]);
        await Assert.That(missingText.ExitCode).IsEqualTo(1);
        await Assert.That(missingText.Output).IsEqualTo(string.Empty);
        await Assert.That(missingText.Error).Contains("status: parse_error");
        await Assert.That(missingText.Error).Contains("stateToken: (none)");

        var parse = await Ws.RunCliJsonAsync(
            ["--syntax", "stl", "--source", "STT", "--json"]);
        await Assert.That(parse.ExitCode).IsEqualTo(1);
        await Assert.That(parse.Root.GetProperty("status").GetString())
            .IsEqualTo("parse_error");

        // Runtime error keeps the output produced before it and a token.
        var runtime = await Ws.RunCliJsonAsync(
            ["--syntax", "stl", "--source", Ws.DivZeroAfterA, "--json"]);
        await Assert.That(runtime.ExitCode).IsEqualTo(1);
        await Assert.That(runtime.Root.GetProperty("status").GetString())
            .IsEqualTo("runtime_error");
        await Assert.That(runtime.Root.GetProperty("outputText").GetString())
            .IsEqualTo("A");
        await Assert.That(runtime.Root.GetProperty("error").GetString())
            .Contains("Division by zero");
        await Assert.That(runtime.Root.GetProperty("stateToken").GetString())
            .IsNotNull();
    }

    [Test]
    [NotInParallel]
    public async Task RootBounded_TextDisplayStatuses()
    {
        var completed = await Ws.RunCliAsync(
            ["--syntax", "stl", "--source", Ws.PrintA, "--max-steps", "10"]);
        await Assert.That(completed.ExitCode).IsEqualTo(0);
        await Assert.That(completed.Output).IsEqualTo("A");
        await Assert.That(completed.Error).Contains("status: completed (steps 3)");
        await Assert.That(completed.Error).Contains("input consumed: 0");
        await Assert.That(completed.Error).Contains("stateToken: (none)");

        var stepLimit = await Ws.RunCliAsync(
            ["--syntax", "stl", "--source", Ws.PrintA, "--max-steps", "1"]);
        await Assert.That(stepLimit.ExitCode).IsEqualTo(0);
        await Assert.That(stepLimit.Output).IsEqualTo(string.Empty);
        await Assert.That(stepLimit.Error).Contains("status: step_limit (steps 1)");
        await Assert.That(stepLimit.Error).Contains("error: Step limit of 1 reached.");
        await Assert.That(stepLimit.Error).Contains("stateToken: ");
        await Assert.That(stepLimit.Error).DoesNotContain("stateToken: (none)");

        // Run-form output_limit keeps the fitting prefix, issues no
        // token, and explains why.
        var outputLimit = await Ws.RunCliAsync(
        [
            "--syntax", "stl", "--source", Ws.PrintAB,
            "--max-output-bytes", "1",
        ]);
        await Assert.That(outputLimit.ExitCode).IsEqualTo(0);
        await Assert.That(outputLimit.Output).IsEqualTo("A");
        await Assert.That(outputLimit.Error).Contains("status: output_limit");
        await Assert.That(outputLimit.Error).Contains("output truncated: true");
        await Assert.That(outputLimit.Error).Contains("stateToken: (none)");
        await Assert.That(outputLimit.Error).Contains("stateToken unavailable:");
    }

    [Test]
    [NotInParallel]
    public async Task RootBounded_TimeoutExit124()
    {
        // Not a race: the loop never terminates and the step budget
        // is unreachable within the timeout window, so timeout is
        // the only exit; 50 ms bounds the wait and leaves source
        // resolution ample time to finish first.
        var timeout = await Ws.RunCliAsync(
        [
            "--syntax", "stl", "--source", Ws.Loop,
            "--max-steps", "10000000000", "--timeout-ms", "50",
        ]);
        await Assert.That(timeout.ExitCode).IsEqualTo(124);
        await Assert.That(timeout.Error).Contains("status: timeout");
        await Assert.That(timeout.Error).Contains("timed out after 50 ms");
        await Assert.That(timeout.Error).DoesNotContain("stateToken: (none)");
    }

    [Test]
    [NotInParallel]
    public async Task RootBounded_InputForms()
    {
        // --input text (bounded form declares the input complete).
        var text = await Ws.RunCliJsonAsync(
        [
            "--syntax", "stl", "--source", Ws.EchoChar,
            "--input", "q", "--json",
        ]);
        await Assert.That(text.Root.GetProperty("outputText").GetString())
            .IsEqualTo("q");
        await Assert.That(text.Root.GetProperty("inputConsumed").GetInt64())
            .IsEqualTo(1);

        // --input - reads stdin in full.
        var stdin = await Ws.RunCliJsonAsync(
        [
            "--syntax", "stl", "--source", Ws.EchoChar,
            "--input", "-", "--json",
        ], input: "w");
        await Assert.That(stdin.Root.GetProperty("outputText").GetString())
            .IsEqualTo("w");

        // Reads past the end of complete input store NUL / zero.
        var eofChar = await Ws.RunCliJsonAsync(
        [
            "--syntax", "stl", "--source", Ws.EchoChar,
            "--input", "", "--json",
        ]);
        await Assert.That(eofChar.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(eofChar.Root.GetProperty("outputText").GetString())
            .IsEqualTo("\0");

        var number = await Ws.RunCliJsonAsync(
        [
            "--syntax", "stl", "--source", Ws.EchoNumber,
            "--input", "42\n", "--json",
        ]);
        await Assert.That(number.Root.GetProperty("outputText").GetString())
            .IsEqualTo("42\n");
        await Assert.That(number.Root.GetProperty("inputConsumed").GetInt64())
            .IsEqualTo(3);

        var eofNumber = await Ws.RunCliJsonAsync(
        [
            "--syntax", "stl", "--source", Ws.EchoNumber, "--json",
        ]);
        await Assert.That(eofNumber.Root.GetProperty("outputText").GetString())
            .IsEqualTo("0\n");
    }
}

public sealed class StepCliCoverageTests
{
    [Test]
    [NotInParallel]
    public async Task Step_TextDisplayPausedZeroAndCompleted()
    {
        var paused = await Ws.RunCliAsync(
            ["step", "--syntax", "stl", "--source", Ws.PrintA, "--steps", "1"]);
        await Assert.That(paused.ExitCode).IsEqualTo(0);
        await Assert.That(paused.Output).IsEqualTo(string.Empty);
        await Assert.That(paused.Error).Contains("status: paused (steps 1/1)");
        await Assert.That(paused.Error)
            .Contains("program counter: 1  next: output-char  last: push");
        await Assert.That(paused.Error).Contains("stack (depth 1): [65]");
        await Assert.That(paused.Error).Contains("heap (count 0): []");
        await Assert.That(paused.Error).Contains("call stack (depth 0): []");
        await Assert.That(paused.Error).Contains("input consumed: 0");
        await Assert.That(paused.Error).DoesNotContain("stateToken: (none)");

        // Zero steps observes the initial state: no last command.
        var zero = await Ws.RunCliAsync(
            ["step", "--syntax", "stl", "--source", Ws.PrintA, "--steps", "0"]);
        await Assert.That(zero.ExitCode).IsEqualTo(0);
        await Assert.That(zero.Error).Contains("status: paused (steps 0/0)");
        await Assert.That(zero.Error).Contains("next: push  last: (none)");

        // Running to end exactly: no next command, no token.
        var completed = await Ws.RunCliAsync(
            ["step", "--syntax", "stl", "--source", Ws.PrintA, "--steps", "10"]);
        await Assert.That(completed.ExitCode).IsEqualTo(0);
        await Assert.That(completed.Output).IsEqualTo("A");
        await Assert.That(completed.Error).Contains("status: completed (steps 3/10)");
        await Assert.That(completed.Error).Contains("next: (none)  last: end");
        await Assert.That(completed.Error).Contains("stateToken: (none)");
    }

    [Test]
    [NotInParallel]
    public async Task Step_TextDisplayHeapAndCallStack()
    {
        // push 10; push 42; store; call S -> inside the subroutine.
        var result = await Ws.RunCliAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.HeapAndCall,
            "--steps", "4",
        ]);
        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Error).Contains("status: paused (steps 4/4)");
        await Assert.That(result.Error).Contains("next: mark  last: call");
        await Assert.That(result.Error).Contains("stack (depth 0): []");
        await Assert.That(result.Error).Contains("heap (count 1): [10=42]");
        await Assert.That(result.Error).Contains("call stack (depth 1): [4]");
    }

    [Test]
    [NotInParallel]
    public async Task Step_WaitingCharAndNumberThenResume()
    {
        var waitingChar = await Ws.RunCliAsync(
            ["step", "--syntax", "stl", "--source", Ws.EchoChar, "--steps", "10"]);
        await Assert.That(waitingChar.ExitCode).IsEqualTo(3);
        await Assert.That(waitingChar.Error).Contains("status: waiting_input");
        await Assert.That(waitingChar.Error).Contains("waiting for input: char");

        // An unterminated number line waits without consuming input.
        var waiting = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.EchoNumber,
            "--steps", "10", "--input", "42", "--json",
        ]);
        await Assert.That(waiting.ExitCode).IsEqualTo(3);
        await Assert.That(waiting.Root.GetProperty("status").GetString())
            .IsEqualTo("waiting_input");
        await Assert.That(waiting.Root.GetProperty("waitingForInput")
            .GetProperty("kind").GetString()).IsEqualTo("number");
        await Assert.That(waiting.Root.GetProperty("inputConsumed").GetInt64())
            .IsEqualTo(0);
        var token = waiting.Root.GetProperty("stateToken").GetString()!;

        // Resume supplying the whole line (nothing was consumed).
        var resumed = await Ws.RunCliJsonAsync(
        [
            "step", "--state", token, "--advance-steps", "10",
            "--input", "42\r\n", "--json",
        ]);
        await Assert.That(resumed.ExitCode).IsEqualTo(0);
        await Assert.That(resumed.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(resumed.Root.GetProperty("outputText").GetString())
            .IsEqualTo("42\n");
        await Assert.That(resumed.Root.GetProperty("inputConsumed").GetInt64())
            .IsEqualTo(4);
    }

    [Test]
    [NotInParallel]
    public async Task Step_InputClosedAndStdinImpliesClosed()
    {
        var closedChar = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.EchoChar,
            "--steps", "10", "--input-closed", "--json",
        ]);
        await Assert.That(closedChar.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(closedChar.Root.GetProperty("outputText").GetString())
            .IsEqualTo("\0");

        // Closed input reads an unterminated final number line as-is.
        var closedNumber = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.EchoNumber,
            "--steps", "10", "--input", "42", "--input-closed", "--json",
        ]);
        await Assert.That(closedNumber.Root.GetProperty("outputText").GetString())
            .IsEqualTo("42\n");
        await Assert.That(closedNumber.Root.GetProperty("inputConsumed").GetInt64())
            .IsEqualTo(2);

        // --input - reads stdin in full, which closes the input: an
        // echo with no stdin completes with NUL instead of waiting.
        var stdin = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.EchoChar,
            "--steps", "10", "--input", "-", "--json",
        ], input: "");
        await Assert.That(stdin.ExitCode).IsEqualTo(0);
        await Assert.That(stdin.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(stdin.Root.GetProperty("outputText").GetString())
            .IsEqualTo("\0");

        var stdinText = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.EchoChar,
            "--steps", "10", "--input", "-", "--json",
        ], input: "z");
        await Assert.That(stdinText.Root.GetProperty("outputText").GetString())
            .IsEqualTo("z");
    }

    [Test]
    [NotInParallel]
    public async Task Step_OutputLimitRollsBackAndResumes()
    {
        // Character output: the incomplete step's output is rolled
        // back, so resuming with a larger limit does not duplicate.
        var limited = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.PrintAB,
            "--steps", "10", "--max-output-bytes", "1", "--json",
        ]);
        await Assert.That(limited.ExitCode).IsEqualTo(0);
        await Assert.That(limited.Root.GetProperty("status").GetString())
            .IsEqualTo("output_limit");
        await Assert.That(limited.Root.GetProperty("outputText").GetString())
            .IsEqualTo("A");
        await Assert.That(limited.Root.GetProperty("truncated").GetBoolean())
            .IsTrue();
        var token = limited.Root.GetProperty("stateToken").GetString()!;

        var resumed = await Ws.RunCliJsonAsync(
        [
            "step", "--state", token, "--advance-steps", "10",
            "--max-output-bytes", "10", "--json",
        ]);
        await Assert.That(resumed.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(resumed.Root.GetProperty("outputText").GetString())
            .IsEqualTo("B");

        // Text display of an output_limit stop.
        var text = await Ws.RunCliAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.PrintAB,
            "--steps", "10", "--max-output-bytes", "1",
        ]);
        await Assert.That(text.ExitCode).IsEqualTo(0);
        await Assert.That(text.Output).IsEqualTo("A");
        await Assert.That(text.Error).Contains("status: output_limit");
        await Assert.That(text.Error).Contains("output truncated: true");
        await Assert.That(text.Error).Contains("error: Output limit of 1 bytes");
    }

    [Test]
    [NotInParallel]
    public async Task Step_OutputLimitStringAndLineEvents()
    {
        // Above-BMP output-char is a string event (4 UTF-8 bytes).
        var emoji = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.PrintEmoji,
            "--steps", "10", "--max-output-bytes", "2", "--json",
        ]);
        await Assert.That(emoji.Root.GetProperty("status").GetString())
            .IsEqualTo("output_limit");
        await Assert.That(emoji.Root.GetProperty("outputText").GetString())
            .IsEqualTo(string.Empty);

        var emojiDone = await Ws.RunCliJsonAsync(
        [
            "step", "--state",
            emoji.Root.GetProperty("stateToken").GetString()!,
            "--advance-steps", "10", "--max-output-bytes", "4", "--json",
        ]);
        await Assert.That(emojiDone.Root.GetProperty("outputText").GetString())
            .IsEqualTo("\U0001F600");

        // Number output is a line event ("123\n").
        var number = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.PrintNumber123,
            "--steps", "10", "--max-output-bytes", "2", "--json",
        ]);
        await Assert.That(number.Root.GetProperty("status").GetString())
            .IsEqualTo("output_limit");
        await Assert.That(number.Root.GetProperty("outputText").GetString())
            .IsEqualTo(string.Empty);
    }

    [Test]
    [NotInParallel]
    public async Task Step_TimeoutAndRuntimeError()
    {
        // Same determinism argument as RootBounded_TimeoutExit124.
        var timeout = await Ws.RunCliJsonAsync(
        [
            "step", "--syntax", "stl", "--source", Ws.Loop,
            "--steps", "10000000000", "--timeout-ms", "50", "--json",
        ]);
        await Assert.That(timeout.ExitCode).IsEqualTo(124);
        await Assert.That(timeout.Root.GetProperty("status").GetString())
            .IsEqualTo("timeout");
        await Assert.That(timeout.Root.GetProperty("stateToken").GetString())
            .IsNotNull();

        var runtime = await Ws.RunCliAsync(
            ["step", "--syntax", "stl", "--source", Ws.DivZeroAfterA, "--steps", "10"]);
        await Assert.That(runtime.ExitCode).IsEqualTo(1);
        await Assert.That(runtime.Output).IsEqualTo("A");
        await Assert.That(runtime.Error).Contains("status: runtime_error");
        await Assert.That(runtime.Error).Contains("error: Division by zero");
        await Assert.That(runtime.Error).DoesNotContain("stateToken: (none)");
    }

    [Test]
    [NotInParallel]
    public async Task Step_ValidationErrors()
    {
        static async Task AssertInvalid(string[] args, string errorPart)
        {
            var result = await Ws.RunCliJsonAsync([.. args, "--json"]);
            await Assert.That(result.ExitCode).IsEqualTo(1);
            await Assert.That(result.Root.GetProperty("status").GetString())
                .IsEqualTo("invalid_request");
            await Assert.That(result.Root.GetProperty("error").GetString())
                .Contains(errorPart);
        }

        await AssertInvalid(
            ["step", "--syntax", "bogus", "--source", Ws.PrintA],
            "--syntax must be");
        await AssertInvalid(
            ["step", "--syntax", "stl", "--source", Ws.PrintA,
             "--advance-steps", "1"],
            "--advance-steps is only valid");
        await AssertInvalid(
            ["step", "--syntax", "stl", "--source", Ws.PrintA, "--steps", "-1"],
            "must not be negative");
        await AssertInvalid(
            ["step", "--state", "x", "--advance-steps", "-1"],
            "must not be negative");
        await AssertInvalid(
            ["step", "--syntax", "stl", "--source", Ws.PrintA,
             "--timeout-ms", "0"],
            "must be positive");
        await AssertInvalid(
            ["step", "--syntax", "stl", "--source", Ws.PrintA,
             "--max-output-bytes", "0"],
            "must be positive");
        await AssertInvalid(["step"], "Specify either path, --source, or --state");

        var path = Ws.TempFile(Ws.ToRaw(Ws.PrintA));
        try
        {
            await AssertInvalid(
                ["step", path, "--syntax", "stl", "--source", Ws.PrintA],
                "cannot be specified together");
        }
        finally
        {
            File.Delete(path);
        }

        // Missing file in step form is a parse_error result.
        var missing = await Ws.RunCliJsonAsync(
            ["step", Ws.MissingFile(), "--steps", "1", "--json"]);
        await Assert.That(missing.ExitCode).IsEqualTo(1);
        await Assert.That(missing.Root.GetProperty("status").GetString())
            .IsEqualTo("parse_error");
        await Assert.That(missing.Root.GetProperty("requestedSteps").GetInt64())
            .IsEqualTo(1);

        // A garbage state token is invalid_request, not a crash.
        var garbage = await Ws.RunCliJsonAsync(
            ["step", "--state", "not-a-token", "--json"]);
        await Assert.That(garbage.ExitCode).IsEqualTo(1);
        await Assert.That(garbage.Root.GetProperty("status").GetString())
            .IsEqualTo("invalid_request");
    }

    [Test]
    [NotInParallel]
    public async Task Step_ResumeAdvanceZeroKeepsLastStep()
    {
        var paused = await Ws.RunCliJsonAsync(
            ["step", "--syntax", "stl", "--source", Ws.PrintA,
             "--steps", "1", "--json"]);
        var token = paused.Root.GetProperty("stateToken").GetString()!;

        // Observing the resumed state reports the token's last step.
        var observed = await Ws.RunCliJsonAsync(
        [
            "step", "--state", token, "--advance-steps", "0", "--json",
        ]);
        await Assert.That(observed.Root.GetProperty("status").GetString())
            .IsEqualTo("paused");
        await Assert.That(observed.Root.GetProperty("steps").GetInt64())
            .IsEqualTo(1);
        var state = observed.Root.GetProperty("state");
        await Assert.That(state.GetProperty("lastCommand").GetString())
            .IsEqualTo("push");
        await Assert.That(state.GetProperty("lastStep")
            .GetProperty("command").GetString()).IsEqualTo("push");
        await Assert.That(state.GetProperty("nextCommand").GetString())
            .IsEqualTo("output-char");

        // A supplied source must match the token, in any alphabet.
        var matching = await Ws.RunCliJsonAsync(
        [
            "step", "--state", token, "--advance-steps", "10",
            "--source", Ws.ToRaw(Ws.PrintA), "--json",
        ]);
        await Assert.That(matching.Root.GetProperty("status").GetString())
            .IsEqualTo("completed");

        var mismatched = await Ws.RunCliJsonAsync(
        [
            "step", "--state", token, "--advance-steps", "10",
            "--syntax", "stl", "--source", Ws.PrintAB, "--json",
        ]);
        await Assert.That(mismatched.ExitCode).IsEqualTo(1);
        await Assert.That(mismatched.Root.GetProperty("status").GetString())
            .IsEqualTo("invalid_request");
    }
}

public sealed class ConvertAndConsoleCoverageTests
{
    [Test]
    [NotInParallel]
    public async Task Convert_DestinationAlphabets()
    {
        var raw = Ws.ToRaw(Ws.PrintA);

        var toSymbols = await Ws.RunCliAsync(
            ["convert", "--to-syntax", "symbols", "--source", raw]);
        await Assert.That(toSymbols.ExitCode).IsEqualTo(0);
        await Assert.That(toSymbols.Output).IsEqualTo(Ws.ToSymbols(Ws.PrintA));

        var toCustom = await Ws.RunCliAsync(
        [
            "convert", "--to-alphabet-space", "[S]",
            "--to-alphabet-tab", "[T]", "--to-alphabet-linefeed", "[L]",
            "--source", raw,
        ]);
        await Assert.That(toCustom.ExitCode).IsEqualTo(0);
        await Assert.That(toCustom.Output).IsEqualTo(
            Ws.PrintA.Replace("S", "[S]").Replace("T", "[T]").Replace("L", "[L]"));

        // From a custom alphabet, the default destination is raw.
        var fromCustom = await Ws.RunCliAsync(
        [
            "convert", "--alphabet-space", "[S]", "--alphabet-tab", "[T]",
            "--alphabet-linefeed", "[L]",
            "--source", Ws.PrintA.Replace("S", "[S]")
                .Replace("T", "[T]").Replace("L", "[L]"),
        ]);
        await Assert.That(fromCustom.ExitCode).IsEqualTo(0);
        await Assert.That(fromCustom.Output).IsEqualTo(raw);

        // From symbols to STL explicitly.
        var symbolsToStl = await Ws.RunCliAsync(
        [
            "convert", "--syntax", "symbols", "--to-syntax", "stl",
            "--source", Ws.ToSymbols(Ws.PrintA),
        ]);
        await Assert.That(symbolsToStl.Output).IsEqualTo(Ws.PrintA);

        // Conversion is token-level: comments drop, validity is not
        // required.
        var comments = await Ws.RunCliAsync(
            ["convert", "--source", "x y\t\nz"]);
        await Assert.That(comments.ExitCode).IsEqualTo(0);
        await Assert.That(comments.Output).IsEqualTo("STL");

        // "-" as the output path means stdout.
        var dash = await Ws.RunCliAsync(
            ["convert", "--output", "-", "--source", raw]);
        await Assert.That(dash.ExitCode).IsEqualTo(0);
        await Assert.That(dash.Output).IsEqualTo(Ws.PrintA);
    }

    [Test]
    [NotInParallel]
    public async Task Convert_OutputFileAndIoFailure()
    {
        var outputPath = Ws.TempFile(string.Empty, ".txt");
        try
        {
            var result = await Ws.RunCliAsync(
            [
                "convert", "--output", outputPath,
                "--source", Ws.ToRaw(Ws.PrintA),
            ]);
            await Assert.That(result.ExitCode).IsEqualTo(0);
            await Assert.That(result.Output).IsEqualTo(string.Empty);
            // Exact converted text, no trailing newline, no BOM.
            await Assert.That(File.ReadAllText(outputPath)).IsEqualTo(Ws.PrintA);
            await Assert.That(File.ReadAllBytes(outputPath)[0])
                .IsEqualTo((byte)'S');
        }
        finally
        {
            File.Delete(outputPath);
        }

        // Writing to a directory path is an I/O failure, exit 1.
        var directory = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var failed = await Ws.RunCliAsync(
            [
                "convert", "--output", directory,
                "--source", Ws.ToRaw(Ws.PrintA),
            ]);
            await Assert.That(failed.ExitCode).IsEqualTo(1);
            await Assert.That(failed.Error).Contains("error:");
        }
        finally
        {
            Directory.Delete(directory);
        }
    }

    [Test]
    [NotInParallel]
    public async Task Convert_ValidationAndLoadErrors()
    {
        static async Task AssertConvertError(string[] args, string errorPart)
        {
            var result = await Ws.RunCliAsync(args);
            await Assert.That(result.ExitCode).IsEqualTo(1);
            await Assert.That(result.Error).Contains(errorPart);
        }

        await AssertConvertError(
            ["convert", "--syntax", "bogus", "--source", "x"],
            "--syntax must be");
        await AssertConvertError(
            ["convert", "--to-syntax", "bogus", "--source", "x"],
            "--to-syntax must be");
        await AssertConvertError(
        [
            "convert", "--to-syntax", "stl", "--to-alphabet-space", "a",
            "--to-alphabet-tab", "b", "--to-alphabet-linefeed", "c",
            "--source", "x",
        ], "cannot be specified together");
        await AssertConvertError(
            ["convert", "--to-alphabet-space", "a", "--source", "x"],
            "must be specified together");
        await AssertConvertError(
        [
            "convert", "--to-alphabet-space", "a", "--to-alphabet-tab", "a",
            "--to-alphabet-linefeed", "c", "--source", "x",
        ], "Invalid custom alphabet");
        await AssertConvertError(
            ["convert"], "Specify either path or --source");
        await AssertConvertError(
            ["convert", Ws.MissingFile()], "error:");
        // A path containing a NUL character fails argument validation
        // in the file APIs, which is also reported as an I/O failure.
        await AssertConvertError(
            ["convert", "bad\0path.ws"], "error:");

        var path = Ws.TempFile(Ws.ToRaw(Ws.PrintA));
        try
        {
            await AssertConvertError(
                ["convert", path, "--source", "x"],
                "cannot be specified together");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [NotInParallel]
    public async Task Console_RuntimeErrorAndNumberIo()
    {
        var runtime = await Ws.RunCliAsync(
            ["--syntax", "stl", "--source", Ws.DivZeroAfterA]);
        await Assert.That(runtime.ExitCode).IsEqualTo(1);
        await Assert.That(runtime.Output).IsEqualTo("A");
        await Assert.That(runtime.Error).Contains("error: Division by zero");

        var number = await Ws.RunCliAsync(
            ["--syntax", "stl", "--source", Ws.EchoNumber], input: "42\n");
        await Assert.That(number.ExitCode).IsEqualTo(0);
        // Console output-number writes Environment.NewLine.
        await Assert.That(number.Output).IsEqualTo("42" + Environment.NewLine);

        // Console reads past the end store NUL / zero.
        var eofChar = await Ws.RunCliAsync(
            ["--syntax", "stl", "--source", Ws.EchoChar], input: "");
        await Assert.That(eofChar.Output).IsEqualTo("\0");

        var eofNumber = await Ws.RunCliAsync(
            ["--syntax", "stl", "--source", Ws.EchoNumber], input: "");
        await Assert.That(eofNumber.Output).IsEqualTo("0" + Environment.NewLine);

        // path and --source together in console form.
        var path = Ws.TempFile(Ws.ToRaw(Ws.PrintA));
        try
        {
            var both = await Ws.RunCliAsync(
                [path, "--syntax", "stl", "--source", Ws.PrintA]);
            await Assert.That(both.ExitCode).IsEqualTo(1);
            await Assert.That(both.Error)
                .Contains("path and --source cannot be specified together");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [NotInParallel]
    public async Task Help_SubcommandsAndUnknownOption()
    {
        var stepHelp = await Ws.RunCliAsync(["step", "--help"]);
        await Assert.That(stepHelp.ExitCode).IsEqualTo(0);
        await Assert.That(stepHelp.Output).Contains("--advance-steps");

        var convertHelp = await Ws.RunCliAsync(["convert", "--help"]);
        await Assert.That(convertHelp.ExitCode).IsEqualTo(0);
        await Assert.That(convertHelp.Output).Contains("--to-syntax");

        var unknown = await Ws.RunCliAsync(["--no-such-option"]);
        await Assert.That(unknown.ExitCode).IsNotEqualTo(0);
    }

    [Test]
    [NotInParallel]
    public async Task Cancellation_Exits130()
    {
        // The loop never terminates and the step budget is
        // unreachable, so the 50 ms cancellation is the only exit.
        // Console loop cancelled mid-run.
        using (var cts = new CancellationTokenSource())
        {
            cts.CancelAfter(TimeSpan.FromMilliseconds(50));
            var console = await Ws.RunCliAsync(
                ["--syntax", "stl", "--source", Ws.Loop],
                cancellationToken: cts.Token);
            await Assert.That(console.ExitCode).IsEqualTo(130);
        }

        // Bounded root loop cancelled mid-run.
        using (var cts = new CancellationTokenSource())
        {
            cts.CancelAfter(TimeSpan.FromMilliseconds(50));
            var bounded = await Ws.RunCliAsync(
            [
                "--syntax", "stl", "--source", Ws.Loop,
                "--max-steps", "10000000000", "--json",
            ], cancellationToken: cts.Token);
            await Assert.That(bounded.ExitCode).IsEqualTo(130);
        }

        // Step loop cancelled mid-run.
        using (var cts = new CancellationTokenSource())
        {
            cts.CancelAfter(TimeSpan.FromMilliseconds(50));
            var step = await Ws.RunCliAsync(
            [
                "step", "--syntax", "stl", "--source", Ws.Loop,
                "--steps", "10000000000", "--json",
            ], cancellationToken: cts.Token);
            await Assert.That(step.ExitCode).IsEqualTo(130);
        }

        // Convert with an already-cancelled token fails writing the
        // output file and exits quietly.
        var outputPath = Ws.TempFile(string.Empty, ".txt");
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var convert = await Ws.RunCliAsync(
            [
                "convert", "--output", outputPath,
                "--source", Ws.ToRaw(Ws.PrintA),
            ], cancellationToken: cts.Token);
            await Assert.That(convert.ExitCode).IsEqualTo(130);
        }
        finally
        {
            File.Delete(outputPath);
        }
    }
}

public sealed class StepDisplayCoverageTests
{
    [Test]
    [NotInParallel]
    public async Task ExitCodeFor_EveryStatus()
    {
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("completed")).IsEqualTo(0);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("paused")).IsEqualTo(0);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("step_limit")).IsEqualTo(0);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("output_limit")).IsEqualTo(0);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("waiting_input")).IsEqualTo(3);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("timeout")).IsEqualTo(124);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("invalid_request")).IsEqualTo(1);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("parse_error")).IsEqualTo(1);
        await Assert.That(WhitespaceStepDisplay.ExitCodeFor("runtime_error")).IsEqualTo(1);
    }

    [Test]
    [NotInParallel]
    public async Task Step_TextDisplayTruncatedState()
    {
        // 300 pushes: the stack snapshot keeps the top 256.
        var stackProgram = string.Concat(
            Enumerable.Range(0, 300).Select(static i => Ws.Push(i))) + Ws.End;
        var stack = await Ws.RunCliAsync(
        [
            "step", "--syntax", "stl", "--source", stackProgram,
            "--steps", "300",
        ]);
        await Assert.That(stack.ExitCode).IsEqualTo(0);
        await Assert.That(stack.Error).Contains("stack (depth 300): [");
        await Assert.That(stack.Error).Contains("] (truncated)");

        // 300 heap stores.
        var heapProgram = string.Concat(Enumerable.Range(0, 300).Select(
            static i => Ws.Push(i) + Ws.Push(i) + Ws.Store)) + Ws.End;
        var heap = await Ws.RunCliAsync(
        [
            "step", "--syntax", "stl", "--source", heapProgram,
            "--steps", "900",
        ]);
        await Assert.That(heap.ExitCode).IsEqualTo(0);
        await Assert.That(heap.Error).Contains("heap (count 300): [");
        await Assert.That(heap.Error).Contains("] (truncated)");

        // Recursive call: call-stack depth past the snapshot cap.
        var callProgram = Ws.Mark("S") + Ws.Call("S") + Ws.End;
        var call = await Ws.RunCliAsync(
        [
            "step", "--syntax", "stl", "--source", callProgram,
            "--steps", "602",
        ]);
        await Assert.That(call.ExitCode).IsEqualTo(0);
        await Assert.That(call.Error).Contains("call stack (depth 301): [");
        await Assert.That(call.Error).Contains("] (truncated)");
    }

    [Test]
    [NotInParallel]
    public async Task Step_TokenUnavailableForHugeSource()
    {
        // Canonical source past the state-token limit: the paused
        // result carries no token and says why, in text and JSON.
        var huge = string.Concat(
            Enumerable.Repeat(Ws.Push(1) + Ws.Discard, 200_000)) + Ws.End;
        var text = await Ws.RunCliAsync(
            ["step", "--syntax", "stl", "--source", huge, "--steps", "1"]);
        await Assert.That(text.ExitCode).IsEqualTo(0);
        await Assert.That(text.Error).Contains("status: paused");
        await Assert.That(text.Error).Contains("stateToken: (none)");
        await Assert.That(text.Error).Contains("stateToken unavailable:");
        await Assert.That(text.Error).Contains("Source length");
    }
}
