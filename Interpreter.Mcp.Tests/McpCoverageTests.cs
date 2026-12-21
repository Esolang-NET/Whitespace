namespace Esolang.Whitespace.Interpreter.Mcp.Tests;

/// <summary>
/// MCP tool surface coverage: argument validation and server-side
/// caps, format/alphabet resolution, every result status, state
/// token resume forms, and resource limits.
/// </summary>
public sealed class McpCoverageTests
{
    [Test]
    public async Task Run_ValidationMatrix()
    {
        var longSource = new string('x', WhitespaceMcpTools.MaxSourceLength + 1);
        await Assert.That((await WhitespaceMcpTools.RunAsync(longSource)).Error)
            .Contains("source must be at most");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: "stl",
            input: new string('x', WhitespaceMcpTools.MaxInputLength + 1))).Error)
            .Contains("input must be at most");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            state: new string('x', WhitespaceMcpTools.MaxStateTokenLength + 1))).Error)
            .Contains("state must be at most");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: "stl", maxSteps: 0)).Error)
            .Contains("must be positive");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: "stl", timeoutMs: 0)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: "stl", maxOutputBytes: -1)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: "custom")).Error)
            .Contains("requires the alphabet object");
        // Empty format behaves as omitted; case/whitespace normalize.
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.ToRaw(Ws.PrintA), format: "")).OutputText).IsEqualTo("A");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: " STL ")).OutputText).IsEqualTo("A");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            Ws.ToRaw(Ws.PrintA), format: "raw")).OutputText).IsEqualTo("A");
    }

    [Test]
    public async Task Step_ValidationMatrix()
    {
        var longSource = new string('x', WhitespaceMcpTools.MaxSourceLength + 1);
        var longInput = new string('x', WhitespaceMcpTools.MaxInputLength + 1);
        var longState = new string('x', WhitespaceMcpTools.MaxStateTokenLength + 1);

        var both = await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", steps: 1, state: "x");
        await Assert.That(both.Status).IsEqualTo("invalid_request");
        await Assert.That(both.Error).Contains("mutually exclusive");
        await Assert.That(both.RequestedSteps).IsEqualTo(1);

        await Assert.That((await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", advanceSteps: 1)).Error)
            .Contains("only valid together with state");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", steps: -1)).Error)
            .Contains("must not be negative");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            state: "x", advanceSteps: -1)).RequestedSteps).IsEqualTo(0);
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", timeoutMs: 0)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", maxOutputBytes: 0)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.StepAsync(longSource)).Error)
            .Contains("source must be at most");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", input: longInput)).Error)
            .Contains("input must be at most");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            state: longState)).Error).Contains("state must be at most");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "bogus")).Status).IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.StepAsync()).Error)
            .Contains("source is required");

        // Shallow requestedSteps is clamped to the server cap even
        // when validation fails before execution.
        var clamped = await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl",
            steps: WhitespaceMcpTools.MaxStepsCap + 1, state: "x");
        await Assert.That(clamped.RequestedSteps)
            .IsEqualTo(WhitespaceMcpTools.MaxStepsCap);
    }

    [Test]
    public async Task Caps_AreClampedNotRejected()
    {
        var run = await WhitespaceMcpTools.RunAsync(
            Ws.PrintA, format: "stl",
            maxSteps: long.MaxValue, timeoutMs: int.MaxValue,
            maxOutputBytes: int.MaxValue);
        await Assert.That(run.Status).IsEqualTo("completed");
        await Assert.That(run.OutputText).IsEqualTo("A");

        var step = await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", steps: long.MaxValue);
        await Assert.That(step.Status).IsEqualTo("completed");
        await Assert.That(step.RequestedSteps)
            .IsEqualTo(WhitespaceMcpTools.MaxStepsCap);

        var paused = await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", steps: 1);
        var resumed = await WhitespaceMcpTools.StepAsync(
            state: paused.StateToken, advanceSteps: long.MaxValue);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        // The advance increment is clamped to the cap; the reported
        // requested total adds the token's one completed step.
        await Assert.That(resumed.RequestedSteps)
            .IsEqualTo(WhitespaceMcpTools.MaxStepsCap + 1);
    }

    [Test]
    public async Task AlphabetResolution_Matrix()
    {
        // Direct matrix over the internal resolver.
        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            null, null, out var resolved, out var error)).IsTrue();
        await Assert.That(resolved.Space).IsEqualTo(" ");
        await Assert.That(error).IsEqualTo(string.Empty);

        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "  ", null, out resolved, out _)).IsTrue();
        await Assert.That(resolved.Tab).IsEqualTo("\t");

        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "symbols", null, out resolved, out _)).IsTrue();
        await Assert.That(resolved.Linefeed).IsEqualTo("\u23ce");

        var alphabet = new WhitespaceCustomAlphabet("[S]", "[T]", "[L]");
        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "custom", alphabet, out resolved, out _)).IsTrue();
        await Assert.That(resolved.Space).IsEqualTo("[S]");
        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "", alphabet, out resolved, out _)).IsTrue();

        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "stl", alphabet, out _, out error)).IsFalse();
        await Assert.That(error).Contains("cannot be combined");

        foreach (var incomplete in new[]
                 {
                     new WhitespaceCustomAlphabet(null, "T", "L"),
                     new WhitespaceCustomAlphabet("S", null, "L"),
                     new WhitespaceCustomAlphabet("S", "T", null),
                 })
        {
            await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
                null, incomplete, out _, out error)).IsFalse();
            await Assert.That(error).Contains("requires space, tab, and linefeed");
        }

        var longToken = new string(
            'x', WhitespaceMcpTools.MaxAlphabetTokenLength + 1);
        foreach (var tooLong in new[]
                 {
                     new WhitespaceCustomAlphabet(longToken, "T", "L"),
                     new WhitespaceCustomAlphabet("S", longToken, "L"),
                     new WhitespaceCustomAlphabet("S", "T", longToken),
                 })
        {
            await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
                null, tooLong, out _, out error)).IsFalse();
            await Assert.That(error).Contains("at most");
        }

        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            null, new WhitespaceCustomAlphabet("", "T", "L"),
            out _, out error)).IsFalse();
        await Assert.That(error).Contains("Invalid custom alphabet");

        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "custom", null, out _, out error)).IsFalse();
        await Assert.That(error).Contains("requires the alphabet object");

        await Assert.That(WhitespaceMcpTools.TryResolveAlphabet(
            "bogus", null, out _, out error)).IsFalse();
        await Assert.That(error).Contains("format must be");
    }

    [Test]
    public async Task Run_OutputLimitTimeoutAndRuntimeError()
    {
        // Run-form output_limit: fitting prefix, no token, reason.
        var limited = await WhitespaceMcpTools.RunAsync(
            Ws.PrintNumber123, format: "stl", maxOutputBytes: 2);
        await Assert.That(limited.Status).IsEqualTo("output_limit");
        await Assert.That(limited.OutputText).IsEqualTo("12");
        await Assert.That(limited.Truncated).IsTrue();
        await Assert.That(limited.StateToken).IsNull();
        await Assert.That(limited.StateTokenUnavailableReason).IsNotNull();

        // A multi-byte rune that does not fit is not split.
        var emoji = await WhitespaceMcpTools.RunAsync(
            Ws.Push(65) + Ws.OutputChar + Ws.PrintEmoji,
            format: "stl", maxOutputBytes: 3);
        await Assert.That(emoji.Status).IsEqualTo("output_limit");
        await Assert.That(emoji.OutputText).IsEqualTo("A");

        var timeout = await WhitespaceMcpTools.RunAsync(
            Ws.Loop, format: "stl",
            maxSteps: WhitespaceMcpTools.MaxStepsCap, timeoutMs: 50);
        await Assert.That(timeout.Status).IsEqualTo("timeout");
        await Assert.That(timeout.StateToken).IsNotNull();

        var runtime = await WhitespaceMcpTools.RunAsync(
            Ws.DivZeroAfterA, format: "stl");
        await Assert.That(runtime.Status).IsEqualTo("runtime_error");
        await Assert.That(runtime.OutputText).IsEqualTo("A");
        await Assert.That(runtime.Error).Contains("Division by zero");
        await Assert.That(runtime.StateToken).IsNotNull();
    }

    [Test]
    public async Task Step_OutputLimitTimeoutRuntimeAndWaitingNumber()
    {
        var limited = await WhitespaceMcpTools.StepAsync(
            Ws.PrintAB, format: "stl", steps: 10, maxOutputBytes: 1);
        await Assert.That(limited.Status).IsEqualTo("output_limit");
        await Assert.That(limited.OutputText).IsEqualTo("A");
        var resumed = await WhitespaceMcpTools.StepAsync(
            state: limited.StateToken, advanceSteps: 10, maxOutputBytes: 10);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        await Assert.That(resumed.OutputText).IsEqualTo("B");

        var timeout = await WhitespaceMcpTools.StepAsync(
            Ws.Loop, format: "stl",
            steps: WhitespaceMcpTools.MaxStepsCap, timeoutMs: 50);
        await Assert.That(timeout.Status).IsEqualTo("timeout");
        await Assert.That(timeout.StateToken).IsNotNull();
        await Assert.That(timeout.State).IsNotNull();

        var runtime = await WhitespaceMcpTools.StepAsync(
            Ws.DivZeroAfterA, format: "stl", steps: 10);
        await Assert.That(runtime.Status).IsEqualTo("runtime_error");
        await Assert.That(runtime.OutputText).IsEqualTo("A");
        await Assert.That(runtime.State!.NextCommand).IsEqualTo("divide");

        var waiting = await WhitespaceMcpTools.StepAsync(
            Ws.EchoNumber, format: "stl", steps: 10, input: "42");
        await Assert.That(waiting.Status).IsEqualTo("waiting_input");
        await Assert.That(waiting.WaitingForInput!.Kind).IsEqualTo("number");
        await Assert.That(waiting.InputConsumed).IsEqualTo(0);

        var closed = await WhitespaceMcpTools.StepAsync(
            Ws.EchoNumber, format: "stl", steps: 10,
            input: "42", inputClosed: true);
        await Assert.That(closed.Status).IsEqualTo("completed");
        await Assert.That(closed.OutputText).IsEqualTo("42\n");
    }

    [Test]
    public async Task StateToken_HashOnlyAndClosedInput()
    {
        var paused = await WhitespaceMcpTools.StepAsync(
            Ws.PrintA, format: "stl", steps: 1, includeStateSource: false);
        await Assert.That(paused.StateToken).IsNotNull();

        var noSource = await WhitespaceMcpTools.RunAsync(state: paused.StateToken);
        await Assert.That(noSource.Status).IsEqualTo("invalid_request");

        var mismatched = await WhitespaceMcpTools.RunAsync(
            Ws.PrintAB, format: "stl", state: paused.StateToken);
        await Assert.That(mismatched.Status).IsEqualTo("invalid_request");

        // The same program in raw form matches the hash.
        var matched = await WhitespaceMcpTools.RunAsync(
            Ws.ToRaw(Ws.PrintA), state: paused.StateToken);
        await Assert.That(matched.Status).IsEqualTo("completed");
        await Assert.That(matched.OutputText).IsEqualTo("A");

        // A token issued with closed, fully consumed input rejects
        // appended input.
        var closedPaused = await WhitespaceMcpTools.StepAsync(
            Ws.EchoChar, format: "stl", steps: 2,
            input: "z", inputClosed: true);
        await Assert.That(closedPaused.Status).IsEqualTo("paused");
        var appended = await WhitespaceMcpTools.StepAsync(
            input: "x", state: closedPaused.StateToken, advanceSteps: 10);
        await Assert.That(appended.Status).IsEqualTo("invalid_request");
        await Assert.That(appended.Error).Contains("declared complete");
    }

    [Test]
    public async Task Step_StateTruncationAndHeapCall()
    {
        var heapCall = await WhitespaceMcpTools.StepAsync(
            Ws.HeapAndCall, format: "stl", steps: 4);
        await Assert.That(heapCall.State!.Heap).Count().IsEqualTo(1);
        await Assert.That(heapCall.State.Heap[0].Address).IsEqualTo("10");
        await Assert.That(heapCall.State.Heap[0].Value).IsEqualTo("42");
        await Assert.That(heapCall.State.CallStack).IsEquivalentTo([4]);
        await Assert.That(heapCall.State.LastStep!.Command).IsEqualTo("call");

        var stackProgram = string.Concat(
            Enumerable.Range(0, 300).Select(static i => Ws.Push(i))) + Ws.End;
        var stack = await WhitespaceMcpTools.StepAsync(
            stackProgram, format: "stl", steps: 300);
        await Assert.That(stack.State!.StackDepth).IsEqualTo(300);
        await Assert.That(stack.State.Stack).Count()
            .IsEqualTo(WhitespaceMcpTools.MaxStateElements);
        await Assert.That(stack.State.StackTruncated).IsTrue();
        await Assert.That(stack.State.Stack[0]).IsEqualTo("44");
    }

    [Test]
    public async Task ResourceLimits_StackAndCallStack()
    {
        // mark S; push 1; jump S -- the stack grows without bound
        // until the server-side depth limit stops it.
        var stackLoop = Ws.Mark("S") + Ws.Push(1) + Ws.Jump("S");
        var stack = await WhitespaceMcpTools.RunAsync(
            stackLoop, format: "stl", timeoutMs: 30000);
        await Assert.That(stack.Status).IsEqualTo("runtime_error");
        await Assert.That(stack.Error).Contains("Stack depth limit");

        // mark S; call S -- unbounded recursion.
        var callLoop = Ws.Mark("S") + Ws.Call("S") + Ws.End;
        var call = await WhitespaceMcpTools.RunAsync(
            callLoop, format: "stl", timeoutMs: 30000);
        await Assert.That(call.Status).IsEqualTo("runtime_error");
        await Assert.That(call.Error).Contains("Call stack depth limit");
    }
}
