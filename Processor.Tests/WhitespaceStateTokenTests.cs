using System.Buffers.Binary;
using System.Numerics;
using Esolang.Processor;

namespace Esolang.Whitespace.Processor.Tests;

public sealed class WhitespaceStateTokenTests
{
    static async Task<WhitespaceContext> PausedContextAsync()
    {
        var program = Ws.Push(10) + Ws.Push(-42) + Ws.Store
            + Ws.Push(12345678901234567890UL) + Ws.Call("S") + Ws.End
            + Ws.Mark("S") + Ws.Push(7) + Ws.Return;
        var context = new WhitespaceContext(Ws.Program(program)) { MaxSteps = 5 };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        return context;
    }

    [Test]
    public async Task RoundTrip_EmbeddedSource()
    {
        var context = await PausedContextAsync();
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, inputConsumed: 3, inputClosed: false, includeSource: true,
            out var token, out var reason)).IsTrue();
        await Assert.That(reason).IsNull();
        await Assert.That(token).IsNotNull();

        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, null, out var snapshot, out var error)).IsTrue();
        await Assert.That(error).IsEqualTo(string.Empty);
        await Assert.That(snapshot!.SourceEmbedded).IsTrue();
        await Assert.That(snapshot.Source).IsEqualTo(context.Program.CanonicalSource);
        await Assert.That(snapshot.InputConsumed).IsEqualTo(3);
        await Assert.That(snapshot.InputClosed).IsFalse();
        await Assert.That(snapshot.ResumeState.Steps).IsEqualTo(5);
        await Assert.That(snapshot.ResumeState.Stack)
            .IsEquivalentTo([(BigInteger)12345678901234567890UL]);
        await Assert.That(snapshot.ResumeState.Heap[10]).IsEqualTo((BigInteger)(-42));
        await Assert.That(snapshot.ResumeState.CallStack).Count().IsEqualTo(1);
        await Assert.That(snapshot.LastStep!.Command).IsEqualTo("call");

        // Resume to completion.
        var resumed = new WhitespaceContext(snapshot.Program, initialState: snapshot.ResumeState);
        await Ws.RunContextAsync(resumed);
        await Assert.That(resumed.IsCompleted).IsTrue();
        await Assert.That(resumed.CaptureState().Stack)
            .IsEquivalentTo([(BigInteger)12345678901234567890UL, (BigInteger)7]);
    }

    [Test]
    public async Task RoundTrip_HashOnly_RequiresMatchingSource()
    {
        var context = await PausedContextAsync();
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, 0, inputClosed: true, includeSource: false,
            out var token, out _)).IsTrue();

        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, null, out _, out var error)).IsFalse();
        await Assert.That(error).Contains("does not embed");

        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, Ws.Push(1), out _, out error)).IsFalse();
        await Assert.That(error).Contains("hash");

        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, context.Program.CanonicalSource, out var snapshot, out _)).IsTrue();
        await Assert.That(snapshot!.SourceEmbedded).IsFalse();
        await Assert.That(snapshot.InputClosed).IsTrue();
    }

    [Test]
    public async Task Decode_EmbeddedWithMismatchedSuppliedSource_Fails()
    {
        var context = await PausedContextAsync();
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, Ws.Push(1), out _, out var error)).IsFalse();
        await Assert.That(error).Contains("does not match");
        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, context.Program.CanonicalSource, out _, out _)).IsTrue();
    }

    [Test]
    public async Task Decode_Garbage_Fails()
    {
        foreach (var bad in new[] { "", "!!!", "abc", new string('1', 2000) })
        {
            await Assert.That(WhitespaceStateToken.TryDecode(
                bad, null, out var snapshot, out var error)).IsFalse();
            await Assert.That(snapshot).IsNull();
            await Assert.That(error).IsNotEmpty();
        }
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateToken.TryDecode(null!, null, out _, out _));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WhitespaceStateToken.TryDecode("x", null, out _, out _, maxSourceLength: -1));
    }

    [Test]
    public async Task Issue_ValidationAndGiveUpReasons()
    {
        var context = await PausedContextAsync();
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateToken.TryIssue(null!, 0, false, true, out _, out _));
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, -1, false, true, out var token, out var reason)).IsFalse();
        await Assert.That(token).IsNull();
        await Assert.That(reason).Contains("limit");
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, WhitespaceStateToken.MaxCumulativeCount + 1, false, true,
            out _, out reason)).IsFalse();

        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceStateToken.ComputeSourceHash(null!));
        await Assert.That(WhitespaceStateToken.ComputeSourceHash("SSSTL"))
            .Count().IsEqualTo(WhitespaceStateToken.SourceHashLength);
    }

    [Test]
    public async Task Issue_HugeSource_GivesUp()
    {
        var program = string.Concat(Enumerable.Repeat(Ws.Push(1) + Ws.Discard, 200_000));
        var context = new WhitespaceContext(Ws.Program(program));
        await Assert.That(context.Program.CanonicalSource.Length)
            .IsGreaterThan(WhitespaceStateToken.MaxSourceLength);
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, 0, false, true, out var token, out var reason)).IsFalse();
        await Assert.That(token).IsNull();
        await Assert.That(reason).Contains("Source length");
    }

    [Test]
    public async Task InitialStateToken_HasNoLastStep()
    {
        var context = new WhitespaceContext(Ws.Program(Ws.Push(1) + Ws.End));
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);
        WhitespaceStateToken.TryDecode(token!, null, out var snapshot, out _);
        await Assert.That(snapshot!.LastStep).IsNull();
        await Assert.That(snapshot.ResumeState.Steps).IsEqualTo(0);
    }

    // Crafted-token helpers. Tokens are built with the shared
    // Abstractions envelope/payload writer so each payload field can
    // be corrupted in isolation while the envelope stays valid;
    // decoding must reject every out-of-contract field rather than
    // resuming from a state no issuer could have produced.

    // push 1; end — two instructions, indices 0 and 1.
    const string CraftedSource = "SSSTLLLL";

    static string CraftToken(
        Action<StateTokenPayloadWriter> writePayload,
        bool includeSource = true,
        StateTokenLanguage language = StateTokenLanguage.Whitespace)
    {
        var writer = new StateTokenPayloadWriter();
        writePayload(writer);
        return StateTokenFormat.Encode(language, includeSource, writer.WrittenSpan);
    }

    static void WriteBody(
        StateTokenPayloadWriter writer,
        ulong programCounter = 0,
        ulong steps = 0,
        ulong inputConsumed = 0,
        ulong inputClosed = 0,
        long lastInstructionIndex = -1,
        Action<StateTokenPayloadWriter>? writeCollections = null)
    {
        writer.WriteUnsigned(programCounter);
        writer.WriteUnsigned(steps);
        writer.WriteUnsigned(inputConsumed);
        writer.WriteUnsigned(inputClosed);
        writer.WriteSigned(lastInstructionIndex);
        if (writeCollections is null)
        {
            writer.WriteUnsigned(0);
            writer.WriteUnsigned(0);
            writer.WriteUnsigned(0);
        }
        else
        {
            writeCollections(writer);
        }
    }

    static string CraftEmbedded(
        string source = CraftedSource,
        ulong programCounter = 0,
        ulong steps = 0,
        ulong inputConsumed = 0,
        ulong inputClosed = 0,
        long lastInstructionIndex = -1,
        Action<StateTokenPayloadWriter>? writeCollections = null)
        => CraftToken(writer =>
        {
            writer.WriteString(source.AsSpan());
            WriteBody(writer, programCounter, steps, inputConsumed,
                inputClosed, lastInstructionIndex, writeCollections);
        });

    static byte[] IntBytes(BigInteger value) => value.ToByteArray();

    static Action<StateTokenPayloadWriter> Collections(
        IReadOnlyList<byte[]>? stack = null,
        IReadOnlyList<(byte[] Address, byte[] Value)>? heap = null,
        IReadOnlyList<ulong>? callStack = null)
        => writer =>
        {
            writer.WriteUnsigned((ulong)(stack?.Count ?? 0));
            foreach (var value in stack ?? []) writer.WriteBytes(value);
            writer.WriteUnsigned((ulong)(heap?.Count ?? 0));
            foreach (var (address, value) in heap ?? [])
            {
                writer.WriteBytes(address);
                writer.WriteBytes(value);
            }
            writer.WriteUnsigned((ulong)(callStack?.Count ?? 0));
            foreach (var address in callStack ?? []) writer.WriteUnsigned(address);
        };

    static async Task AssertDecodeFailsAsync(
        string token,
        string? suppliedSource,
        string expectedError,
        int maxSourceLength = WhitespaceStateToken.MaxSourceLength)
    {
        await Assert.That(WhitespaceStateToken.TryDecode(
            token, suppliedSource, out var snapshot, out var error,
            maxSourceLength)).IsFalse();
        await Assert.That(snapshot).IsNull();
        await Assert.That(error).Contains(expectedError);
    }

    [Test]
    public async Task Decode_CraftedBoundaryValues_Succeed()
    {
        // Every field at its inclusive maximum: pc and return
        // addresses may equal the instruction count, cumulative
        // counts may equal the limit, heap addresses may be negative
        // as long as they strictly ascend.
        var token = CraftEmbedded(
            programCounter: 2,
            steps: (ulong)WhitespaceStateToken.MaxCumulativeCount,
            inputConsumed: (ulong)WhitespaceStateToken.MaxCumulativeCount,
            inputClosed: 1,
            lastInstructionIndex: 1,
            writeCollections: Collections(
                stack: [IntBytes(0), IntBytes(-1), IntBytes(12345678901234567890UL)],
                heap:
                [
                    (IntBytes(-5), IntBytes(7)),
                    (IntBytes(0), IntBytes(-8)),
                    (IntBytes(10), IntBytes(9)),
                ],
                callStack: [2UL, 0UL]));

        await Assert.That(WhitespaceStateToken.TryDecode(
            token, null, out var snapshot, out var error)).IsTrue();
        await Assert.That(error).IsEqualTo(string.Empty);
        await Assert.That(snapshot!.ResumeState.ProgramCounter).IsEqualTo(2);
        await Assert.That(snapshot.ResumeState.Steps)
            .IsEqualTo(WhitespaceStateToken.MaxCumulativeCount);
        await Assert.That(snapshot.InputConsumed)
            .IsEqualTo(WhitespaceStateToken.MaxCumulativeCount);
        await Assert.That(snapshot.InputClosed).IsTrue();
        await Assert.That(snapshot.ResumeState.Stack).IsEquivalentTo(
            [BigInteger.Zero, (BigInteger)(-1), (BigInteger)12345678901234567890UL]);
        await Assert.That(snapshot.ResumeState.Heap[-5]).IsEqualTo((BigInteger)7);
        await Assert.That(snapshot.ResumeState.Heap[0]).IsEqualTo((BigInteger)(-8));
        await Assert.That(snapshot.ResumeState.Heap[10]).IsEqualTo((BigInteger)9);
        await Assert.That(snapshot.ResumeState.CallStack).IsEquivalentTo([2, 0]);
        await Assert.That(snapshot.LastStep!.Command).IsEqualTo("end");
        await Assert.That(snapshot.LastStep.NextInstructionIndex).IsEqualTo(2);
        await Assert.That(snapshot.LastStep.StackDepth).IsEqualTo(3);

        // A pc at the instruction count resumes as already completed.
        var resumed = new WhitespaceContext(
            snapshot.Program, initialState: snapshot.ResumeState);
        var (output, _, _) = await Ws.RunContextAsync(resumed);
        await Assert.That(output).IsEqualTo(string.Empty);
        await Assert.That(resumed.IsCompleted).IsTrue();
    }

    [Test]
    public async Task Decode_OtherLanguageToken_Fails()
    {
        var token = CraftToken(
            writer =>
            {
                writer.WriteString(CraftedSource.AsSpan());
                WriteBody(writer);
            },
            language: StateTokenLanguage.Brainfuck);
        await AssertDecodeFailsAsync(token, null, "different language");
    }

    [Test]
    public async Task Decode_UnsupportedVersionToken_Fails()
    {
        // Rewrite the envelope version byte and repair the CRC so the
        // version check itself, not the checksum, rejects the token.
        foreach (var version in new[]
        {
            (byte)0, (byte)(StateTokenFormat.CurrentVersion + 1),
        })
        {
            var writer = new StateTokenPayloadWriter();
            writer.WriteString(CraftedSource.AsSpan());
            WriteBody(writer);
            var envelope = StateTokenFormat.EncodeEnvelope(
                StateTokenLanguage.Whitespace, true, writer.WrittenSpan);
            envelope[2] = version;
            var crc = StateTokenFormat.Crc32(envelope.AsSpan(0, envelope.Length - 4));
            BinaryPrimitives.WriteUInt32LittleEndian(
                envelope.AsSpan(envelope.Length - 4), crc);
            await AssertDecodeFailsAsync(
                StateTokenBase58.Encode(envelope.AsSpan()), null, "version is not supported");
        }
    }

    [Test]
    public async Task Decode_OversizedToken_Fails()
    {
        var token = new string('1', StateTokenFormat.MaxTokenLength + 1);
        await AssertDecodeFailsAsync(token, null, "exceeds the size limits");
    }

    [Test]
    public async Task Decode_TamperedOrTruncatedIssuedToken_Fails()
    {
        var context = await PausedContextAsync();
        WhitespaceStateToken.TryIssue(context, 0, false, true, out var token, out _);

        var chars = token!.ToCharArray();
        var middle = chars.Length / 2;
        chars[middle] = chars[middle] == '1' ? '2' : '1';
        await AssertDecodeFailsAsync(new string(chars), null, "malformed");
        await AssertDecodeFailsAsync(token[..(token.Length / 2)], null, "malformed");
        await AssertDecodeFailsAsync(token + "1", null, "malformed");
    }

    [Test]
    public async Task Decode_EmbeddedSourceReadFailures()
    {
        // Source length prefix promises bytes the payload does not have.
        await AssertDecodeFailsAsync(
            CraftToken(writer => writer.WriteUnsigned(100)), null, "malformed");
        // Empty payload: no source at all.
        await AssertDecodeFailsAsync(
            CraftToken(static _ => { }), null, "malformed");

        // Embedded source over the caller's limit; exactly at the
        // limit is accepted.
        var token = CraftEmbedded();
        await AssertDecodeFailsAsync(
            token, null, "Embedded source exceeds the length limit",
            maxSourceLength: CraftedSource.Length - 1);
        await Assert.That(WhitespaceStateToken.TryDecode(
            token, null, out _, out _, CraftedSource.Length)).IsTrue();
    }

    [Test]
    public async Task Decode_HashOnlyReadFailures()
    {
        // Truncated source hash.
        await AssertDecodeFailsAsync(
            CraftToken(
                writer => writer.WriteRawBytes([1, 2, 3]),
                includeSource: false),
            CraftedSource, "malformed");
        await AssertDecodeFailsAsync(
            CraftToken(static _ => { }, includeSource: false),
            CraftedSource, "malformed");

        // Supplied source over the caller's limit is rejected before
        // the hash comparison; exactly at the limit is accepted.
        var token = CraftToken(
            writer =>
            {
                writer.WriteRawBytes(
                    WhitespaceStateToken.ComputeSourceHash(CraftedSource));
                WriteBody(writer);
            },
            includeSource: false);
        await AssertDecodeFailsAsync(
            token, CraftedSource, "Supplied source exceeds the length limit",
            maxSourceLength: CraftedSource.Length - 1);
        await Assert.That(WhitespaceStateToken.TryDecode(
            token, CraftedSource, out var snapshot, out _,
            CraftedSource.Length)).IsTrue();
        await Assert.That(snapshot!.SourceEmbedded).IsFalse();
    }

    [Test]
    public async Task Decode_UnparseableOrNonCanonicalSource_Fails()
    {
        // Embedded source that is not a valid program.
        await AssertDecodeFailsAsync(
            CraftEmbedded("STT"), null, "does not parse");
        // Parses, but is not canonical: a leading zero bit in the
        // number, and a trailing comment character.
        await AssertDecodeFailsAsync(
            CraftEmbedded("SSSSTL"), null, "not in canonical visible notation");
        await AssertDecodeFailsAsync(
            CraftEmbedded("SSSTLx"), null, "not in canonical visible notation");
        // Negative zero parses to push 0 but is not its canonical form.
        await AssertDecodeFailsAsync(
            CraftEmbedded("SSTL"), null, "not in canonical visible notation");

        // The same checks apply to a supplied source whose hash
        // matches a hash-only token.
        foreach (var (source, expected) in new[]
        {
            ("STT", "does not parse"),
            ("SSSSTL", "not in canonical visible notation"),
        })
        {
            var token = CraftToken(
                writer =>
                {
                    writer.WriteRawBytes(
                        WhitespaceStateToken.ComputeSourceHash(source));
                    WriteBody(writer);
                },
                includeSource: false);
            await AssertDecodeFailsAsync(token, source, expected);
        }
    }

    [Test]
    public async Task Decode_HeaderFieldsOutOfRangeOrTruncated_Fail()
    {
        var overCumulative = (ulong)WhitespaceStateToken.MaxCumulativeCount + 1;
        string[] tokens =
        [
            CraftEmbedded(programCounter: 3),          // past instruction count
            CraftEmbedded(programCounter: ulong.MaxValue),
            CraftEmbedded(steps: overCumulative),
            CraftEmbedded(inputConsumed: overCumulative),
            CraftEmbedded(inputClosed: 2),             // not a boolean
            CraftEmbedded(lastInstructionIndex: -2),
            CraftEmbedded(lastInstructionIndex: 2),    // == instruction count
            // Truncated at each header field boundary.
            CraftToken(writer => writer.WriteString(CraftedSource.AsSpan())),
            CraftToken(writer =>
            {
                writer.WriteString(CraftedSource.AsSpan());
                writer.WriteUnsigned(0);
            }),
            CraftToken(writer =>
            {
                writer.WriteString(CraftedSource.AsSpan());
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
            }),
            CraftToken(writer =>
            {
                writer.WriteString(CraftedSource.AsSpan());
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
            }),
        ];
        foreach (var token in tokens)
            await AssertDecodeFailsAsync(token, null, "malformed");
    }

    [Test]
    public async Task Decode_StackFieldMalformed_Fails()
    {
        string[] tokens =
        [
            // Missing stack count entirely.
            CraftEmbedded(writeCollections: static _ => { }),
            // Count larger than the remaining payload could hold.
            CraftEmbedded(writeCollections: writer => writer.WriteUnsigned(100)),
            // Empty integer encoding.
            CraftEmbedded(writeCollections: Collections(stack: [[]])),
            // Non-canonical integer encodings (sign-extension bytes).
            CraftEmbedded(writeCollections: Collections(stack: [[1, 0]])),
            CraftEmbedded(writeCollections: Collections(stack: [[0xFF, 0xFF]])),
            // Integer byte length promises bytes that are not there.
            CraftEmbedded(writeCollections: writer =>
            {
                writer.WriteUnsigned(1);
                writer.WriteUnsigned(10);
                writer.WriteRawBytes([1]);
            }),
            // Second element missing after a valid first element.
            CraftEmbedded(writeCollections: writer =>
            {
                writer.WriteUnsigned(2);
                writer.WriteBytes(IntBytes(1));
            }),
        ];
        foreach (var token in tokens)
            await AssertDecodeFailsAsync(token, null, "malformed");
    }

    [Test]
    public async Task Decode_HeapFieldMalformed_Fails()
    {
        string[] tokens =
        [
            // Missing heap count after a valid empty stack.
            CraftEmbedded(writeCollections: writer => writer.WriteUnsigned(0)),
            // Count larger than the remaining payload could hold.
            CraftEmbedded(writeCollections: writer =>
            {
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(100);
            }),
            // Empty / non-canonical address and value encodings.
            CraftEmbedded(writeCollections: Collections(heap: [([], IntBytes(1))])),
            CraftEmbedded(writeCollections: Collections(heap: [(IntBytes(1), [])])),
            CraftEmbedded(writeCollections: Collections(heap: [([1, 0], IntBytes(1))])),
            CraftEmbedded(writeCollections: Collections(heap: [(IntBytes(1), [0xFF, 0xFF])])),
            // Value bytes truncated.
            CraftEmbedded(writeCollections: writer =>
            {
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(1);
                writer.WriteBytes(IntBytes(1));
                writer.WriteUnsigned(10);
                writer.WriteRawBytes([1]);
            }),
            // Addresses must strictly ascend: duplicate and descending.
            CraftEmbedded(writeCollections: Collections(heap:
                [(IntBytes(1), IntBytes(10)), (IntBytes(1), IntBytes(20))])),
            CraftEmbedded(writeCollections: Collections(heap:
                [(IntBytes(2), IntBytes(10)), (IntBytes(1), IntBytes(20))])),
        ];
        foreach (var token in tokens)
            await AssertDecodeFailsAsync(token, null, "malformed");
    }

    [Test]
    public async Task Decode_CallStackFieldMalformed_Fails()
    {
        string[] tokens =
        [
            // Missing call-stack count after empty stack and heap.
            CraftEmbedded(writeCollections: writer =>
            {
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
            }),
            // Count larger than the remaining payload could hold.
            CraftEmbedded(writeCollections: writer =>
            {
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(0);
                writer.WriteUnsigned(100);
            }),
            // Return address past the instruction count.
            CraftEmbedded(writeCollections: Collections(callStack: [3UL])),
            CraftEmbedded(writeCollections: Collections(callStack: [ulong.MaxValue])),
        ];
        foreach (var token in tokens)
            await AssertDecodeFailsAsync(token, null, "malformed");
    }

    [Test]
    public async Task Decode_TrailingBytes_Fail()
    {
        var token = CraftToken(writer =>
        {
            writer.WriteString(CraftedSource.AsSpan());
            WriteBody(writer);
            writer.WriteUnsigned(0);
        });
        await AssertDecodeFailsAsync(token, null, "trailing bytes");
    }

    [Test]
    public async Task Issue_CumulativeCountBoundaries()
    {
        var program = Ws.Program(Ws.Push(1) + Ws.End);
        var atLimit = new WhitespaceContext(program, initialState:
            new WhitespaceResumeState(
                0, WhitespaceStateToken.MaxCumulativeCount, [],
                new Dictionary<BigInteger, BigInteger>(), []));
        await Assert.That(WhitespaceStateToken.TryIssue(
            atLimit, WhitespaceStateToken.MaxCumulativeCount, false, true,
            out var token, out var reason)).IsTrue();
        await Assert.That(reason).IsNull();
        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, null, out var snapshot, out _)).IsTrue();
        await Assert.That(snapshot!.ResumeState.Steps)
            .IsEqualTo(WhitespaceStateToken.MaxCumulativeCount);
        await Assert.That(snapshot.InputConsumed)
            .IsEqualTo(WhitespaceStateToken.MaxCumulativeCount);

        var overLimit = new WhitespaceContext(program, initialState:
            new WhitespaceResumeState(
                0, WhitespaceStateToken.MaxCumulativeCount + 1, [],
                new Dictionary<BigInteger, BigInteger>(), []));
        await Assert.That(WhitespaceStateToken.TryIssue(
            overLimit, 0, false, true, out token, out reason)).IsFalse();
        await Assert.That(token).IsNull();
        await Assert.That(reason).Contains("limit");
    }

    [Test]
    public async Task Issue_SourceExactlyAtLengthLimit_Succeeds()
    {
        // push 1; discard is 8 canonical characters; repeat it to
        // land exactly on the embedded-source length limit. The
        // repeating source compresses well, so issuance succeeds.
        var repeats = WhitespaceStateToken.MaxSourceLength / 8;
        var program = string.Concat(Enumerable.Repeat(Ws.Push(1) + Ws.Discard, repeats));
        var context = new WhitespaceContext(Ws.Program(program));
        await Assert.That(context.Program.CanonicalSource.Length)
            .IsEqualTo(WhitespaceStateToken.MaxSourceLength);
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, 0, false, true, out var token, out var reason)).IsTrue();
        await Assert.That(reason).IsNull();
        await Assert.That(WhitespaceStateToken.TryDecode(
            token!, null, out var snapshot, out _)).IsTrue();
        await Assert.That(snapshot!.Source.Length)
            .IsEqualTo(WhitespaceStateToken.MaxSourceLength);
    }

    [Test]
    public async Task Issue_PayloadTooLarge_GivesUp()
    {
        // A single stack integer larger than the whole payload limit:
        // issuance gives up even for a hash-only token.
        var bytes = new byte[StateTokenFormat.MaxPayloadLength + 1];
        bytes[0] = 1;
        bytes[^1] = 1;
        var context = new WhitespaceContext(
            Ws.Program(Ws.Push(1) + Ws.End),
            initialState: new WhitespaceResumeState(
                0, 0, [new BigInteger(bytes)],
                new Dictionary<BigInteger, BigInteger>(), []));
        await Assert.That(WhitespaceStateToken.TryIssue(
            context, 0, false, includeSource: false,
            out var token, out var reason)).IsFalse();
        await Assert.That(token).IsNull();
        await Assert.That(reason).Contains("State payload");
        await Assert.That(reason)
            .Contains(StateTokenFormat.MaxPayloadLength.ToString());
    }

    [Test]
    public async Task Issue_IncompressibleStateTooLarge_GivesUp()
    {
        // A 200 KB random stack integer cannot compress under the
        // issued-token size cap, with or without the embedded source.
        var bytes = new byte[200_000];
        new Random(42).NextBytes(bytes);
        bytes[^1] = 1;
        var context = new WhitespaceContext(
            Ws.Program(Ws.Push(1) + Ws.End),
            initialState: new WhitespaceResumeState(
                0, 0, [new BigInteger(bytes)],
                new Dictionary<BigInteger, BigInteger>(), []));
        foreach (var includeSource in new[] { true, false })
        {
            await Assert.That(WhitespaceStateToken.TryIssue(
                context, 0, false, includeSource,
                out var token, out var reason)).IsFalse();
            await Assert.That(token).IsNull();
            await Assert.That(reason).Contains("Compressed state is too large");
        }
    }
}
