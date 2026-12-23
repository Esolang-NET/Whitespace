using Esolang.Processor;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Esolang.Whitespace.Processor;

/// <summary>
/// JSON form of a decoded Whitespace state token: a
/// compact envelope shared in shape with the other Esolang-NET
/// languages, plus the Whitespace machine state under
/// <c>x</c>. Keys are one or two characters and null, false, zero,
/// and empty collections are omitted, so an absent key reads as
/// that default. The form serves inspection (debugging, logging)
/// and, when it embeds the source (<c>sr</c>) and is not a
/// completed state, can be turned back into a token with
/// <see cref="WhitespaceStateJson.TrySetState(string, out string, out System.Collections.Generic.IReadOnlyList{WhitespaceStateJsonWarning}, System.Threading.CancellationToken)"/>.
/// </summary>
/// <param name="FormatVersion">State JSON format version.</param>
/// <param name="Language">Language tag: 4 for Whitespace.</param>
/// <param name="Source">
/// Embedded source in canonical visible S/T/L notation, or null
/// for a hash-only token. Whitespace tokens always embed the
/// canonical S/T/L form regardless of the alphabet the program
/// was written in, so no syntax/alphabet field is carried: the
/// alphabet is an encoding at the parse boundary, not part of
/// the token. A source supplied only to verify a hash-only token
/// is not echoed here; the document shows what the token holds.
/// </param>
/// <param name="SourceHash">
/// Lowercase hex source hash for a hash-only token, or null when
/// the source is embedded.
/// </param>
/// <param name="Steps">Cumulative completed steps; omitted when zero.</param>
/// <param name="InputConsumed">Cumulative input characters consumed; omitted when zero.</param>
/// <param name="InputClosed">Whether input was declared complete; omitted when false.</param>
/// <param name="State">Whitespace machine state.</param>
// Parameter order puts the always-written keys (v, lg, x) first
// and gives every omittable key a default, so generated schemas
// (the MCP output schema) mark only v, lg, and x as required;
// JsonPropertyOrder keeps the written key order v, lg, sr, sh,
// st, ic, cl, x regardless.
public sealed record WhitespaceStateJsonDocument(
    [property: JsonPropertyName("v")]
    [property: JsonPropertyOrder(0)]
    [property: Description("State JSON format version (1).")]
    int FormatVersion,
    [property: JsonPropertyName("lg")]
    [property: JsonPropertyOrder(1)]
    [property: Description("Language tag: 4 for Whitespace (1 Brainfuck, 2 Piet, 3 Funge-98).")]
    int Language,
    [property: JsonPropertyName("x")]
    [property: JsonPropertyOrder(7)]
    [property: Description("Whitespace machine state: pc, s, h, cs, li (see the nested schema).")]
    WhitespaceStateJsonMachineState State,
    [property: JsonPropertyName("sr")]
    [property: JsonPropertyOrder(2)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Embedded source in canonical visible S/T/L notation. Whitespace tokens always embed this canonical form whatever alphabet the program was written in, so there is no syntax/alphabet field. Absent for a hash-only token (see sh); a source supplied only to verify the hash is not echoed.")]
    string? Source = null,
    [property: JsonPropertyName("sh")]
    [property: JsonPropertyOrder(3)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Lowercase hex source hash of a hash-only token. Absent when the source is embedded (see sr).")]
    string? SourceHash = null,
    [property: JsonPropertyName("st")]
    [property: JsonPropertyOrder(4)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Cumulative completed steps (one instruction each, including mark and end). Absent means 0.")]
    long Steps = 0,
    [property: JsonPropertyName("ic")]
    [property: JsonPropertyOrder(5)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Cumulative input characters consumed. Absent means 0.")]
    long InputConsumed = 0,
    [property: JsonPropertyName("cl")]
    [property: JsonPropertyOrder(6)]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Whether the input was declared complete. Absent means false.")]
    bool InputClosed = false);

/// <summary>
/// Whitespace machine state inside the state JSON envelope.
/// Null, zero, and empty collections are omitted.
/// </summary>
/// <param name="ProgramCounter">Next instruction index; omitted when zero.</param>
/// <param name="Stack">
/// Data stack as decimal strings (arbitrary precision), bottom
/// first; omitted when empty.
/// </param>
/// <param name="Heap">
/// Heap entries as [address, value] decimal-string pairs,
/// address ascending; omitted when empty.
/// </param>
/// <param name="CallStack">Return addresses, bottom first; omitted when empty.</param>
/// <param name="LastInstructionIndex">
/// Index of the last completed instruction, or null when none is
/// recorded (the initial state, or a token re-issued after
/// resuming without advancing). Zero is a real value here and is
/// written.
/// </param>
public sealed record WhitespaceStateJsonMachineState(
    [property: JsonPropertyName("pc")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Next instruction index. Absent means 0.")]
    int ProgramCounter = 0,
    [property: JsonPropertyName("s")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Data stack as decimal strings (arbitrary precision), bottom first. Absent means empty.")]
    IReadOnlyList<string>? Stack = null,
    [property: JsonPropertyName("h")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Heap entries as [address, value] decimal-string pairs, address ascending. Absent means empty.")]
    IReadOnlyList<IReadOnlyList<string>>? Heap = null,
    [property: JsonPropertyName("cs")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Call stack return addresses, bottom first. Absent means empty.")]
    IReadOnlyList<int>? CallStack = null,
    [property: JsonPropertyName("li")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Index of the last completed instruction. Absent means none is recorded (initial state, or re-issued after resuming without advancing); 0 is written when present.")]
    int? LastInstructionIndex = null);

/// <summary>
/// Source-generated JSON metadata for the state JSON form
/// (Native AOT safe).
/// </summary>
[JsonSerializable(typeof(WhitespaceStateJsonDocument))]
[JsonSerializable(typeof(WhitespaceStateJsonMachineState))]
sealed partial class WhitespaceStateJsonContext : JsonSerializerContext;

/// <summary>
/// Converts between Whitespace state tokens and their JSON form:
/// <see cref="TryDecode"/>/<see cref="TryGetState(string, out WhitespaceStateJsonDocument, out System.Collections.Generic.IReadOnlyList{WhitespaceStateJsonWarning}, System.Threading.CancellationToken)"/> decode a token
/// into a document, <see cref="TrySetState(string, out string, out System.Collections.Generic.IReadOnlyList{WhitespaceStateJsonWarning}, System.Threading.CancellationToken)"/>
/// turns a document back into a token.
/// Unlike resuming, a hash-only token needs no supplied source:
/// the state is shown with the source hash (<c>sh</c>) instead of
/// the source. A supplied source is verified against the token
/// (embedded source must match, hash must match) and also enables
/// the program-bound address checks; it is never echoed into the
/// document.
/// </summary>
public static partial class WhitespaceStateJson
{
    /// <summary>
    /// State JSON format version written as <c>v</c>. Independent
    /// of the binary state token version, so either can move
    /// without dragging the other.
    /// </summary>
    public const int FormatVersion = 1;

    /// <summary>Decodes a state token into the JSON document form.</summary>
    /// <param name="token">State token.</param>
    /// <param name="suppliedCanonicalSource">
    /// Optional canonical S/T/L source to verify against the token.
    /// </param>
    /// <param name="document">Decoded document on success.</param>
    /// <param name="error">Error detail on failure.</param>
    /// <param name="maxSourceLength">Maximum accepted source length.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Whether decoding succeeded.</returns>
    public static bool TryDecode(
        string token,
        string? suppliedCanonicalSource,
        [NotNullWhen(true)] out WhitespaceStateJsonDocument? document,
        out string error,
        int maxSourceLength = WhitespaceStateToken.MaxSourceLength,
        CancellationToken cancellationToken = default)
    {
        document = null;
        if (!WhitespaceStateToken.TryDecodeCore(
                token, suppliedCanonicalSource, requireSource: false,
                out var decoded, out error, maxSourceLength,
                cancellationToken))
            return false;
        var resume = decoded!.ResumeState;
        document = new WhitespaceStateJsonDocument(
            FormatVersion,
            (int)StateTokenLanguage.Whitespace,
            new WhitespaceStateJsonMachineState(
                resume.ProgramCounter,
                resume.Stack.Count == 0
                    ? null
                    : [.. resume.Stack.Select(
                        static value => value.ToString(CultureInfo.InvariantCulture))],
                resume.Heap.Count == 0
                    ? null
                    : [.. resume.Heap
                        .OrderBy(static entry => entry.Key)
                        .Select(static entry => (IReadOnlyList<string>)
                        [
                            entry.Key.ToString(CultureInfo.InvariantCulture),
                            entry.Value.ToString(CultureInfo.InvariantCulture),
                        ])],
                resume.CallStack.Count == 0 ? null : resume.CallStack,
                decoded.LastInstructionIndex < 0
                    ? null
                    : decoded.LastInstructionIndex),
            decoded.SourceEmbedded ? decoded.Source : null,
            decoded.SourceHash is null
                ? null
                : Convert.ToHexStringLower(decoded.SourceHash),
            resume.Steps,
            decoded.InputConsumed,
            decoded.InputClosed);
        return true;
    }

    /// <summary>
    /// Serializes a state JSON document to compact JSON (no
    /// insignificant whitespace, omitted defaults stay omitted).
    /// </summary>
    /// <param name="document">Document to serialize.</param>
    /// <returns>Compact JSON text.</returns>
    public static string Serialize(WhitespaceStateJsonDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return JsonSerializer.Serialize(
            document, WhitespaceStateJsonContext.Default.WhitespaceStateJsonDocument);
    }
}
