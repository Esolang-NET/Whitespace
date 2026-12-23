using Esolang.Whitespace.Parser;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace Esolang.Whitespace.Processor;

/// <summary>
/// Machine-readable reason a state JSON document could not be
/// turned back into a state token (or a token could not be read
/// as state JSON). Carried by
/// <see cref="WhitespaceStateJsonWarning"/> alongside a
/// human-readable message; the codes are stable for programmatic
/// handling, the messages are not.
/// </summary>
public enum WhitespaceStateJsonWarningCode
{
    /// <summary>The token could not be decoded as state JSON.</summary>
    InvalidToken,
    /// <summary>
    /// The text is not a state JSON document: unparsable JSON, a
    /// non-object root, a duplicate key, or text beyond the size
    /// limit.
    /// </summary>
    InvalidJson,
    /// <summary>A key the format does not define is present.</summary>
    UnknownKey,
    /// <summary>A required key (<c>v</c>, <c>lg</c>, <c>sr</c>, or <c>x</c>) is absent.</summary>
    MissingKey,
    /// <summary><c>v</c> is not the supported format version (1).</summary>
    UnsupportedVersion,
    /// <summary><c>lg</c> is not the Whitespace language tag (4).</summary>
    LanguageMismatch,
    /// <summary>
    /// The document carries only the source hash (<c>sh</c>):
    /// hash-only documents cannot be turned back into a token,
    /// because the source itself is not in the document.
    /// </summary>
    HashOnlySource,
    /// <summary>Both <c>sr</c> and <c>sh</c> are present.</summary>
    ConflictingSource,
    /// <summary>
    /// <c>sr</c> does not parse as a Whitespace program, or is
    /// longer than the state token source limit.
    /// </summary>
    InvalidSource,
    /// <summary>
    /// <c>sr</c> parses but is not in canonical visible S/T/L
    /// notation (comments or other characters are present).
    /// </summary>
    NonCanonicalSource,
    /// <summary>
    /// A value has the wrong JSON type or shape, or a cumulative
    /// count is outside its range.
    /// </summary>
    InvalidValue,
    /// <summary>
    /// A stack/heap integer is not a canonical decimal string
    /// (optional minus, no leading zeros, no plus sign), or is
    /// longer than the accepted digit limit.
    /// </summary>
    InvalidNumber,
    /// <summary>
    /// <c>pc</c>, a <c>cs</c> return address, or <c>li</c> is
    /// outside the program.
    /// </summary>
    AddressOutOfRange,
    /// <summary>Two heap entries share one address.</summary>
    DuplicateHeapAddress,
    /// <summary>
    /// <c>pc</c> is at the end of the program: a completed state
    /// is inspection-only and is not issued as a token, because
    /// there is nothing left to resume.
    /// </summary>
    CompletedState,
    /// <summary>
    /// The validated state does not fit in a state token
    /// (payload or compressed-size limit).
    /// </summary>
    TokenTooLarge,
    /// <summary>
    /// The issued token did not decode back to the validated
    /// state. Defensive: indicates an internal inconsistency,
    /// never a property of the input document alone.
    /// </summary>
    RoundTripMismatch,
}

/// <summary>
/// One reason a state JSON conversion did not proceed as asked:
/// a stable <see cref="WhitespaceStateJsonWarningCode"/> plus a
/// human-readable message. Despite the name, a warning list is
/// also how failure is reported: the <c>Try*</c> methods return
/// false with a non-empty list for input that cannot be
/// converted, and true with an empty list when there is nothing
/// to report.
/// </summary>
/// <param name="Code">Machine-readable reason.</param>
/// <param name="Message">Human-readable detail.</param>
public sealed record WhitespaceStateJsonWarning(
    WhitespaceStateJsonWarningCode Code,
    string Message);

public static partial class WhitespaceStateJson
{
    /// <summary>
    /// Maximum accepted state JSON text length in characters.
    /// Far above anything a token this library issues can expand
    /// to; it exists so a hostile or accidental multi-gigabyte
    /// document is refused before it is parsed. Callers reading
    /// JSON from a stream should cap the read at this length
    /// (plus one character, so the refusal still triggers)
    /// instead of buffering unboundedly first.
    /// </summary>
    public const int MaxJsonLength = 64 * 1024 * 1024;

    // Bound on one decimal-string integer, likewise far above
    // anything an issued token can carry, so conversion digit by
    // digit stays bounded.
    const int MaxDecimalLength = 400_000;

    /// <summary>
    /// Decodes a state token into the JSON document form,
    /// reporting problems as warnings instead of an error string.
    /// Whitespace tokens carry no state that inspection would
    /// drop, so a successful decode always reports an empty
    /// warning list.
    /// </summary>
    /// <param name="token">State token.</param>
    /// <param name="suppliedCanonicalSource">
    /// Optional canonical S/T/L source to verify against the token.
    /// </param>
    /// <param name="document">Decoded document on success.</param>
    /// <param name="warnings">
    /// Empty on success; on failure, one warning describing why
    /// the token could not be decoded.
    /// </param>
    /// <param name="maxSourceLength">Maximum accepted source length.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether decoding succeeded.</returns>
    public static bool TryGetState(
        string token,
        string? suppliedCanonicalSource,
        [NotNullWhen(true)] out WhitespaceStateJsonDocument? document,
        out IReadOnlyList<WhitespaceStateJsonWarning> warnings,
        int maxSourceLength = WhitespaceStateToken.MaxSourceLength,
        CancellationToken cancellationToken = default)
    {
        if (TryDecode(
                token, suppliedCanonicalSource, out document, out var error,
                maxSourceLength, cancellationToken))
        {
            warnings = [];
            return true;
        }
        warnings =
        [
            new WhitespaceStateJsonWarning(
                WhitespaceStateJsonWarningCode.InvalidToken, error),
        ];
        return false;
    }

    /// <summary>
    /// Decodes a state token into the JSON document form without
    /// a verification source; see the full
    /// <see cref="TryGetState(string, string, out WhitespaceStateJsonDocument, out System.Collections.Generic.IReadOnlyList{WhitespaceStateJsonWarning}, int, System.Threading.CancellationToken)"/>.
    /// </summary>
    /// <param name="token">State token.</param>
    /// <param name="document">Decoded document on success.</param>
    /// <param name="warnings">Empty on success; the refusal reason on failure.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether decoding succeeded.</returns>
    public static bool TryGetState(
        string token,
        [NotNullWhen(true)] out WhitespaceStateJsonDocument? document,
        out IReadOnlyList<WhitespaceStateJsonWarning> warnings,
        CancellationToken cancellationToken = default)
        => TryGetState(
            token, null, out document, out warnings,
            cancellationToken: cancellationToken);

    /// <summary>
    /// Turns a state JSON document back into a state token: the
    /// reverse of <see cref="TryGetState(string, out WhitespaceStateJsonDocument, out System.Collections.Generic.IReadOnlyList{WhitespaceStateJsonWarning}, System.Threading.CancellationToken)"/>. The document is
    /// validated structurally (format version and language tag,
    /// embedded canonical S/T/L source, decimal-string integers,
    /// heap address uniqueness, program-bound addresses), issued
    /// as an embedded-source token, and the issued token is
    /// decoded again to confirm it carries exactly the validated
    /// state. A hash-only document (<c>sh</c> without <c>sr</c>)
    /// and a completed state (<c>pc</c> at the end of the
    /// program) are refused. Whitespace has no fingerprint state,
    /// so nothing is ever dropped silently: success always
    /// reports an empty warning list, and every refusal is
    /// reported as one or more warnings.
    /// </summary>
    /// <param name="json">State JSON text.</param>
    /// <param name="token">Issued token on success.</param>
    /// <param name="warnings">
    /// Empty on success; on failure, every problem found
    /// (unknown/duplicate keys in document order, the remaining
    /// checks in schema order).
    /// </param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether a token was issued.</returns>
    public static bool TrySetState(
        string json,
        [NotNullWhen(true)] out string? token,
        out IReadOnlyList<WhitespaceStateJsonWarning> warnings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(json);
        return TrySetStateCore(
            json, IssueEmbeddedSourceToken,
            out token, out warnings, cancellationToken);
    }

    /// <summary>
    /// Turns a state JSON document record back into a state
    /// token, with the same validation and refusals as the JSON
    /// text form. The record is serialized first, so the two
    /// forms accept exactly the same states.
    /// </summary>
    /// <param name="document">State JSON document.</param>
    /// <param name="token">Issued token on success.</param>
    /// <param name="warnings">Empty on success; the problems found on failure.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether a token was issued.</returns>
    public static bool TrySetState(
        WhitespaceStateJsonDocument document,
        [NotNullWhen(true)] out string? token,
        out IReadOnlyList<WhitespaceStateJsonWarning> warnings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        cancellationToken.ThrowIfCancellationRequested();
        return TrySetState(
            Serialize(document), out token, out warnings, cancellationToken);
    }

    static bool IssueEmbeddedSourceToken(
        WhitespaceContext context,
        long inputConsumed,
        bool inputClosed,
        [NotNullWhen(true)] out string? token,
        out string? unavailableReason,
        CancellationToken cancellationToken)
        => WhitespaceStateToken.TryIssue(
            context, inputConsumed, inputClosed,
            includeSource: true, out token, out unavailableReason,
            cancellationToken);

    // The token issuer is a seam for tests: the round-trip check
    // after issuing can only fail if issuing itself is broken, so
    // covering that refusal needs an issuer that returns a token
    // for a different state (or no token at all).
    internal delegate bool TokenIssuer(
        WhitespaceContext context,
        long inputConsumed,
        bool inputClosed,
        [NotNullWhen(true)] out string? token,
        out string? unavailableReason,
        CancellationToken cancellationToken);

    internal static bool TrySetStateCore(
        string json,
        TokenIssuer issue,
        [NotNullWhen(true)] out string? token,
        out IReadOnlyList<WhitespaceStateJsonWarning> warnings,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        token = null;
        var problems = new List<WhitespaceStateJsonWarning>();
        var parsed = ParseDocument(json, problems, cancellationToken);
        if (parsed is null || problems.Count > 0)
        {
            warnings = problems;
            return false;
        }

        var resume = new WhitespaceResumeState(
            parsed.ProgramCounter, parsed.Steps, parsed.Stack,
            parsed.Heap, parsed.CallStack);
        var context = new WhitespaceContext(parsed.Program!, null, resume);
        if (parsed.LastInstructionIndex is int lastIndex)
        {
            // TryIssue records the last completed instruction from
            // the context boundary; seed it so li survives the
            // round trip instead of resetting to none.
            context.LastStep = new WhitespaceStepInfo(
                parsed.Program!.Instructions[lastIndex].CommandName,
                lastIndex, parsed.ProgramCounter, parsed.Stack.Count);
        }
        if (!issue(
                context, parsed.InputConsumed, parsed.InputClosed,
                out token, out var reason, cancellationToken))
        {
            token = null;
            warnings =
            [
                new WhitespaceStateJsonWarning(
                    WhitespaceStateJsonWarningCode.TokenTooLarge,
                    reason ?? "The state does not fit in a state token."),
            ];
            return false;
        }

        // Final defence: decode the issued token through the same
        // path resuming uses and require it to carry exactly the
        // validated state, so a validation gap cannot mint a
        // token for a different state than the document described.
        if (!WhitespaceStateToken.TryDecodeCore(
                token, null, requireSource: true, out var decoded,
                out var decodeError, WhitespaceStateToken.MaxSourceLength,
                cancellationToken)
            || !MatchesDecoded(decoded!, parsed))
        {
            token = null;
            warnings =
            [
                new WhitespaceStateJsonWarning(
                    WhitespaceStateJsonWarningCode.RoundTripMismatch,
                    decodeError.Length > 0
                        ? $"The issued token did not decode back: {decodeError}"
                        : "The issued token does not carry the validated state."),
            ];
            return false;
        }

        warnings = [];
        return true;
    }

    static bool MatchesDecoded(
        WhitespaceStateToken.DecodedState decoded, ParsedState parsed)
    {
        var resume = decoded.ResumeState;
        return decoded.SourceEmbedded
            && decoded.Source == parsed.Source
            && decoded.InputConsumed == parsed.InputConsumed
            && decoded.InputClosed == parsed.InputClosed
            && decoded.LastInstructionIndex
                == (parsed.LastInstructionIndex ?? -1)
            && resume.ProgramCounter == parsed.ProgramCounter
            && resume.Steps == parsed.Steps
            && resume.Stack.SequenceEqual(parsed.Stack)
            && resume.CallStack.SequenceEqual(parsed.CallStack)
            && resume.Heap.Count == parsed.Heap.Count
            && parsed.Heap.All(entry =>
                resume.Heap.TryGetValue(entry.Key, out var value)
                && value == entry.Value);
    }

    // Validated document contents, ready to issue. Program is set
    // exactly when Source parsed; when problems were collected the
    // caller refuses before touching the rest.
    sealed class ParsedState
    {
        public string? Source;
        public WhitespaceProgram? Program;
        public long Steps;
        public long InputConsumed;
        public bool InputClosed;
        public int ProgramCounter;
        public List<BigInteger> Stack = [];
        public Dictionary<BigInteger, BigInteger> Heap = [];
        public List<int> CallStack = [];
        public int? LastInstructionIndex;
    }

    static ParsedState? ParseDocument(
        string json,
        List<WhitespaceStateJsonWarning> problems,
        CancellationToken cancellationToken)
    {
        if (json.Length > MaxJsonLength)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidJson,
                $"State JSON of {json.Length} characters exceeds the limit of {MaxJsonLength} characters."));
            return null;
        }
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException ex)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidJson,
                $"State JSON does not parse: {ex.Message}"));
            return null;
        }
        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                problems.Add(new(
                    WhitespaceStateJsonWarningCode.InvalidJson,
                    "State JSON root must be an object."));
                return null;
            }
            var parsed = new ParsedState();
            var fields = CollectFields(
                root, ["v", "lg", "sr", "sh", "st", "ic", "cl", "x"],
                "the document root", problems);
            CheckVersionAndLanguage(fields, problems);
            CheckSource(fields, parsed, problems);
            parsed.Steps = CumulativeCount(fields, "st", problems);
            parsed.InputConsumed = CumulativeCount(fields, "ic", problems);
            parsed.InputClosed = InputClosed(fields, problems);
            CheckMachineState(fields, parsed, problems, cancellationToken);
            return parsed;
        }
    }

    // Indexes an object's properties by name, reporting duplicate
    // and unknown keys. The first occurrence of a duplicated key
    // wins for the remaining checks, so one bad key does not hide
    // problems elsewhere in the document.
    static Dictionary<string, JsonElement> CollectFields(
        JsonElement element,
        string[] knownKeys,
        string where,
        List<WhitespaceStateJsonWarning> problems)
    {
        var fields = new Dictionary<string, JsonElement>();
        foreach (var property in element.EnumerateObject())
        {
            if (!knownKeys.Contains(property.Name))
            {
                problems.Add(new(
                    WhitespaceStateJsonWarningCode.UnknownKey,
                    $"Unknown key \"{property.Name}\" in {where}."));
            }
            else if (!fields.TryAdd(property.Name, property.Value))
            {
                problems.Add(new(
                    WhitespaceStateJsonWarningCode.InvalidJson,
                    $"Duplicate key \"{property.Name}\" in {where}."));
            }
        }
        return fields;
    }

    static void CheckVersionAndLanguage(
        Dictionary<string, JsonElement> fields,
        List<WhitespaceStateJsonWarning> problems)
    {
        if (!fields.TryGetValue("v", out var version))
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.MissingKey,
                "Missing required key \"v\" (format version)."));
        }
        else if (!TryReadInteger(version, "v", problems, out var versionValue))
        {
            // Already reported as InvalidValue.
        }
        else if (versionValue != FormatVersion)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.UnsupportedVersion,
                $"State JSON format version {versionValue} is not supported; expected {FormatVersion}."));
        }

        if (!fields.TryGetValue("lg", out var language))
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.MissingKey,
                "Missing required key \"lg\" (language tag)."));
        }
        else if (!TryReadInteger(language, "lg", problems, out var languageValue))
        {
            // Already reported as InvalidValue.
        }
        else if (languageValue != (int)Esolang.Processor.StateTokenLanguage.Whitespace)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.LanguageMismatch,
                $"State JSON language tag {languageValue} is not Whitespace (4)."));
        }
    }

    static void CheckSource(
        Dictionary<string, JsonElement> fields,
        ParsedState parsed,
        List<WhitespaceStateJsonWarning> problems)
    {
        var hasSource = fields.TryGetValue("sr", out var sourceElement);
        var hasHash = fields.ContainsKey("sh");
        if (hasSource && hasHash)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.ConflictingSource,
                "Both \"sr\" (embedded source) and \"sh\" (source hash) are present; a document carries exactly one."));
            return;
        }
        if (hasHash)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.HashOnlySource,
                "Hash-only state JSON (\"sh\" without \"sr\") cannot be turned back into a token: the source itself is not in the document."));
            return;
        }
        if (!hasSource)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.MissingKey,
                "Missing required key \"sr\" (embedded source)."));
            return;
        }
        if (sourceElement.ValueKind != JsonValueKind.String)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidValue,
                "\"sr\" must be a string in canonical visible S/T/L notation."));
            return;
        }
        var source = sourceElement.GetString()!;
        parsed.Source = source;
        if (source.Length > WhitespaceStateToken.MaxSourceLength)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidSource,
                $"Embedded source of {source.Length} characters exceeds the state token limit of {WhitespaceStateToken.MaxSourceLength} characters."));
            return;
        }
        try
        {
            parsed.Program = WhitespaceParser.Parse(
                source, WhitespaceAlphabet.Stl);
        }
        catch (WhitespaceParseException ex)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidSource,
                $"Embedded source does not parse: {ex.Message}"));
            return;
        }
        if (parsed.Program.CanonicalSource != source)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.NonCanonicalSource,
                "Embedded source is not in canonical visible S/T/L notation."));
            // The parsed program is not the program the document
            // describes (comments were dropped), so address checks
            // must not run against its instruction count.
            parsed.Program = null;
        }
    }

    static long CumulativeCount(
        Dictionary<string, JsonElement> fields,
        string key,
        List<WhitespaceStateJsonWarning> problems)
    {
        if (!fields.TryGetValue(key, out var element))
            return 0;
        if (!TryReadInteger(element, key, problems, out var value))
            return 0;
        if (value is < 0 or > WhitespaceStateToken.MaxCumulativeCount)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidValue,
                $"\"{key}\" must be between 0 and {WhitespaceStateToken.MaxCumulativeCount}."));
            return 0;
        }
        return value;
    }

    static bool InputClosed(
        Dictionary<string, JsonElement> fields,
        List<WhitespaceStateJsonWarning> problems)
    {
        if (!fields.TryGetValue("cl", out var element))
            return false;
        if (element.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return element.GetBoolean();
        problems.Add(new(
            WhitespaceStateJsonWarningCode.InvalidValue,
            "\"cl\" must be a boolean."));
        return false;
    }

    static void CheckMachineState(
        Dictionary<string, JsonElement> fields,
        ParsedState parsed,
        List<WhitespaceStateJsonWarning> problems,
        CancellationToken cancellationToken)
    {
        if (!fields.TryGetValue("x", out var state))
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.MissingKey,
                "Missing required key \"x\" (machine state)."));
            return;
        }
        if (state.ValueKind != JsonValueKind.Object)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidValue,
                "\"x\" must be an object."));
            return;
        }
        var machine = CollectFields(
            state, ["pc", "s", "h", "cs", "li"], "\"x\"", problems);
        // Without a parsed program (the source already failed)
        // addresses can only be bounded by the int range; the
        // document is refused either way, but the remaining
        // checks still run so every problem is reported at once.
        var instructionCount = parsed.Program?.Instructions.Count;
        parsed.ProgramCounter = ProgramCounter(
            machine, instructionCount, problems);
        parsed.Stack = StackValues(machine, problems, cancellationToken);
        parsed.Heap = HeapValues(machine, problems, cancellationToken);
        parsed.CallStack = CallStackValues(
            machine, instructionCount, problems, cancellationToken);
        parsed.LastInstructionIndex = LastInstructionIndex(
            machine, instructionCount, problems);
    }

    static int ProgramCounter(
        Dictionary<string, JsonElement> machine,
        int? instructionCount,
        List<WhitespaceStateJsonWarning> problems)
    {
        if (!machine.TryGetValue("pc", out var element))
        {
            // Absent pc reads as 0, which is a completed state
            // exactly when the program has no instructions.
            if (instructionCount == 0)
                CompletedState(problems);
            return 0;
        }
        if (!TryReadInteger(element, "x.pc", problems, out var value))
            return 0;
        if (value < 0 || value > (instructionCount ?? int.MaxValue))
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.AddressOutOfRange,
                instructionCount is int count
                    ? $"\"x.pc\" {value} is outside the program ({count} instructions)."
                    : $"\"x.pc\" {value} is outside the supported range."));
            return 0;
        }
        if (value == instructionCount)
            CompletedState(problems);
        return (int)value;
    }

    static void CompletedState(List<WhitespaceStateJsonWarning> problems)
        => problems.Add(new(
            WhitespaceStateJsonWarningCode.CompletedState,
            "The state is completed (\"x.pc\" at the end of the program) and cannot be issued as a token: there is nothing left to resume."));

    static List<BigInteger> StackValues(
        Dictionary<string, JsonElement> machine,
        List<WhitespaceStateJsonWarning> problems,
        CancellationToken cancellationToken)
    {
        var stack = new List<BigInteger>();
        if (!machine.TryGetValue("s", out var element))
            return stack;
        if (element.ValueKind != JsonValueKind.Array)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidValue,
                "\"x.s\" must be an array of decimal strings."));
            return stack;
        }
        var index = 0;
        foreach (var item in element.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryReadDecimal(item, $"x.s[{index}]", problems, out var value))
                stack.Add(value);
            index++;
        }
        return stack;
    }

    static Dictionary<BigInteger, BigInteger> HeapValues(
        Dictionary<string, JsonElement> machine,
        List<WhitespaceStateJsonWarning> problems,
        CancellationToken cancellationToken)
    {
        var heap = new Dictionary<BigInteger, BigInteger>();
        if (!machine.TryGetValue("h", out var element))
            return heap;
        if (element.ValueKind != JsonValueKind.Array)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidValue,
                "\"x.h\" must be an array of [address, value] decimal-string pairs."));
            return heap;
        }
        var seen = new HashSet<BigInteger>();
        var index = 0;
        foreach (var pair in element.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (pair.ValueKind != JsonValueKind.Array
                || pair.GetArrayLength() != 2)
            {
                problems.Add(new(
                    WhitespaceStateJsonWarningCode.InvalidValue,
                    $"\"x.h[{index}]\" must be an [address, value] pair."));
            }
            else
            {
                // Both halves are validated even when one is bad,
                // and duplicate addresses are tracked separately
                // from stored values, so one bad entry does not
                // hide problems in the next.
                var addressOk = TryReadDecimal(
                    pair[0], $"x.h[{index}][0]", problems, out var address);
                var valueOk = TryReadDecimal(
                    pair[1], $"x.h[{index}][1]", problems, out var value);
                if (addressOk && !seen.Add(address))
                {
                    problems.Add(new(
                        WhitespaceStateJsonWarningCode.DuplicateHeapAddress,
                        $"Heap address {address} appears more than once in \"x.h\"."));
                }
                else if (addressOk && valueOk)
                {
                    heap.Add(address, value);
                }
            }
            index++;
        }
        return heap;
    }

    static List<int> CallStackValues(
        Dictionary<string, JsonElement> machine,
        int? instructionCount,
        List<WhitespaceStateJsonWarning> problems,
        CancellationToken cancellationToken)
    {
        var callStack = new List<int>();
        if (!machine.TryGetValue("cs", out var element))
            return callStack;
        if (element.ValueKind != JsonValueKind.Array)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidValue,
                "\"x.cs\" must be an array of return addresses."));
            return callStack;
        }
        var index = 0;
        foreach (var item in element.EnumerateArray())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (TryReadInteger(item, $"x.cs[{index}]", problems, out var value))
            {
                // A return address may equal the instruction
                // count: returning to just past the last
                // instruction completes the program.
                if (value < 0 || value > (instructionCount ?? int.MaxValue))
                {
                    problems.Add(new(
                        WhitespaceStateJsonWarningCode.AddressOutOfRange,
                        instructionCount is null
                            ? $"\"x.cs[{index}]\" {value} is outside the supported range."
                            : $"\"x.cs[{index}]\" {value} is outside the program."));
                }
                else
                {
                    callStack.Add((int)value);
                }
            }
            index++;
        }
        return callStack;
    }

    static int? LastInstructionIndex(
        Dictionary<string, JsonElement> machine,
        int? instructionCount,
        List<WhitespaceStateJsonWarning> problems)
    {
        if (!machine.TryGetValue("li", out var element))
            return null;
        if (!TryReadInteger(element, "x.li", problems, out var value))
            return null;
        // li names a completed instruction, so the bound is
        // exclusive: li == instruction count names nothing.
        if (value < 0 || value >= (instructionCount ?? int.MaxValue))
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.AddressOutOfRange,
                instructionCount is null
                    ? $"\"x.li\" {value} is outside the supported range."
                    : $"\"x.li\" {value} does not name an instruction in the program."));
            return null;
        }
        return (int)value;
    }

    static bool TryReadInteger(
        JsonElement element,
        string key,
        List<WhitespaceStateJsonWarning> problems,
        out long value)
    {
        value = 0;
        if (element.ValueKind == JsonValueKind.Number
            && element.TryGetInt64(out value))
            return true;
        problems.Add(new(
            WhitespaceStateJsonWarningCode.InvalidValue,
            element.ValueKind == JsonValueKind.Number
                ? $"\"{key}\" must be an integer in the supported range."
                : $"\"{key}\" must be an integer."));
        return false;
    }

    // Stack/heap integers are canonical decimal strings: an
    // optional minus, then digits with no leading zero unless the
    // value is exactly zero ("-0" and "+1" are refused, as is a
    // JSON number in place of the string).
    static bool TryReadDecimal(
        JsonElement element,
        string where,
        List<WhitespaceStateJsonWarning> problems,
        out BigInteger value)
    {
        value = BigInteger.Zero;
        if (element.ValueKind != JsonValueKind.String)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidNumber,
                $"\"{where}\" must be a decimal string."));
            return false;
        }
        var text = element.GetString()!;
        var digits = text.StartsWith('-') ? text[1..] : text;
        if (digits.Length > MaxDecimalLength)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidNumber,
                $"\"{where}\" exceeds the limit of {MaxDecimalLength} decimal digits."));
            return false;
        }
        var canonical = digits.Length > 0
            && digits.All(static c => c is >= '0' and <= '9')
            && (digits.Length == 1 || digits[0] != '0')
            && text != "-0";
        if (!canonical)
        {
            problems.Add(new(
                WhitespaceStateJsonWarningCode.InvalidNumber,
                $"\"{where}\" value \"{(text.Length <= 32 ? text : text[..32] + "...")}\" is not a canonical decimal string."));
            return false;
        }
        value = BigInteger.Parse(text, CultureInfo.InvariantCulture);
        return true;
    }
}
