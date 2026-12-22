using Esolang.Processor;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Esolang.Whitespace.Processor;

/// <summary>
/// Read-only JSON form of a decoded Whitespace state token: a
/// compact envelope shared in shape with the other Esolang-NET
/// languages, plus the Whitespace machine state under
/// <c>x</c>. Keys are one or two characters and null, false, zero,
/// and empty collections are omitted, so an absent key reads as
/// that default. The form is for inspection (debugging, logging);
/// it is not an input format and cannot be turned back into a
/// token.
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
public sealed record WhitespaceStateJsonDocument(
    [property: JsonPropertyName("v")]
    [property: Description("State JSON format version (1).")]
    int FormatVersion,
    [property: JsonPropertyName("lg")]
    [property: Description("Language tag: 4 for Whitespace (1 Brainfuck, 2 Piet, 3 Funge-98).")]
    int Language,
    [property: JsonPropertyName("sr")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Embedded source in canonical visible S/T/L notation. Whitespace tokens always embed this canonical form whatever alphabet the program was written in, so there is no syntax/alphabet field. Absent for a hash-only token (see sh); a source supplied only to verify the hash is not echoed.")]
    string? Source,
    [property: JsonPropertyName("sh")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Lowercase hex source hash of a hash-only token. Absent when the source is embedded (see sr).")]
    string? SourceHash,
    [property: JsonPropertyName("st")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Cumulative completed steps (one instruction each, including mark and end). Absent means 0.")]
    long Steps,
    [property: JsonPropertyName("ic")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Cumulative input characters consumed. Absent means 0.")]
    long InputConsumed,
    [property: JsonPropertyName("cl")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Whether the input was declared complete. Absent means false.")]
    bool InputClosed,
    [property: JsonPropertyName("x")]
    [property: Description("Whitespace machine state: pc, s, h, cs, li (see the nested schema).")]
    WhitespaceStateJsonMachineState State);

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
/// Index of the last completed instruction, or null when no step
/// had completed. Zero is a real value here and is written.
/// </param>
public sealed record WhitespaceStateJsonMachineState(
    [property: JsonPropertyName("pc")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Next instruction index. Absent means 0.")]
    int ProgramCounter,
    [property: JsonPropertyName("s")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Data stack as decimal strings (arbitrary precision), bottom first. Absent means empty.")]
    IReadOnlyList<string>? Stack,
    [property: JsonPropertyName("h")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Heap entries as [address, value] decimal-string pairs, address ascending. Absent means empty.")]
    IReadOnlyList<IReadOnlyList<string>>? Heap,
    [property: JsonPropertyName("cs")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Call stack return addresses, bottom first. Absent means empty.")]
    IReadOnlyList<int>? CallStack,
    [property: JsonPropertyName("li")]
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [property: Description("Index of the last completed instruction. Absent means no step had completed; 0 is written when present.")]
    int? LastInstructionIndex);

/// <summary>
/// Source-generated JSON metadata for the state JSON form
/// (Native AOT safe).
/// </summary>
[JsonSerializable(typeof(WhitespaceStateJsonDocument))]
[JsonSerializable(typeof(WhitespaceStateJsonMachineState))]
sealed partial class WhitespaceStateJsonContext : JsonSerializerContext;

/// <summary>
/// Decodes a Whitespace state token into its read-only JSON form.
/// Unlike resuming, a hash-only token needs no supplied source:
/// the state is shown with the source hash (<c>sh</c>) instead of
/// the source. A supplied source is verified against the token
/// (embedded source must match, hash must match) and also enables
/// the program-bound address checks; it is never echoed into the
/// document.
/// </summary>
public static class WhitespaceStateJson
{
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
        out WhitespaceStateJsonDocument? document,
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
            StateTokenFormat.CurrentVersion,
            (int)StateTokenLanguage.Whitespace,
            decoded.SourceEmbedded ? decoded.Source : null,
            decoded.SourceHash is null
                ? null
                : Convert.ToHexStringLower(decoded.SourceHash),
            resume.Steps,
            decoded.InputConsumed,
            decoded.InputClosed,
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
                    : decoded.LastInstructionIndex));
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
