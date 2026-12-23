using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Esolang.Whitespace.Processor.Tests;

// State JSON -> token (TrySetState), the reverse of TryGetState:
// structural validation with warning codes, hash-only and
// completed-state refusal, and decode round-trip confirmation.
public sealed class WhitespaceStateJsonEncodeTests
{
    // push 1; push 2; end — three instructions.
    static readonly string Program = Ws.Push(1) + Ws.Push(2) + Ws.End;

    static string Doc(string x = "{}", string extra = "")
        => $"{{\"v\":1,\"lg\":4,\"sr\":\"{Program}\"{extra},\"x\":{x}}}";

    static async Task AssertRefused(
        string json, params WhitespaceStateJsonWarningCode[] codes)
    {
        await Assert.That(WhitespaceStateJson.TrySetState(
            json, out var token, out var warnings)).IsFalse();
        await Assert.That(token).IsNull();
        foreach (var code in codes)
            await Assert.That(warnings.Select(w => w.Code)).Contains(code);
        await Assert.That(warnings.All(w => w.Message.Length > 0)).IsTrue();
    }

    static async Task<string> AssertEncoded(string json)
    {
        await Assert.That(WhitespaceStateJson.TrySetState(
            json, out var token, out var warnings)).IsTrue();
        await Assert.That(warnings).IsEmpty();
        await Assert.That(token).IsNotNull();
        return token!;
    }

    [Test]
    public async Task RoundTrip_PausedToken()
    {
        var program = Ws.Push(10) + Ws.Push(-42) + Ws.Store
            + Ws.Push(12345678901234567890UL) + Ws.Call("S") + Ws.End
            + Ws.Mark("S") + Ws.Push(7) + Ws.Return;
        var context = new WhitespaceContext(Ws.Program(program)) { MaxSteps = 5 };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        WhitespaceStateToken.TryIssue(
            context, inputConsumed: 3, inputClosed: true,
            includeSource: true, out var original, out _);

        await Assert.That(WhitespaceStateJson.TryGetState(
            original!, null, out var document, out var getWarnings)).IsTrue();
        await Assert.That(getWarnings).IsEmpty();
        var json = WhitespaceStateJson.Serialize(document!);

        var reissued = await AssertEncoded(json);
        await Assert.That(WhitespaceStateJson.TryGetState(
            reissued, null, out var roundTripped, out _)).IsTrue();
        // The document survives token -> JSON -> token -> JSON
        // exactly, li included.
        await Assert.That(WhitespaceStateJson.Serialize(roundTripped!))
            .IsEqualTo(json);

        // The document-record overload accepts the same state.
        await Assert.That(WhitespaceStateJson.TrySetState(
            document!, out var fromRecord, out var recordWarnings)).IsTrue();
        await Assert.That(recordWarnings).IsEmpty();
        await Assert.That(WhitespaceStateJson.TryGetState(
            fromRecord!, null, out var recordRoundTripped, out _)).IsTrue();
        await Assert.That(WhitespaceStateJson.Serialize(recordRoundTripped!))
            .IsEqualTo(json);
    }

    [Test]
    public async Task EditedDocument_ResumesAndExecutes()
    {
        // push 65; output-char; end, edited to sit at output-char
        // with 65 already on the stack.
        var source = Ws.Push(65) + Ws.OutChar + Ws.End;
        var json = $"{{\"v\":1,\"lg\":4,\"sr\":\"{source}\",\"st\":1,"
            + "\"x\":{\"pc\":1,\"s\":[\"65\"],\"li\":0}}";
        var token = await AssertEncoded(json);
        await Assert.That(WhitespaceStateToken.TryDecode(
            token, null, out var snapshot, out _)).IsTrue();
        var resumed = new WhitespaceContext(
            snapshot!.Program, null, snapshot.ResumeState);
        var (output, _, _) = await Ws.RunContextAsync(resumed);
        await Assert.That(output).IsEqualTo("A");
    }

    [Test]
    public async Task DefaultsAndExplicitDefaults_Accepted()
    {
        await AssertEncoded(Doc());
        await AssertEncoded(Doc(
            "{\"pc\":0,\"s\":[],\"h\":[],\"cs\":[]}",
            ",\"st\":0,\"ic\":0,\"cl\":false"));
        // Cumulative counts at the token limit are accepted.
        await AssertEncoded(Doc(
            "{}", ",\"st\":1000000000000,\"ic\":1000000000000,\"cl\":true"));
        // A return address at the very end of the program and an
        // unsorted heap are both legitimate states.
        var token = await AssertEncoded(Doc(
            "{\"pc\":2,\"h\":[[\"5\",\"1\"],[\"-3\",\"2\"]],\"cs\":[3],\"li\":2}"));
        await Assert.That(WhitespaceStateJson.TryGetState(
            token, null, out var document, out _)).IsTrue();
        await Assert.That(document!.State.Heap!.Select(pair => pair[0]))
            .IsEquivalentTo(["-3", "5"]);
        await Assert.That(document.State.CallStack).IsEquivalentTo([3]);
    }

    [Test]
    public async Task HashOnlyAndCompleted_Refused()
    {
        await AssertRefused(
            "{\"v\":1,\"lg\":4,\"sh\":\"0123456789abcdef0123456789abcdef\",\"x\":{}}",
            WhitespaceStateJsonWarningCode.HashOnlySource);
        await AssertRefused(
            $"{{\"v\":1,\"lg\":4,\"sr\":\"{Program}\",\"sh\":\"00\",\"x\":{{}}}}",
            WhitespaceStateJsonWarningCode.ConflictingSource);
        await AssertRefused(
            "{\"v\":1,\"lg\":4,\"x\":{}}",
            WhitespaceStateJsonWarningCode.MissingKey);
        // pc at the end (explicitly, and by absence in an empty
        // program) is a completed state.
        await AssertRefused(
            Doc("{\"pc\":3}"),
            WhitespaceStateJsonWarningCode.CompletedState);
        await AssertRefused(
            "{\"v\":1,\"lg\":4,\"sr\":\"\",\"x\":{}}",
            WhitespaceStateJsonWarningCode.CompletedState);
    }

    [Test]
    public async Task StructuralProblems_ReportedWithCodes()
    {
        var cases = new (string Json, WhitespaceStateJsonWarningCode Code)[]
        {
            ("not json", WhitespaceStateJsonWarningCode.InvalidJson),
            ("[]", WhitespaceStateJsonWarningCode.InvalidJson),
            ("{\"v\":1,\"v\":1,\"lg\":4,\"sr\":\"" + Program + "\",\"x\":{}}",
                WhitespaceStateJsonWarningCode.InvalidJson),
            (Doc("{\"pc\":1,\"pc\":1}"),
                WhitespaceStateJsonWarningCode.InvalidJson),
            (Doc("{}", ",\"zz\":1"),
                WhitespaceStateJsonWarningCode.UnknownKey),
            (Doc("{\"zz\":1}"),
                WhitespaceStateJsonWarningCode.UnknownKey),
            ("{\"lg\":4,\"sr\":\"" + Program + "\",\"x\":{}}",
                WhitespaceStateJsonWarningCode.MissingKey),
            ("{\"v\":1,\"sr\":\"" + Program + "\",\"x\":{}}",
                WhitespaceStateJsonWarningCode.MissingKey),
            ("{\"v\":1,\"lg\":4,\"sr\":\"" + Program + "\"}",
                WhitespaceStateJsonWarningCode.MissingKey),
            (Doc().Replace("\"v\":1", "\"v\":2"),
                WhitespaceStateJsonWarningCode.UnsupportedVersion),
            (Doc().Replace("\"v\":1", "\"v\":\"1\""),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc().Replace("\"lg\":4", "\"lg\":3"),
                WhitespaceStateJsonWarningCode.LanguageMismatch),
            (Doc().Replace("\"lg\":4", "\"lg\":\"4\""),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc().Replace($"\"sr\":\"{Program}\"", "\"sr\":123"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc().Replace($"\"sr\":\"{Program}\"", "\"sr\":\"SS\""),
                WhitespaceStateJsonWarningCode.InvalidSource),
            (Doc().Replace($"\"sr\":\"{Program}\"", $"\"sr\":\"{Program}X\""),
                WhitespaceStateJsonWarningCode.NonCanonicalSource),
            (Doc("{}", ",\"st\":-1"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{}", ",\"st\":1000000000001"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{}", ",\"ic\":1.5"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{}", ",\"cl\":\"yes\""),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("[]"), WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("null"), WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"pc\":-1}"),
                WhitespaceStateJsonWarningCode.AddressOutOfRange),
            (Doc("{\"pc\":99}"),
                WhitespaceStateJsonWarningCode.AddressOutOfRange),
            (Doc("{\"pc\":\"1\"}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"s\":\"1\"}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"s\":[1]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"01\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"-0\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"+1\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"-\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\" 1\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"h\":{}}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"h\":[[\"1\"]]}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"h\":[[\"1\",\"2\",\"3\"]]}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"h\":[[1,\"2\"]]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"h\":[[\"1\",\"2\"],[\"1\",\"3\"]]}"),
                WhitespaceStateJsonWarningCode.DuplicateHeapAddress),
            (Doc("{\"cs\":\"x\"}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"cs\":[-1]}"),
                WhitespaceStateJsonWarningCode.AddressOutOfRange),
            (Doc("{\"cs\":[99]}"),
                WhitespaceStateJsonWarningCode.AddressOutOfRange),
            (Doc("{\"cs\":[\"1\"]}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"li\":-1}"),
                WhitespaceStateJsonWarningCode.AddressOutOfRange),
            (Doc("{\"li\":3}"),
                WhitespaceStateJsonWarningCode.AddressOutOfRange),
            (Doc("{\"li\":null}"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{\"s\":[\"-01\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"00\"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"s\":[\"1 \"]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{\"h\":[[\"1\",\"bad\"]]}"),
                WhitespaceStateJsonWarningCode.InvalidNumber),
            (Doc("{}", ",\"ic\":-1"),
                WhitespaceStateJsonWarningCode.InvalidValue),
            (Doc("{}", ",\"ic\":1000000000001"),
                WhitespaceStateJsonWarningCode.InvalidValue),
        };
        foreach (var (json, code) in cases)
            await AssertRefused(json, code);

        // An over-long embedded source and an over-long decimal
        // string are refused before parsing/conversion.
        await AssertRefused(
            $"{{\"v\":1,\"lg\":4,\"sr\":\"{new string('S', WhitespaceStateToken.MaxSourceLength + 1)}\",\"x\":{{}}}}",
            WhitespaceStateJsonWarningCode.InvalidSource);
        await AssertRefused(
            Doc($"{{\"s\":[\"1{new string('0', 400_000)}\"]}}"),
            WhitespaceStateJsonWarningCode.InvalidNumber);
        await AssertRefused(
            new string(' ', 64 * 1024 * 1024 + 1),
            WhitespaceStateJsonWarningCode.InvalidJson);
    }

    [Test]
    public async Task MultipleProblems_CollectedTogether()
    {
        await Assert.That(WhitespaceStateJson.TrySetState(
            "{\"v\":2,\"lg\":3,\"zz\":1,\"x\":{\"pc\":99,\"s\":[\"01\"]}}",
            out _, out var warnings)).IsFalse();
        var codes = warnings.Select(w => w.Code).ToArray();
        await Assert.That(codes).Contains(
            WhitespaceStateJsonWarningCode.UnsupportedVersion);
        await Assert.That(codes).Contains(
            WhitespaceStateJsonWarningCode.LanguageMismatch);
        await Assert.That(codes).Contains(
            WhitespaceStateJsonWarningCode.UnknownKey);
        await Assert.That(codes).Contains(
            WhitespaceStateJsonWarningCode.MissingKey);
        await Assert.That(codes).Contains(
            WhitespaceStateJsonWarningCode.InvalidNumber);
        // pc cannot be range-checked without a program, but 99 is
        // inside the int range, so no address warning is invented.
        await Assert.That(codes).DoesNotContain(
            WhitespaceStateJsonWarningCode.AddressOutOfRange);
    }

    [Test]
    public async Task DocumentRecord_InvalidStatesRefused()
    {
        var machine = new WhitespaceStateJsonMachineState();
        await Assert.That(WhitespaceStateJson.TrySetState(
            new WhitespaceStateJsonDocument(
                1, 4, machine, SourceHash: "0123456789abcdef"),
            out var token, out var warnings)).IsFalse();
        await Assert.That(token).IsNull();
        await Assert.That(warnings.Select(w => w.Code)).Contains(
            WhitespaceStateJsonWarningCode.HashOnlySource);

        await Assert.That(WhitespaceStateJson.TrySetState(
            new WhitespaceStateJsonDocument(1, 4, null!, Source: Program),
            out _, out warnings)).IsFalse();
        await Assert.That(warnings.Select(w => w.Code)).Contains(
            WhitespaceStateJsonWarningCode.InvalidValue);

        await Assert.That(WhitespaceStateJson.TrySetState(
            new WhitespaceStateJsonDocument(
                1, 4,
                new WhitespaceStateJsonMachineState(
                    Heap: [["1", "2"], ["1", "3"]]),
                Source: Program),
            out _, out warnings)).IsFalse();
        await Assert.That(warnings.Select(w => w.Code)).Contains(
            WhitespaceStateJsonWarningCode.DuplicateHeapAddress);
    }

    [Test]
    public async Task TryGetState_FailureIsOneWarning()
    {
        await Assert.That(WhitespaceStateJson.TryGetState(
            "!!!", null, out var document, out var warnings)).IsFalse();
        await Assert.That(document).IsNull();
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0].Code).IsEqualTo(
            WhitespaceStateJsonWarningCode.InvalidToken);
        await Assert.That(warnings[0].Message).Contains("malformed");
    }

    [Test]
    public async Task OversizedState_TokenTooLarge()
    {
        // Thousands of incompressible 200-digit stack values: the
        // state is structurally valid but cannot fit in a token.
        var random = new Random(42);
        var builder = new StringBuilder();
        builder.Append("{\"v\":1,\"lg\":4,\"sr\":\"").Append(Program)
            .Append("\",\"x\":{\"s\":[");
        for (var i = 0; i < 4000; i++)
        {
            if (i > 0)
                builder.Append(',');
            builder.Append('"').Append((char)('1' + random.Next(9)));
            for (var digit = 0; digit < 199; digit++)
                builder.Append((char)('0' + random.Next(10)));
            builder.Append('"');
        }
        builder.Append("]}}");
        await AssertRefused(
            builder.ToString(),
            WhitespaceStateJsonWarningCode.TokenTooLarge);
    }

    // The round-trip refusal can only trigger if issuing itself
    // is broken; the internal issuer seam stands in for that.
    [Test]
    public async Task IssuerFailures_Reported()
    {
        static bool NoRoomIssuer(
            WhitespaceContext context, long inputConsumed, bool inputClosed,
            [NotNullWhen(true)] out string? token, out string? reason,
            CancellationToken ct)
        {
            token = null;
            reason = "no room";
            return false;
        }
        await Assert.That(WhitespaceStateJson.TrySetStateCore(
            Doc(), NoRoomIssuer,
            out var refused, out var warnings, default)).IsFalse();
        await Assert.That(refused).IsNull();
        await Assert.That(warnings[0].Code).IsEqualTo(
            WhitespaceStateJsonWarningCode.TokenTooLarge);
        await Assert.That(warnings[0].Message).IsEqualTo("no room");

        static bool NoReasonIssuer(
            WhitespaceContext context, long inputConsumed, bool inputClosed,
            [NotNullWhen(true)] out string? token, out string? reason,
            CancellationToken ct)
        {
            token = null;
            reason = null;
            return false;
        }
        await Assert.That(WhitespaceStateJson.TrySetStateCore(
            Doc(), NoReasonIssuer,
            out _, out warnings, default)).IsFalse();
        await Assert.That(warnings[0].Message).Contains("does not fit");

        // A token for a different state decodes fine but does not
        // match the validated document.
        var other = new WhitespaceContext(Ws.Program(Ws.Push(9) + Ws.End));
        WhitespaceStateToken.TryIssue(
            other, 0, false, true, out var otherToken, out _);
        bool OtherIssuer(
            WhitespaceContext context, long inputConsumed, bool inputClosed,
            [NotNullWhen(true)] out string? token, out string? reason,
            CancellationToken ct)
        {
            token = otherToken!;
            reason = null;
            return true;
        }
        await Assert.That(WhitespaceStateJson.TrySetStateCore(
            Doc(), OtherIssuer,
            out refused, out warnings, default)).IsFalse();
        await Assert.That(refused).IsNull();
        await Assert.That(warnings[0].Code).IsEqualTo(
            WhitespaceStateJsonWarningCode.RoundTripMismatch);
        await Assert.That(warnings[0].Message).Contains("does not carry");

        // A token that does not decode at all.
        static bool GarbageIssuer(
            WhitespaceContext context, long inputConsumed, bool inputClosed,
            [NotNullWhen(true)] out string? token, out string? reason,
            CancellationToken ct)
        {
            token = "!!!";
            reason = null;
            return true;
        }
        await Assert.That(WhitespaceStateJson.TrySetStateCore(
            Doc(), GarbageIssuer,
            out _, out warnings, default)).IsFalse();
        await Assert.That(warnings[0].Code).IsEqualTo(
            WhitespaceStateJsonWarningCode.RoundTripMismatch);
        await Assert.That(warnings[0].Message).Contains("did not decode back");
    }

    [Test]
    public async Task ArgumentAndCancellationGuards()
    {
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateJson.TrySetState((string)null!, out _, out _));
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateJson.TrySetState(
                (WhitespaceStateJsonDocument)null!, out _, out _));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            WhitespaceStateJson.TrySetState(
                Doc(), out _, out _, cts.Token));
        await Task.CompletedTask;
    }

    [Test]
    public async Task NonCanonicalSource_NoSpuriousAddressWarnings()
    {
        // Raw whitespace in sr parses (as comments) to an empty
        // program, but address checks must not run against it:
        // the only problem reported is the non-canonical source.
        await Assert.That(WhitespaceStateJson.TrySetState(
            "{\"v\":1,\"lg\":4,\"sr\":\"   \\t\\n\\n\\n\",\"x\":{}}",
            out _, out var warnings)).IsFalse();
        await Assert.That(warnings.Count).IsEqualTo(1);
        await Assert.That(warnings[0].Code).IsEqualTo(
            WhitespaceStateJsonWarningCode.NonCanonicalSource);
    }

    [Test]
    public async Task TryGetState_ConvenienceAndVerification()
    {
        var context = new WhitespaceContext(Ws.Program(Program));
        WhitespaceStateToken.TryIssue(
            context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateJson.TryGetState(
            token!, out var document, out var warnings)).IsTrue();
        await Assert.That(warnings).IsEmpty();
        await Assert.That(document!.Source).IsEqualTo(Program);

        await Assert.That(WhitespaceStateJson.TryGetState(
            token!, Program, out _, out warnings)).IsTrue();
        await Assert.That(WhitespaceStateJson.TryGetState(
            token!, Ws.Push(9) + Ws.End, out var failed, out warnings))
            .IsFalse();
        await Assert.That(failed).IsNull();
        await Assert.That(warnings[0].Code).IsEqualTo(
            WhitespaceStateJsonWarningCode.InvalidToken);

        // Hash-only tokens decode through TryGetState too.
        WhitespaceStateToken.TryIssue(
            context, 0, false, false, out var hashOnly, out _);
        await Assert.That(WhitespaceStateJson.TryGetState(
            hashOnly!, out var hashDocument, out _)).IsTrue();
        await Assert.That(hashDocument!.Source).IsNull();
        await Assert.That(hashDocument!.SourceHash).IsNotNull();

        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateJson.TryGetState(null!, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WhitespaceStateJson.TryGetState(
                token!, null, out _, out _, maxSourceLength: -1));
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        Assert.Throws<OperationCanceledException>(() =>
            WhitespaceStateJson.TrySetState(
                new WhitespaceStateJsonDocument(
                    1, 4, new WhitespaceStateJsonMachineState(),
                    Source: Program),
                out _, out _, cts.Token));
    }

    [Test]
    public async Task DocumentRecord_CompletedRefused()
    {
        await Assert.That(WhitespaceStateJson.TrySetState(
            new WhitespaceStateJsonDocument(
                1, 4,
                new WhitespaceStateJsonMachineState(ProgramCounter: 3),
                Source: Program),
            out var token, out var warnings)).IsFalse();
        await Assert.That(token).IsNull();
        await Assert.That(warnings.Select(w => w.Code)).Contains(
            WhitespaceStateJsonWarningCode.CompletedState);
    }
}
