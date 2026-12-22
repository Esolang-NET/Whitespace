namespace Esolang.Whitespace.Interpreter.Mcp.Tests;

public sealed class WhitespaceMcpToolsTests
{
    const string PrintA = "SSSTSSSSSTLTLSSLLL";
    const string EchoChar = "SSSLTLTSSSSLTTTTLSSLLL";

    [Test]
    public async Task Run_Stl_Completed()
    {
        var result = await WhitespaceMcpTools.RunAsync(PrintA, format: "stl");
        await Assert.That(result.Status).IsEqualTo("completed");
        await Assert.That(result.OutputText).IsEqualTo("A");
        await Assert.That(result.Steps).IsEqualTo(3);
        await Assert.That(result.StateToken).IsNull();
    }

    [Test]
    public async Task Run_RawDefault_AndSymbols()
    {
        var raw = PrintA.Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');
        var result = await WhitespaceMcpTools.RunAsync(raw);
        await Assert.That(result.OutputText).IsEqualTo("A");

        var symbols = PrintA.Replace("S", "\u2423").Replace("T", "\u21e5").Replace("L", "\u23ce");
        result = await WhitespaceMcpTools.RunAsync(symbols, format: "symbols");
        await Assert.That(result.OutputText).IsEqualTo("A");
    }

    [Test]
    public async Task Run_CustomAlphabet_AndTokenResumeWithoutAlphabet()
    {
        var source = PrintA.Replace("S", "[S]").Replace("T", "[T]").Replace("L", "[L]");
        var alphabet = new WhitespaceCustomAlphabet("[S]", "[T]", "[L]");
        var limited = await WhitespaceMcpTools.RunAsync(
            source, alphabet: alphabet, maxSteps: 1);
        await Assert.That(limited.Status).IsEqualTo("step_limit");
        await Assert.That(limited.StateToken).IsNotNull();

        var resumed = await WhitespaceMcpTools.RunAsync(state: limited.StateToken);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        await Assert.That(resumed.OutputText).IsEqualTo("A");
        await Assert.That(resumed.Steps).IsEqualTo(3);
    }

    [Test]
    public async Task Step_PausedWaitingAndResume()
    {
        var paused = await WhitespaceMcpTools.StepAsync(
            PrintA, format: "stl", steps: 1);
        await Assert.That(paused.Status).IsEqualTo("paused");
        await Assert.That(paused.State!.Stack).IsEquivalentTo(["65"]);
        await Assert.That(paused.State.NextCommand).IsEqualTo("output-char");
        await Assert.That(paused.StateToken).IsNotNull();

        var waiting = await WhitespaceMcpTools.StepAsync(
            EchoChar, format: "stl", steps: 10);
        await Assert.That(waiting.Status).IsEqualTo("waiting_input");
        await Assert.That(waiting.WaitingForInput!.Kind).IsEqualTo("char");

        var resumed = await WhitespaceMcpTools.StepAsync(
            input: "q", state: waiting.StateToken, advanceSteps: 10);
        await Assert.That(resumed.Status).IsEqualTo("completed");
        await Assert.That(resumed.OutputText).IsEqualTo("q");
        await Assert.That(resumed.InputConsumed).IsEqualTo(1);
    }

    [Test]
    public async Task InvalidRequests_DoNotThrow()
    {
        await Assert.That((await WhitespaceMcpTools.RunAsync()).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(PrintA, format: "bogus")).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            PrintA, format: "stl",
            alphabet: new WhitespaceCustomAlphabet("S", "T", "L"))).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            PrintA, alphabet: new WhitespaceCustomAlphabet("S", "S", "L"))).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            PrintA, alphabet: new WhitespaceCustomAlphabet(null, "T", "L"))).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            PrintA, format: "stl", steps: 1, state: "x")).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.StepAsync(
            PrintA, format: "stl", advanceSteps: 1)).Status)
            .IsEqualTo("invalid_request");
        await Assert.That((await WhitespaceMcpTools.RunAsync(
            "STT", format: "stl")).Status).IsEqualTo("parse_error");
    }

    [Test]
    public async Task Limits_AreClampedAndEnforced()
    {
        var outputLimited = await WhitespaceMcpTools.RunAsync(
            PrintA, format: "stl", maxOutputBytes: 0 + 1);
        await Assert.That(outputLimited.Status).IsEqualTo("completed");

        var stepLimited = await WhitespaceMcpTools.RunAsync(
            "LSLSL", format: "stl", maxSteps: 100, timeoutMs: 5000);
        // jump to mark-less label is a parse error; use a real loop:
        await Assert.That(stepLimited.Status).IsEqualTo("parse_error");

        var loop = await WhitespaceMcpTools.RunAsync(
            "LSSSLLSLSL", format: "stl", maxSteps: 10);
        await Assert.That(loop.Status).IsEqualTo("step_limit");
        await Assert.That(loop.Steps).IsEqualTo(10);
        await Assert.That(loop.StateToken).IsNotNull();
    }

    [Test]
    public async Task State_DecodesTokenWithoutExecuting()
    {
        var paused = await WhitespaceMcpTools.StepAsync(
            Ws.HeapAndCall, format: "stl", steps: 4);
        var result = await WhitespaceMcpTools.StateAsync(paused.StateToken!);
        await Assert.That(result.Status).IsEqualTo("completed");
        await Assert.That(result.Error).IsNull();
        var document = result.State!;
        await Assert.That(document.FormatVersion).IsEqualTo(1);
        await Assert.That(document.Language).IsEqualTo(4);
        // Embedded source is canonical S/T/L; no format was needed.
        await Assert.That(document.Source).IsEqualTo(Ws.HeapAndCall);
        await Assert.That(document.SourceHash).IsNull();
        await Assert.That(document.Steps).IsEqualTo(4);
        await Assert.That(document.State.Heap![0])
            .IsEquivalentTo(["10", "42"]);
        await Assert.That(document.State.CallStack).Count().IsEqualTo(1);
    }

    [Test]
    public async Task State_HashOnly_AndVerificationSourceFormats()
    {
        var paused = await WhitespaceMcpTools.StepAsync(
            Ws.HeapAndCall, format: "stl", steps: 4,
            includeStateSource: false);
        var bare = await WhitespaceMcpTools.StateAsync(paused.StateToken!);
        await Assert.That(bare.Status).IsEqualTo("completed");
        await Assert.That(bare.State!.Source).IsNull();
        await Assert.That(bare.State.SourceHash).IsNotNull();
        await Assert.That(bare.State.SourceHash!.Length).IsEqualTo(32);

        // format/alphabet describe only the verification source;
        // the document still reports sh, never sr.
        var raw = Ws.ToRaw(Ws.HeapAndCall);
        var byRaw = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!, source: raw);
        await Assert.That(byRaw.Status).IsEqualTo("completed");
        await Assert.That(byRaw.State!.Source).IsNull();
        await Assert.That(byRaw.State.SourceHash)
            .IsEqualTo(bare.State.SourceHash);

        var custom = Ws.HeapAndCall
            .Replace("S", "[S]").Replace("T", "[T]").Replace("L", "[L]");
        var byCustom = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!, source: custom,
            alphabet: new WhitespaceCustomAlphabet("[S]", "[T]", "[L]"));
        await Assert.That(byCustom.Status).IsEqualTo("completed");

        var bySymbols = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!, source: Ws.ToSymbols(Ws.HeapAndCall),
            format: "symbols");
        await Assert.That(bySymbols.Status).IsEqualTo("completed");
        await Assert.That(bySymbols.State!.Source).IsNull();

        var mismatch = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!, source: PrintA, format: "stl");
        await Assert.That(mismatch.Status).IsEqualTo("invalid_request");
        await Assert.That(mismatch.State).IsNull();
        await Assert.That(mismatch.Error).Contains("hash");
    }

    [Test]
    public async Task State_InvalidRequestsAndParseError()
    {
        var nullState = await WhitespaceMcpTools.StateAsync(null!);
        await Assert.That(nullState.Status).IsEqualTo("invalid_request");
        await Assert.That(nullState.Error).Contains("state is required");

        var garbage = await WhitespaceMcpTools.StateAsync("!!!");
        await Assert.That(garbage.Status).IsEqualTo("invalid_request");
        await Assert.That(garbage.State).IsNull();
        await Assert.That(garbage.Error).IsNotNull();

        var paused = await WhitespaceMcpTools.StepAsync(
            PrintA, format: "stl", steps: 1);
        var badFormat = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!, format: "bogus");
        await Assert.That(badFormat.Status).IsEqualTo("invalid_request");

        var tooLongState = await WhitespaceMcpTools.StateAsync(
            new string('1', WhitespaceMcpTools.MaxStateTokenLength + 1));
        await Assert.That(tooLongState.Status).IsEqualTo("invalid_request");
        await Assert.That(tooLongState.Error).Contains("state must be");

        var tooLongSource = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!,
            source: new string('S', WhitespaceMcpTools.MaxSourceLength + 1),
            format: "stl");
        await Assert.That(tooLongSource.Status).IsEqualTo("invalid_request");
        await Assert.That(tooLongSource.Error).Contains("source must be");

        var unparsable = await WhitespaceMcpTools.StateAsync(
            paused.StateToken!, source: "SS", format: "stl");
        await Assert.That(unparsable.Status).IsEqualTo("parse_error");
        await Assert.That(unparsable.State).IsNull();
    }
}
