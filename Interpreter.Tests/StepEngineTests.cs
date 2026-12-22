using Esolang.Whitespace.Interpreter.Step;
using Esolang.Whitespace.Parser;
using Esolang.Whitespace.Processor;

namespace Esolang.Whitespace.Interpreter.Tests;

/// <summary>
/// Direct coverage of the shared step/run engine behind the CLI and
/// MCP surfaces: validation the hosts pre-empt (zero/negative bounds,
/// missing source and state), saturating step arithmetic, hash-only
/// and already-completed state tokens, and timeouts during source
/// resolution. Host-level behavior is covered through the CLI tests.
/// </summary>
public sealed class StepEngineTests
{
    static Task<WhitespaceRunResult> RunAsync(
        string? source = null,
        string input = "",
        long? maxSteps = null,
        int? timeoutMs = null,
        long? maxOutputBytes = null,
        string? state = null,
        bool? includeStateSource = null,
        CancellationToken cancellationToken = default,
        CancellationToken timeoutToken = default) =>
        WhitespaceStepEngine.RunAsync(
            source, WhitespaceAlphabet.Stl, input, maxSteps, timeoutMs,
            maxOutputBytes, state, includeStateSource, options: null,
            cancellationToken, timeoutToken);

    static Task<WhitespaceStepResult> StepAsync(
        string? source = null,
        string input = "",
        long? steps = null,
        long? advanceSteps = null,
        bool inputClosed = false,
        int? timeoutMs = null,
        long? maxOutputBytes = null,
        string? state = null,
        bool? includeStateSource = null,
        CancellationToken cancellationToken = default,
        CancellationToken timeoutToken = default) =>
        WhitespaceStepEngine.StepAsync(
            source, WhitespaceAlphabet.Stl, input, steps, advanceSteps,
            inputClosed, timeoutMs, maxOutputBytes, state,
            includeStateSource, options: null, cancellationToken,
            timeoutToken);

    [Test]
    public async Task SaturatingAdd_ClampsAtMaxValue()
    {
        await Assert.That(WhitespaceStepEngine.SaturatingAdd(1, 2)).IsEqualTo(3);
        await Assert.That(
            WhitespaceStepEngine.SaturatingAdd(long.MaxValue, 1))
            .IsEqualTo(long.MaxValue);
        await Assert.That(
            WhitespaceStepEngine.SaturatingAdd(long.MaxValue - 1, 1))
            .IsEqualTo(long.MaxValue);
    }

    [Test]
    public async Task Run_ValidationMatrix()
    {
        await Assert.That((await RunAsync(Ws.PrintA, timeoutMs: 0)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await RunAsync(Ws.PrintA, timeoutMs: -5)).Error)
            .Contains("timeoutMs must be positive");
        await Assert.That((await RunAsync(Ws.PrintA, maxOutputBytes: -1)).Error)
            .Contains("maxOutputBytes must not be negative");
        await Assert.That((await RunAsync(Ws.PrintA, maxSteps: -1)).Error)
            .Contains("maxSteps must not be negative");
        // Neither source nor state.
        await Assert.That((await RunAsync()).Error)
            .Contains("Either source or state is required");
        // Garbage token.
        await Assert.That((await RunAsync(state: "not-a-token")).Status)
            .IsEqualTo("invalid_request");
        // Null input is a programming error, not a result.
        var thrown = false;
        try
        {
            await RunAsync(Ws.PrintA, input: null!);
        }
        catch (ArgumentNullException)
        {
            thrown = true;
        }
        await Assert.That(thrown).IsTrue();
    }

    [Test]
    public async Task Step_ValidationMatrix()
    {
        await Assert.That((await StepAsync(Ws.PrintA, timeoutMs: 0)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await StepAsync(Ws.PrintA, maxOutputBytes: -1)).Error)
            .Contains("maxOutputBytes must not be negative");
        await Assert.That((await StepAsync(Ws.PrintA, steps: -1)).Error)
            .Contains("must not be negative");
        await Assert.That(
            (await StepAsync(state: "x", advanceSteps: -1)).Error)
            .Contains("must not be negative");
        await Assert.That((await StepAsync(Ws.PrintA, advanceSteps: 1)).Error)
            .Contains("advanceSteps requires a state token");
        await Assert.That(
            (await StepAsync(Ws.PrintA, steps: 1, state: "x")).Error)
            .Contains("mutually exclusive");
        await Assert.That((await StepAsync()).Error)
            .Contains("Either source or state is required");
        await Assert.That((await StepAsync("STT", steps: 1)).Status)
            .IsEqualTo("parse_error");
        await Assert.That((await StepAsync(state: "not-a-token")).Status)
            .IsEqualTo("invalid_request");
    }

    [Test]
    public async Task ZeroBounds_StopImmediately()
    {
        // maxSteps 0 is a step_limit before the first instruction.
        var run = await RunAsync(Ws.PrintA, maxSteps: 0);
        await Assert.That(run.Status).IsEqualTo("step_limit");
        await Assert.That(run.Steps).IsEqualTo(0);
        await Assert.That(run.Error).Contains("Step limit of 0 reached");
        await Assert.That(run.StateToken).IsNotNull();

        // maxOutputBytes 0 limits the first output byte.
        var runOutput = await RunAsync(Ws.PrintA, maxOutputBytes: 0);
        await Assert.That(runOutput.Status).IsEqualTo("output_limit");
        await Assert.That(runOutput.OutputText).IsEqualTo(string.Empty);
        await Assert.That(runOutput.Truncated).IsTrue();
        await Assert.That(runOutput.StateToken).IsNull();
        await Assert.That(runOutput.StateTokenUnavailableReason).IsNotNull();

        var stepOutput = await StepAsync(
            Ws.PrintA, steps: 10, maxOutputBytes: 0);
        await Assert.That(stepOutput.Status).IsEqualTo("output_limit");
        await Assert.That(stepOutput.OutputText).IsEqualTo(string.Empty);
        await Assert.That(stepOutput.StateToken).IsNotNull();
    }

    [Test]
    public async Task EmptyAndEndlessPrograms_Complete()
    {
        var empty = await StepAsync(string.Empty, steps: 10);
        await Assert.That(empty.Status).IsEqualTo("completed");
        await Assert.That(empty.Steps).IsEqualTo(0);
        await Assert.That(empty.State!.NextCommand).IsNull();
        await Assert.That(empty.State.LastCommand).IsNull();

        // Even a zero step budget reports an empty program completed.
        var emptyZero = await StepAsync(string.Empty, steps: 0);
        await Assert.That(emptyZero.Status).IsEqualTo("completed");

        var emptyRun = await RunAsync(string.Empty);
        await Assert.That(emptyRun.Status).IsEqualTo("completed");

        // Running off the end without an end instruction completes.
        var noEnd = await RunAsync(Ws.Push(65) + Ws.OutputChar);
        await Assert.That(noEnd.Status).IsEqualTo("completed");
        await Assert.That(noEnd.OutputText).IsEqualTo("A");
        await Assert.That(noEnd.Steps).IsEqualTo(2);
    }

    [Test]
    public async Task HugeStepBudgets_SaturateAndComplete()
    {
        var run = await RunAsync(Ws.PrintA, maxSteps: long.MaxValue);
        await Assert.That(run.Status).IsEqualTo("completed");

        var paused = await StepAsync(Ws.PrintA, steps: 1);
        var resumed = await StepAsync(
            state: paused.StateToken, advanceSteps: long.MaxValue);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        await Assert.That(resumed.RequestedSteps).IsEqualTo(long.MaxValue);
        await Assert.That(resumed.OutputText).IsEqualTo("A");
    }

    [Test]
    public async Task HashOnlyToken_RequiresMatchingSource()
    {
        var paused = await StepAsync(
            Ws.PrintA, steps: 1, includeStateSource: false);
        await Assert.That(paused.Status).IsEqualTo("paused");
        await Assert.That(paused.StateToken).IsNotNull();

        // Resuming a hash-only token without source is invalid.
        var noSource = await StepAsync(
            state: paused.StateToken, advanceSteps: 10);
        await Assert.That(noSource.Status).IsEqualTo("invalid_request");
        await Assert.That(noSource.Error).Contains("does not embed");

        // A mismatched source is invalid; the same program in another
        // alphabet matches by canonical form.
        var mismatched = await StepAsync(
            Ws.PrintAB, state: paused.StateToken, advanceSteps: 10);
        await Assert.That(mismatched.Status).IsEqualTo("invalid_request");

        var matched = await WhitespaceStepEngine.StepAsync(
            Ws.ToRaw(Ws.PrintA), WhitespaceAlphabet.Raw, string.Empty,
            steps: null, advanceSteps: 0, inputClosed: false,
            timeoutMs: null, maxOutputBytes: null,
            state: paused.StateToken, includeStateSource: null,
            options: null, CancellationToken.None);
        await Assert.That(matched.Status).IsEqualTo("paused");
        // The hash-only form is inherited when includeStateSource is
        // not specified, so the fresh token still needs the source.
        var stillHashOnly = await StepAsync(
            state: matched.StateToken, advanceSteps: 10);
        await Assert.That(stillHashOnly.Status).IsEqualTo("invalid_request");

        // Explicitly embedding the source upgrades the token form.
        var embedded = await StepAsync(
            Ws.PrintA, state: paused.StateToken, advanceSteps: 0,
            includeStateSource: true);
        var resumed = await StepAsync(
            state: embedded.StateToken, advanceSteps: 10);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        await Assert.That(resumed.OutputText).IsEqualTo("A");
    }

    [Test]
    public async Task ClosedInputToken_RejectsAppendedInput()
    {
        // Consume the only input character with the input closed, so
        // the issued token records the closed declaration.
        var paused = await StepAsync(
            Ws.EchoChar, input: "z", steps: 2, inputClosed: true);
        await Assert.That(paused.Status).IsEqualTo("paused");
        await Assert.That(paused.InputConsumed).IsEqualTo(1);

        var appendedRun = await RunAsync(
            input: "x", state: paused.StateToken);
        await Assert.That(appendedRun.Status).IsEqualTo("invalid_request");
        await Assert.That(appendedRun.Error).Contains("declared complete");
        await Assert.That(appendedRun.Steps).IsEqualTo(2);
        await Assert.That(appendedRun.InputConsumed).IsEqualTo(1);

        var appendedStep = await StepAsync(
            input: "x", state: paused.StateToken, advanceSteps: 10);
        await Assert.That(appendedStep.Status).IsEqualTo("invalid_request");

        // Resuming without appended input stays closed and completes.
        var resumed = await StepAsync(
            state: paused.StateToken, advanceSteps: 10);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        await Assert.That(resumed.OutputText).IsEqualTo("z");
    }

    [Test]
    public async Task CompletedToken_ResumesAsCompleted()
    {
        // A token issued at the end of the program (program counter
        // past the last instruction) resumes as completed in both
        // forms, without executing anything.
        var program = WhitespaceParser.Parse(Ws.PrintA, WhitespaceAlphabet.Stl);
        var context = new WhitespaceContext(
            program,
            initialState: new WhitespaceResumeState(
                program.Instructions.Count, steps: 3,
                stack: [], heap: new Dictionary<System.Numerics.BigInteger,
                    System.Numerics.BigInteger>(),
                callStack: []));
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, inputConsumed: 0, inputClosed: false,
            includeSource: true, out var token, out _)).IsTrue();

        var step = await StepAsync(state: token, advanceSteps: 10);
        await Assert.That(step.Status).IsEqualTo("completed");
        await Assert.That(step.Steps).IsEqualTo(3);
        await Assert.That(step.State!.NextCommand).IsNull();
        await Assert.That(step.StateToken).IsNull();

        var run = await RunAsync(state: token);
        await Assert.That(run.Status).IsEqualTo("completed");
        await Assert.That(run.Steps).IsEqualTo(3);
    }

    [Test]
    public async Task Timeout_DuringResolutionAndExecution()
    {
        // Resolution timeout, deterministically: an already-cancelled
        // timeout token is injected, so the timeout is reported from
        // source resolution (0 steps, no state token) without racing
        // a 1 ms timer against a huge parse. timeoutMs only supplies
        // the message.
        using var timeoutSource = new CancellationTokenSource();
        timeoutSource.Cancel();
        var step = await StepAsync(
            Ws.PrintA, steps: 10, timeoutMs: 1,
            timeoutToken: timeoutSource.Token);
        await Assert.That(step.Status).IsEqualTo("timeout");
        await Assert.That(step.Steps).IsEqualTo(0);
        await Assert.That(step.Error).Contains("timed out after 1 ms");
        await Assert.That(step.StateToken).IsNull();

        var run = await RunAsync(
            Ws.PrintA, timeoutMs: 1, timeoutToken: timeoutSource.Token);
        await Assert.That(run.Status).IsEqualTo("timeout");
        await Assert.That(run.Steps).IsEqualTo(0);
        await Assert.That(run.Error).Contains("timed out after 1 ms");
        await Assert.That(run.StateToken).IsNull();

        // Execution timeouts carry a resumable token in both forms.
        // These keep a real timer, but the outcome is not a race:
        // the loop never terminates and the step budget is
        // unreachable, so the only way out is the timeout firing;
        // 50 ms merely bounds how long the test waits, and gives
        // source resolution ample time to finish first.
        var runLoop = await RunAsync(
            Ws.Loop, maxSteps: long.MaxValue, timeoutMs: 50);
        await Assert.That(runLoop.Status).IsEqualTo("timeout");
        await Assert.That(runLoop.StateToken).IsNotNull();

        var stepLoop = await StepAsync(
            Ws.Loop, steps: long.MaxValue, timeoutMs: 50);
        await Assert.That(stepLoop.Status).IsEqualTo("timeout");
        await Assert.That(stepLoop.StateToken).IsNotNull();
        await Assert.That(stepLoop.State).IsNotNull();
    }

    [Test]
    public async Task Cancellation_Propagates()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var runThrown = false;
        try
        {
            await RunAsync(Ws.PrintA, cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            runThrown = true;
        }
        await Assert.That(runThrown).IsTrue();

        var stepThrown = false;
        try
        {
            await StepAsync(
                Ws.PrintA, steps: 1, cancellationToken: cts.Token);
        }
        catch (OperationCanceledException)
        {
            stepThrown = true;
        }
        await Assert.That(stepThrown).IsTrue();
    }

    [Test]
    public async Task NumberInput_InvalidAndWaitingForms()
    {
        // Invalid number input is a runtime error at the read.
        var invalid = await RunAsync(Ws.EchoNumber, input: "abc\n");
        await Assert.That(invalid.Status).IsEqualTo("runtime_error");
        await Assert.That(invalid.Error).Contains("not a decimal integer");
        await Assert.That(invalid.StateToken).IsNotNull();

        // The run form declared its input complete and consumed it
        // all, so the runtime-error token rejects appended input;
        // resuming as-is re-executes the read at end of input (zero).
        var appended = await RunAsync(
            input: "7\n", state: invalid.StateToken);
        await Assert.That(appended.Status).IsEqualTo("invalid_request");
        var retried = await RunAsync(state: invalid.StateToken);
        await Assert.That(retried.Status).IsEqualTo("completed");
        await Assert.That(retried.OutputText).IsEqualTo("0\n");

        // Negative numbers and surrounding whitespace parse.
        var negative = await RunAsync(Ws.EchoNumber, input: " -42 \n");
        await Assert.That(negative.OutputText).IsEqualTo("-42\n");
    }
}
