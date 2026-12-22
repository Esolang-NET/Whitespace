using Esolang.Whitespace.Parser;
using Esolang.Whitespace.Processor;

namespace Esolang.Whitespace.Interpreter.Step;

/// <summary>
/// Shared read-only state-token decoding core for the
/// dotnet-whitespace CLI <c>state</c> subcommand and the MCP
/// <c>whitespace_state</c> tool: one result shape, one set of
/// semantics. The token's embedded source is always canonical
/// S/T/L, so no alphabet is needed to decode it; the alphabet
/// only describes an optional supplied source, which is verified
/// against the token by canonical form (any alphabet works) and
/// is never echoed into the result. A hash-only token decodes
/// without a supplied source, showing the source hash instead.
/// </summary>
static class WhitespaceStateEngine
{
    internal static WhitespaceStateResult InvalidState(string error)
        => new("invalid_request", error, null);

    internal static WhitespaceStateResult ReadState(
        string? source,
        WhitespaceAlphabet alphabet,
        string state,
        CancellationToken cancellationToken)
    {
        string? canonical = null;
        if (source is not null)
        {
            try
            {
                canonical = WhitespaceParser.Parse(source, alphabet).CanonicalSource;
            }
            catch (WhitespaceParseException ex)
            {
                return new WhitespaceStateResult("parse_error", ex.Message, null);
            }
        }
        return WhitespaceStateJson.TryDecode(
                state, canonical, out var document, out var error,
                cancellationToken: cancellationToken)
            ? new WhitespaceStateResult("completed", null, document)
            : InvalidState(error);
    }
}
