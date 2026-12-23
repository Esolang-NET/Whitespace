using Esolang.Processor;
using Esolang.Whitespace.Parser;
using System.Buffers;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace Esolang.Whitespace.Processor;

/// <summary>Decoded Whitespace state token.</summary>
/// <param name="Source">Canonical visible S/T/L source.</param>
/// <param name="Program">Parsed program.</param>
/// <param name="ResumeState">Complete resumable state.</param>
/// <param name="InputConsumed">Cumulative input characters consumed.</param>
/// <param name="InputClosed">Whether input was declared complete.</param>
/// <param name="LastStep">Last completed step before the token was issued, or null.</param>
/// <param name="SourceEmbedded">Whether the token embedded the source.</param>
public sealed record WhitespaceStateTokenSnapshot(
    string Source,
    WhitespaceProgram Program,
    WhitespaceResumeState ResumeState,
    long InputConsumed,
    bool InputClosed,
    WhitespaceStepInfo? LastStep,
    bool SourceEmbedded);

/// <summary>
/// Issues and decodes Whitespace state tokens. The embedded source
/// is always canonical visible S/T/L notation, regardless of the
/// alphabet the program was originally written in, so tokens are
/// interchangeable between CLI and MCP and between alphabets.
/// </summary>
public static class WhitespaceStateToken
{
    /// <summary>Maximum cumulative step/input count in a token.</summary>
    public const long MaxCumulativeCount = 1_000_000_000_000;
    /// <summary>Maximum embedded source length in characters.</summary>
    public const int MaxSourceLength = 1_000_000;
    /// <summary>Source hash length in bytes for hash-only tokens.</summary>
    public const int SourceHashLength = 16;

    const int MaxIssuedCompressedLength = 128 * 1024;

    /// <summary>Computes the hash stored in hash-only tokens.</summary>
    /// <param name="canonicalSource">Canonical visible S/T/L source.</param>
    /// <returns>First 16 bytes of SHA-256 over a format-tagged source.</returns>
    public static byte[] ComputeSourceHash(string canonicalSource)
    {
        ArgumentNullException.ThrowIfNull(canonicalSource);
        var result = new byte[SourceHashLength];
        ComputeSourceHash(canonicalSource.AsSpan(), result);
        return result;
    }

    // Writes the first SourceHashLength hash bytes into destination
    // so the issue/decode paths need no intermediate byte[].
    static void ComputeSourceHash(ReadOnlySpan<char> canonicalSource, Span<byte> destination)
    {
        // Hash the format tag and source straight from spans into a
        // rented buffer instead of concatenating a string and
        // allocating its UTF-8 form; the hashed bytes are unchanged.
        var tag = "whitespace-stl\0"u8;
        var byteCount = checked(tag.Length + Encoding.UTF8.GetByteCount(canonicalSource));
        var buffer = ArrayPool<byte>.Shared.Rent(byteCount);
        try
        {
            tag.CopyTo(buffer);
            var written = tag.Length
                + Encoding.UTF8.GetBytes(canonicalSource, buffer.AsSpan(tag.Length));
            Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
            SHA256.HashData(buffer.AsSpan(0, written), hash);
            hash[..SourceHashLength].CopyTo(destination);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>Issues a token for a context boundary.</summary>
    /// <param name="context">Context at a step boundary.</param>
    /// <param name="inputConsumed">Cumulative input characters consumed.</param>
    /// <param name="inputClosed">Whether input was declared complete.</param>
    /// <param name="includeSource">Embed canonical source; otherwise store only its hash.</param>
    /// <param name="token">Issued token, or null when issuance was given up.</param>
    /// <param name="unavailableReason">Why issuance was given up, or null.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether a token was issued.</returns>
    public static bool TryIssue(
        WhitespaceContext context,
        long inputConsumed,
        bool inputClosed,
        bool includeSource,
        [NotNullWhen(true)] out string? token,
        out string? unavailableReason,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        token = null;
        unavailableReason = null;
        var source = context.Program.CanonicalSource;
        var state = context.CaptureResumeState();
        if (source.Length > MaxSourceLength)
        {
            unavailableReason = $"Source length {source.Length} exceeds the state token limit of {MaxSourceLength} characters.";
            return false;
        }
        if (state.Steps > MaxCumulativeCount || inputConsumed < 0 || inputConsumed > MaxCumulativeCount)
        {
            unavailableReason = "Cumulative step/input count exceeds the state token limit.";
            return false;
        }

        var writer = new StateTokenPayloadWriter();
        if (includeSource)
        {
            writer.WriteString(source.AsSpan());
        }
        else
        {
            Span<byte> hash = stackalloc byte[SourceHashLength];
            ComputeSourceHash(source.AsSpan(), hash);
            writer.WriteRawBytes(hash);
        }
        writer.WriteUnsigned((ulong)state.ProgramCounter);
        writer.WriteUnsigned((ulong)state.Steps);
        writer.WriteUnsigned((ulong)inputConsumed);
        writer.WriteUnsigned(inputClosed ? 1UL : 0UL);
        writer.WriteSigned(context.LastStep?.InstructionIndex ?? -1);
        writer.WriteUnsigned((ulong)state.Stack.Count);
        foreach (var value in state.Stack)
            writer.WriteBytes(value.ToByteArray());
        writer.WriteUnsigned((ulong)state.Heap.Count);
        foreach (var entry in state.Heap.OrderBy(static entry => entry.Key))
        {
            writer.WriteBytes(entry.Key.ToByteArray());
            writer.WriteBytes(entry.Value.ToByteArray());
        }
        writer.WriteUnsigned((ulong)state.CallStack.Count);
        foreach (var address in state.CallStack)
            writer.WriteUnsigned((ulong)address);

        // Issue straight from the writer's buffer; the span forms
        // produce byte-identical tokens without the ToArray() copy.
        var payload = writer.WrittenSpan;
        if (payload.Length > StateTokenFormat.MaxPayloadLength)
        {
            unavailableReason = $"State payload of {payload.Length} bytes exceeds the limit of {StateTokenFormat.MaxPayloadLength} bytes.";
            return false;
        }
        var envelope = StateTokenFormat.EncodeEnvelope(
            StateTokenLanguage.Whitespace, includeSource, payload, cancellationToken);
        if (envelope.Length > MaxIssuedCompressedLength + StateTokenFormat.EnvelopeOverhead)
        {
            unavailableReason = "Compressed state is too large to issue as a state token; try includeStateSource=false.";
            return false;
        }
        // The envelope cap above already keeps the base58 form far
        // below MaxTokenLength, so the length check is defensive;
        // it stays as a ternary (the Funge codec's shape) instead
        // of an unreachable branch.
        var encoded = StateTokenBase58.Encode(envelope.AsSpan(), cancellationToken);
        token = encoded.Length <= StateTokenFormat.MaxTokenLength ? encoded : null;
        unavailableReason = token is null ? "Encoded state token exceeds the maximum token length." : null;
        return token is not null;
    }

    /// <summary>Decodes a state token.</summary>
    /// <param name="token">State token.</param>
    /// <param name="suppliedCanonicalSource">
    /// Canonical S/T/L source supplied by the caller. Required for
    /// hash-only tokens; when present for embedded-source tokens it
    /// must match the embedded source.
    /// </param>
    /// <param name="snapshot">Decoded snapshot on success.</param>
    /// <param name="error">Error detail on failure.</param>
    /// <param name="maxSourceLength">Maximum accepted source length.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether decoding succeeded.</returns>
    public static bool TryDecode(
        string token,
        string? suppliedCanonicalSource,
        out WhitespaceStateTokenSnapshot? snapshot,
        out string error,
        int maxSourceLength = MaxSourceLength,
        CancellationToken cancellationToken = default)
    {
        snapshot = null;
        if (!TryDecodeCore(
                token, suppliedCanonicalSource, requireSource: true,
                out var decoded, out error, maxSourceLength,
                cancellationToken))
            return false;
        var program = decoded!.Program!;
        var resume = decoded.ResumeState;
        var lastStep = decoded.LastInstructionIndex < 0
            ? null
            : new WhitespaceStepInfo(
                program.Instructions[decoded.LastInstructionIndex].CommandName,
                decoded.LastInstructionIndex,
                resume.ProgramCounter,
                resume.Stack.Count);
        snapshot = new WhitespaceStateTokenSnapshot(
            decoded.Source!, program, resume, decoded.InputConsumed,
            decoded.InputClosed, lastStep, decoded.SourceEmbedded);
        return true;
    }

    // Decoded token contents before snapshot/JSON shaping. Source
    // and Program are null only for a hash-only token decoded
    // without a supplied source (the state JSON inspection form);
    // SourceHash is set exactly for hash-only tokens.
    internal sealed record DecodedState(
        string? Source,
        byte[]? SourceHash,
        WhitespaceProgram? Program,
        WhitespaceResumeState ResumeState,
        long InputConsumed,
        bool InputClosed,
        int LastInstructionIndex,
        bool SourceEmbedded);

    // Shared decode core. With requireSource, a hash-only token
    // without a supplied source is an error (resuming needs the
    // program); without it, the payload is still decoded and the
    // program-counter bounds that need the instruction count fall
    // back to the int range, so the state can be inspected as-is.
    internal static bool TryDecodeCore(
        string token,
        string? suppliedCanonicalSource,
        bool requireSource,
        out DecodedState? decoded,
        out string error,
        int maxSourceLength,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(token);
        ArgumentOutOfRangeException.ThrowIfNegative(maxSourceLength);
        decoded = null;
        error = string.Empty;
        if (!StateTokenFormat.TryDecode(
                token.AsSpan(), StateTokenLanguage.Whitespace,
                out var payload, out var sourceEmbedded, out _, out var formatError,
                cancellationToken))
        {
            error = formatError switch
            {
                StateTokenError.LanguageMismatch => "State token was issued for a different language.",
                StateTokenError.VersionMismatch => "State token version is not supported.",
                StateTokenError.LimitExceeded => "State token exceeds the size limits.",
                _ => "State token is malformed.",
            };
            return false;
        }

        var reader = new StateTokenPayloadReader(payload.AsMemory());
        string? source;
        byte[]? sourceHash = null;
        if (sourceEmbedded)
        {
            if (!reader.TryReadString(maxSourceLength, out source, out var readError))
            {
                error = readError == StateTokenError.LimitExceeded
                    ? "Embedded source exceeds the length limit."
                    : "State token payload is malformed.";
                return false;
            }
            if (suppliedCanonicalSource is not null && suppliedCanonicalSource != source)
            {
                error = "Supplied source does not match the source embedded in the state token.";
                return false;
            }
        }
        else
        {
            if (!reader.TryReadRawBytes(SourceHashLength, out var hash))
            {
                error = "State token payload is malformed.";
                return false;
            }
            sourceHash = hash;
            if (suppliedCanonicalSource is null)
            {
                if (requireSource)
                {
                    error = "State token does not embed the source; supply the source to resume.";
                    return false;
                }
                source = null;
            }
            else
            {
                if (suppliedCanonicalSource.Length > maxSourceLength)
                {
                    error = "Supplied source exceeds the length limit.";
                    return false;
                }
                Span<byte> expectedHash = stackalloc byte[SourceHashLength];
                ComputeSourceHash(suppliedCanonicalSource.AsSpan(), expectedHash);
                if (!hash.AsSpan().SequenceEqual(expectedHash))
                {
                    error = "Supplied source does not match the state token source hash.";
                    return false;
                }
                source = suppliedCanonicalSource;
            }
        }

        WhitespaceProgram? program = null;
        if (source is not null)
        {
            try
            {
                program = WhitespaceParser.Parse(source, WhitespaceAlphabet.Stl);
            }
            catch (WhitespaceParseException ex)
            {
                error = $"State token source does not parse: {ex.Message}";
                return false;
            }
            if (program.CanonicalSource != source)
            {
                error = "State token source is not in canonical visible notation.";
                return false;
            }
        }

        // Without the program (hash-only token, no source supplied)
        // the address bounds can only be the int range the resume
        // state itself uses.
        var addressBound = program?.Instructions.Count ?? int.MaxValue;
        if (!TryReadBounded(reader, addressBound, out var pc)
            || !TryReadCumulative(reader, out var steps)
            || !TryReadCumulative(reader, out var inputConsumed)
            || !reader.TryReadUnsigned(out var inputClosedValue)
            || inputClosedValue > 1
            || !reader.TryReadSigned(out var lastInstructionIndex)
            || lastInstructionIndex < -1
            || (program is not null
                ? lastInstructionIndex >= program.Instructions.Count
                : lastInstructionIndex >= int.MaxValue))
        {
            error = "State token payload is malformed.";
            return false;
        }

        if (!TryReadCount(reader, out var stackCount))
        {
            error = "State token payload is malformed.";
            return false;
        }
        var stack = new List<BigInteger>(stackCount);
        for (var i = 0; i < stackCount; i++)
        {
            if (!TryReadBigInteger(reader, out var value))
            {
                error = "State token payload is malformed.";
                return false;
            }
            stack.Add(value);
        }

        if (!TryReadCount(reader, out var heapCount))
        {
            error = "State token payload is malformed.";
            return false;
        }
        var heap = new Dictionary<BigInteger, BigInteger>();
        BigInteger? previousAddress = null;
        for (var i = 0; i < heapCount; i++)
        {
            if (!TryReadBigInteger(reader, out var address)
                || !TryReadBigInteger(reader, out var value)
                || previousAddress.HasValue && address <= previousAddress.Value)
            {
                error = "State token payload is malformed.";
                return false;
            }
            previousAddress = address;
            heap.Add(address, value);
        }

        if (!TryReadCount(reader, out var callCount))
        {
            error = "State token payload is malformed.";
            return false;
        }
        var callStack = new List<int>(callCount);
        for (var i = 0; i < callCount; i++)
        {
            if (!TryReadBounded(reader, addressBound, out var address))
            {
                error = "State token payload is malformed.";
                return false;
            }
            callStack.Add(address);
        }

        if (!reader.AtEnd)
        {
            error = "State token payload has trailing bytes.";
            return false;
        }

        decoded = new DecodedState(
            source, sourceHash, program,
            new WhitespaceResumeState(pc, steps, stack, heap, callStack),
            inputConsumed, inputClosedValue == 1,
            (int)lastInstructionIndex, sourceEmbedded);
        return true;
    }

    static bool TryReadBounded(StateTokenPayloadReader reader, int max, out int value)
    {
        value = 0;
        if (!reader.TryReadUnsigned(out var raw) || raw > (ulong)max)
            return false;
        value = (int)raw;
        return true;
    }

    static bool TryReadCumulative(StateTokenPayloadReader reader, out long value)
    {
        value = 0;
        if (!reader.TryReadUnsigned(out var raw) || raw > (ulong)MaxCumulativeCount)
            return false;
        value = (long)raw;
        return true;
    }

    static bool TryReadCount(StateTokenPayloadReader reader, out int count)
    {
        count = 0;
        // Each element occupies at least one payload byte.
        if (!reader.TryReadUnsigned(out var raw) || raw > (ulong)reader.Remaining)
            return false;
        count = (int)raw;
        return true;
    }

    static bool TryReadBigInteger(StateTokenPayloadReader reader, out BigInteger value)
    {
        value = BigInteger.Zero;
        if (!reader.TryReadBytes(out var bytes) || bytes.Length == 0)
            return false;
        value = new BigInteger(bytes);
        // Reject non-canonical encodings (leading sign-extension bytes).
        return value.ToByteArray().AsSpan().SequenceEqual(bytes);
    }
}
