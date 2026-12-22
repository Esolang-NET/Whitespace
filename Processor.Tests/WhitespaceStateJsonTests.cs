using System.Numerics;
using System.Text.Json;
using Esolang.Processor;

namespace Esolang.Whitespace.Processor.Tests;

// Read-only state token JSON: short keys, omitted null/false/zero/
// empty defaults, BigInteger decimal strings, canonical S/T/L
// embedded source with no syntax/alphabet field, and hash-only
// tokens decoding without a supplied source.
public sealed class WhitespaceStateJsonTests
{
    static async Task<(WhitespaceContext Context, string Token)> PausedTokenAsync(
        bool includeSource = true,
        long inputConsumed = 3,
        bool inputClosed = false)
    {
        var program = Ws.Push(10) + Ws.Push(-42) + Ws.Store
            + Ws.Push(12345678901234567890UL) + Ws.Call("S") + Ws.End
            + Ws.Mark("S") + Ws.Push(7) + Ws.Return;
        var context = new WhitespaceContext(Ws.Program(program)) { MaxSteps = 5 };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        WhitespaceStateToken.TryIssue(
            context, inputConsumed, inputClosed, includeSource,
            out var token, out _);
        return (context, token!);
    }

    [Test]
    public async Task EmbeddedSource_FullDocument()
    {
        var (context, token) = await PausedTokenAsync();
        await Assert.That(WhitespaceStateJson.TryDecode(
            token, null, out var document, out var error)).IsTrue();
        await Assert.That(error).IsEqualTo(string.Empty);
        await Assert.That(document!.FormatVersion).IsEqualTo(1);
        await Assert.That(document.Language).IsEqualTo(4);
        await Assert.That(document.Source)
            .IsEqualTo(context.Program.CanonicalSource);
        await Assert.That(document.SourceHash).IsNull();
        await Assert.That(document.Steps).IsEqualTo(5);
        await Assert.That(document.InputConsumed).IsEqualTo(3);
        await Assert.That(document.InputClosed).IsFalse();
        await Assert.That(document.State.ProgramCounter).IsEqualTo(6);
        await Assert.That(document.State.Stack)
            .IsEquivalentTo(["12345678901234567890"]);
        await Assert.That(document.State.Heap).IsNotNull();
        await Assert.That(document.State.Heap![0])
            .IsEquivalentTo(["10", "-42"]);
        await Assert.That(document.State.CallStack).Count().IsEqualTo(1);
        await Assert.That(document.State.LastInstructionIndex).IsEqualTo(4);

        var json = WhitespaceStateJson.Serialize(document);
        using var parsed = JsonDocument.Parse(json);
        var root = parsed.RootElement;
        // Short keys only, in envelope order; cl (false) omitted,
        // no sy/cu: the embedded source is always canonical S/T/L.
        await Assert.That(root.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["v", "lg", "sr", "st", "ic", "x"]);
        await Assert.That(root.GetProperty("v").GetInt32()).IsEqualTo(1);
        await Assert.That(root.GetProperty("lg").GetInt32()).IsEqualTo(4);
        await Assert.That(root.GetProperty("sr").GetString())
            .IsEqualTo(context.Program.CanonicalSource);
        var x = root.GetProperty("x");
        await Assert.That(x.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["pc", "s", "h", "cs", "li"]);
        await Assert.That(x.GetProperty("s")[0].GetString())
            .IsEqualTo("12345678901234567890");
        await Assert.That(x.GetProperty("h")[0][0].GetString()).IsEqualTo("10");
        await Assert.That(x.GetProperty("h")[0][1].GetString()).IsEqualTo("-42");
        await Assert.That(json).DoesNotContain(" ");
    }

    [Test]
    public async Task InitialState_DefaultsOmitted()
    {
        var context = new WhitespaceContext(Ws.Program(Ws.Push(1) + Ws.End));
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token!, null, out var document, out _)).IsTrue();
        var json = WhitespaceStateJson.Serialize(document!);
        // st/ic/cl and every x field are at their default and omitted;
        // x itself stays as an empty object.
        await Assert.That(json).IsEqualTo(
            $"{{\"v\":1,\"lg\":4,\"sr\":\"{context.Program.CanonicalSource}\",\"x\":{{}}}}");
    }

    [Test]
    public async Task HashOnly_DecodesWithoutSource_AndVerifiedSourceNotEchoed()
    {
        var (context, token) = await PausedTokenAsync(
            includeSource: false, inputConsumed: 0, inputClosed: true);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token, null, out var document, out _)).IsTrue();
        await Assert.That(document!.Source).IsNull();
        await Assert.That(document.SourceHash).IsEqualTo(
            Convert.ToHexStringLower(
                WhitespaceStateToken.ComputeSourceHash(
                    context.Program.CanonicalSource)));
        await Assert.That(document.InputClosed).IsTrue();
        var json = WhitespaceStateJson.Serialize(document);
        using var parsed = JsonDocument.Parse(json);
        await Assert.That(parsed.RootElement.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["v", "lg", "sh", "st", "cl", "x"]);

        // A matching supplied source verifies but is not echoed:
        // the document still shows sh, not sr.
        await Assert.That(WhitespaceStateJson.TryDecode(
            token, context.Program.CanonicalSource, out var verified, out _))
            .IsTrue();
        await Assert.That(verified!.Source).IsNull();
        await Assert.That(verified.SourceHash).IsEqualTo(document.SourceHash);

        await Assert.That(WhitespaceStateJson.TryDecode(
            token, Ws.Push(1), out var failed, out var error)).IsFalse();
        await Assert.That(failed).IsNull();
        await Assert.That(error).Contains("hash");
    }

    [Test]
    public async Task LastInstructionIndexZero_IsWritten()
    {
        var context = new WhitespaceContext(Ws.Program(Ws.Push(0) + Ws.End))
        {
            MaxSteps = 1,
        };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token!, null, out var document, out _)).IsTrue();
        await Assert.That(document!.State.LastInstructionIndex).IsEqualTo(0);
        // Stack holds a real "0" string; li:0 is written, ic/cl omitted.
        var json = WhitespaceStateJson.Serialize(document);
        await Assert.That(json).Contains("\"s\":[\"0\"]");
        await Assert.That(json).Contains("\"li\":0");
        await Assert.That(json).DoesNotContain("\"ic\"");
        await Assert.That(json).DoesNotContain("\"cl\"");
    }

    [Test]
    public async Task HeapOrdering_AndBigIntegers()
    {
        var big = BigInteger.Parse("-987654321098765432109876543210");
        var program = Ws.Push(100) + Ws.Push(big) + Ws.Store
            + Ws.Push(-5) + Ws.Push(1) + Ws.Store + Ws.End;
        var context = new WhitespaceContext(Ws.Program(program)) { MaxSteps = 6 };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token!, null, out var document, out _)).IsTrue();
        await Assert.That(document!.State.Heap).IsNotNull();
        await Assert.That(document.State.Heap!.Select(pair => pair[0]))
            .IsEquivalentTo(["-5", "100"]);
        await Assert.That(document.State.Heap![1][1])
            .IsEqualTo("-987654321098765432109876543210");
        await Assert.That(document.State.Stack).IsNull();
        await Assert.That(document.State.CallStack).IsNull();
    }

    [Test]
    public async Task Errors_MirrorTokenDecode()
    {
        var (_, token) = await PausedTokenAsync();
        await Assert.That(WhitespaceStateJson.TryDecode(
            "!!!", null, out var document, out var error)).IsFalse();
        await Assert.That(document).IsNull();
        await Assert.That(error).Contains("malformed");

        await Assert.That(WhitespaceStateJson.TryDecode(
            token, Ws.Push(1), out _, out error)).IsFalse();
        await Assert.That(error).Contains("does not match");

        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateJson.TryDecode(null!, null, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WhitespaceStateJson.TryDecode(token, null, out _, out _,
                maxSourceLength: -1));
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateJson.Serialize(null!));
    }

    // Crafted hash-only payloads: without a supplied source the
    // address bounds fall back to the int range, so a program
    // counter no real program could have is shown as-is, while
    // values beyond the int range are still rejected. With a
    // supplied source the program-bound checks apply again.
    static string CraftHashOnly(
        ulong programCounter, long lastInstructionIndex,
        ulong callAddress = 0, bool withCall = false)
    {
        var writer = new StateTokenPayloadWriter();
        writer.WriteRawBytes(
            WhitespaceStateToken.ComputeSourceHash("SSSTLLLL"));
        writer.WriteUnsigned(programCounter);
        writer.WriteUnsigned(0);
        writer.WriteUnsigned(0);
        writer.WriteUnsigned(0);
        writer.WriteSigned(lastInstructionIndex);
        writer.WriteUnsigned(0);
        writer.WriteUnsigned(0);
        writer.WriteUnsigned(withCall ? 1UL : 0UL);
        if (withCall)
            writer.WriteUnsigned(callAddress);
        return StateTokenFormat.Encode(
            StateTokenLanguage.Whitespace, false, writer.WrittenSpan);
    }

    [Test]
    public async Task HashOnly_WithoutSource_IntRangeBounds()
    {
        var token = CraftHashOnly(
            programCounter: 999_999, lastInstructionIndex: 888_888,
            callAddress: 777_777, withCall: true);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token, null, out var document, out _)).IsTrue();
        await Assert.That(document!.State.ProgramCounter).IsEqualTo(999_999);
        await Assert.That(document.State.LastInstructionIndex)
            .IsEqualTo(888_888);
        await Assert.That(document.State.CallStack)
            .IsEquivalentTo([777_777]);

        // The same token with its source supplied is rejected by
        // the program-bound checks (two instructions).
        await Assert.That(WhitespaceStateJson.TryDecode(
            token, "SSSTLLLL", out _, out var error)).IsFalse();
        await Assert.That(error).Contains("malformed");

        foreach (var bad in new[]
        {
            CraftHashOnly((ulong)int.MaxValue + 1, -1),
            CraftHashOnly(0, (long)int.MaxValue + 1),
            CraftHashOnly(0, int.MaxValue),
            CraftHashOnly(0, -1, (ulong)int.MaxValue + 1, withCall: true),
            CraftHashOnly(0, -2),
        })
        {
            await Assert.That(WhitespaceStateJson.TryDecode(
                bad, null, out var failed, out error)).IsFalse();
            await Assert.That(failed).IsNull();
            await Assert.That(error).Contains("malformed");
        }
    }

    [Test]
    public async Task EmptyProgram_SourceWrittenAsEmptyString()
    {
        var context = new WhitespaceContext(Ws.Program(string.Empty));
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token!, null, out var document, out _)).IsTrue();
        await Assert.That(document!.Source).IsEqualTo(string.Empty);
        await Assert.That(WhitespaceStateJson.Serialize(document))
            .IsEqualTo("{\"v\":1,\"lg\":4,\"sr\":\"\",\"x\":{}}");

        WhitespaceStateToken.TryIssue(context, 0, false, false, out var hashOnly, out _);
        await Assert.That(WhitespaceStateJson.TryDecode(
            hashOnly!, null, out var hashDocument, out _)).IsTrue();
        await Assert.That(hashDocument!.Source).IsNull();
        await Assert.That(hashDocument.SourceHash).IsNotNull();
    }

    [Test]
    public async Task StackAndCallStack_BottomFirstOrder()
    {
        // push 1; push 2; push 3; call S; end; S: call T; return;
        // T: push 4; return. Paused inside T: stack [1,2,3],
        // call stack [return-to-end, return-to-S] bottom first.
        var program = Ws.Push(1) + Ws.Push(2) + Ws.Push(3)
            + Ws.Call("S") + Ws.End
            + Ws.Mark("S") + Ws.Call("T") + Ws.Return
            + Ws.Mark("T") + Ws.Push(4) + Ws.Return;
        var context = new WhitespaceContext(Ws.Program(program))
        {
            MaxSteps = 7,
        };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateJson.TryDecode(
            token!, null, out var document, out _)).IsTrue();
        await Assert.That(document!.State.Stack)
            .IsEquivalentTo(["1", "2", "3"]);
        await Assert.That(document.State.CallStack!.Count).IsEqualTo(2);
        await Assert.That(document.State.CallStack[0])
            .IsLessThan(document.State.CallStack[1]);
        var json = WhitespaceStateJson.Serialize(document);
        await Assert.That(json).Contains("\"s\":[\"1\",\"2\",\"3\"]");
    }
}
