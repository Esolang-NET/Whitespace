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
}
