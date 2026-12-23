using Esolang.Whitespace.Interpreter.Step;
using Esolang.Whitespace.Parser;
using Esolang.Whitespace.Processor;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Esolang.Whitespace.Interpreter.Mcp;

/// <summary>
/// Source-generated JSON metadata for the MCP tool surface (Native AOT safe).
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(WhitespaceCustomAlphabet))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(int?))]
[JsonSerializable(typeof(long?))]
[JsonSerializable(typeof(bool?))]
sealed partial class WhitespaceMcpJsonContext : JsonSerializerContext;

/// <summary>
/// A custom Whitespace alphabet: the three token strings that stand
/// for Space, Tab, and Linefeed in source text. Tokens must be
/// non-empty and pairwise distinct; multi-character tokens are
/// allowed and resolved by longest match while tokenizing, and
/// characters that do not start a token are comments. An alphabet is
/// only an encoding at the parse boundary, not part of a program's
/// identity: state tokens embed canonical S/T/L source, so a program
/// written in a custom alphabet resumes from its token with no
/// alphabet argument at all.
/// </summary>
/// <param name="Space">Token standing for Space.</param>
/// <param name="Tab">Token standing for Tab.</param>
/// <param name="Linefeed">Token standing for Linefeed.</param>
public sealed record WhitespaceCustomAlphabet(
    [property: JsonPropertyName("space")]
    [property: Description("Token standing for Space. Non-empty, distinct from tab and linefeed, at most 1024 characters.")]
    string? Space,
    [property: JsonPropertyName("tab")]
    [property: Description("Token standing for Tab. Non-empty, distinct from space and linefeed, at most 1024 characters.")]
    string? Tab,
    [property: JsonPropertyName("linefeed")]
    [property: Description("Token standing for Linefeed. Non-empty, distinct from space and tab, at most 1024 characters.")]
    string? Linefeed);

/// <summary>
/// MCP tools exposed by <c>dotnet-whitespace-mcp</c>.
/// </summary>
[McpServerToolType]
public static class WhitespaceMcpTools
{
    /// <summary>Default maximum number of executed instructions.</summary>
    public const long DefaultMaxSteps = 10_000_000;
    /// <summary>Server-side cap for the maximum number of executed instructions.</summary>
    public const long MaxStepsCap = 100_000_000;
    /// <summary>Default execution timeout in milliseconds.</summary>
    public const int DefaultTimeoutMs = 5_000;
    /// <summary>Server-side cap for the execution timeout in milliseconds.</summary>
    public const int TimeoutMsCap = 30_000;
    /// <summary>Default maximum number of output bytes returned.</summary>
    public const int DefaultMaxOutputBytes = 65_536;
    /// <summary>Server-side cap for the maximum number of output bytes returned.</summary>
    public const int MaxOutputBytesCap = 1_048_576;
    /// <summary>Maximum accepted source length in characters.</summary>
    public const int MaxSourceLength = 1_000_000;
    /// <summary>Maximum accepted input length in characters.</summary>
    public const int MaxInputLength = 65_536;
    /// <summary>Maximum accepted state token length in characters.</summary>
    public const int MaxStateTokenLength = 1_000_000;
    /// <summary>Maximum accepted custom alphabet token length in characters.</summary>
    public const int MaxAlphabetTokenLength = 1_024;
    /// <summary>Default total step count for <c>whitespace_step</c>.</summary>
    public const long DefaultSteps = WhitespaceStepEngine.DefaultSteps;
    /// <summary>Default incremental step count when resuming from a state token.</summary>
    public const long DefaultAdvanceSteps = WhitespaceStepEngine.DefaultAdvanceSteps;
    /// <summary>
    /// Maximum number of stack values, heap entries, and return
    /// addresses included in a <c>whitespace_step</c> state.
    /// </summary>
    public const int MaxStateElements = WhitespaceStepEngine.MaxStateElements;
    /// <summary>Server-side data-stack depth limit.</summary>
    public const int MaxStackDepth = 1_000_000;
    /// <summary>Server-side heap entry count limit.</summary>
    public const int MaxHeapEntries = 1_000_000;
    /// <summary>Server-side call-stack depth limit.</summary>
    public const int MaxCallStackDepth = 1_000_000;
    /// <summary>
    /// Server-side limit on a stack/heap integer's two's-complement
    /// byte length, bounding arbitrary-precision growth.
    /// </summary>
    public const int MaxIntegerBytes = 65_536;

    /// <summary>Format name for raw space/tab/linefeed source.</summary>
    public const string RawFormat = "raw";
    /// <summary>Format name for visible S/T/L source.</summary>
    public const string StlFormat = "stl";
    /// <summary>Format name for visible symbol (\u2423/\u21e5/\u23ce) source.</summary>
    public const string SymbolsFormat = "symbols";
    /// <summary>Format name selecting the custom <c>alphabet</c> object.</summary>
    public const string CustomFormat = "custom";

    // Finite resource limits for untrusted programs, applied to
    // every execution this server runs (fresh or resumed). Exceeding
    // one is a runtime_error at the offending instruction; the CLI
    // runs without these limits, and a token issued here still
    // resumes there (and vice versa, subject to these limits).
    // Internal so tests can assert every cap is wired into the
    // options object the integer-size limit test proves reaches the
    // engine, without running a loop up to a 1,000,000 cap.
    internal static readonly WhitespaceProcessorOptions ResourceLimits = new()
    {
        MaxStackDepth = MaxStackDepth,
        MaxHeapEntries = MaxHeapEntries,
        MaxCallStackDepth = MaxCallStackDepth,
        MaxIntegerBytes = MaxIntegerBytes,
    };

    /// <summary>
    /// Runs a Whitespace program once (one-shot, no session) and
    /// returns its output, or resumes from a state token and runs
    /// from there.
    /// </summary>
    /// <param name="source">Whitespace source code in the alphabet selected by <paramref name="format"/>/<paramref name="alphabet"/> (raw space/tab/linefeed by default). Optional when <paramref name="state"/> embeds the source; required and hash-checked for hash-only tokens, and must match an embedded source (by canonical S/T/L form, in any alphabet) when supplied.</param>
    /// <param name="format">"raw" (default), "stl", "symbols", or "custom" (with <paramref name="alphabet"/>). Only describes <paramref name="source"/>; it need not match the alphabet a resumed token was issued from.</param>
    /// <param name="alphabet">Custom alphabet object with space/tab/linefeed token strings; pass with <paramref name="format"/> omitted or "custom".</param>
    /// <param name="input">Optional input text. Character input consumes one character, number input one newline-terminated decimal line. The input is always declared complete for this call: reads past the end store NUL (character) or zero (number). When resuming, pass only the input beyond the previous result's inputConsumed, re-supplying any unconsumed remainder.</param>
    /// <param name="maxSteps">Maximum instructions executed by this call (default 10000000, capped at 100000000), including when resuming from <paramref name="state"/>.</param>
    /// <param name="timeoutMs">Execution timeout in milliseconds (default 5000, capped at 30000).</param>
    /// <param name="maxOutputBytes">Maximum output bytes returned by this call (default 65536, capped at 1048576).</param>
    /// <param name="state">State token from an earlier <c>whitespace_step</c> or <c>whitespace_run</c> result (or the dotnet-whitespace CLI); resumes execution from that state instead of starting over.</param>
    /// <param name="includeStateSource">Whether a state token issued by this call embeds the source (default true, inheriting the incoming token's form when resuming); when false it carries only a source hash and resuming requires passing <paramref name="source"/> again.</param>
    /// <param name="cancellationToken">Cancellation token supplied by the MCP host.</param>
    /// <returns>The structured run result.</returns>
    [McpServerTool(
        Name = "whitespace_run",
        Title = "Run Whitespace",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(WhitespaceRunResult))]
    [Description("Run a Whitespace program and return its output. " +
        "Source is raw space/tab/linefeed by default (format \"raw\"); pass format \"stl\" for visible S/T/L notation, " +
        "\"symbols\" for visible \u2423/\u21e5/\u23ce, or an alphabet object {space, tab, linefeed} of custom token strings " +
        "(format omitted or \"custom\"). Characters that do not start an alphabet token are comments. " +
        "An alphabet is only an encoding, not program identity: state tokens embed canonical S/T/L source, so a token " +
        "issued from any alphabet resumes with no format/alphabet argument, and a source supplied when resuming may " +
        "use any alphabet as long as its canonical form matches the token. " +
        "Without state, source is required and execution starts from the beginning. " +
        "With state (a stateToken from an earlier whitespace_step or whitespace_run result, or from the " +
        "dotnet-whitespace CLI), execution resumes from that exact state and runs for up to maxSteps more " +
        "instructions in this call; source may be omitted when the token embeds it, a hash-only token requires the " +
        "same source again (hash-checked), and a supplied source that does not match the token is invalid_request. " +
        "Input is supplied up front and always declared complete in whitespace_run: character input consumes one " +
        "character (one UTF-16 code unit) and stores its code, number input consumes one newline-terminated line " +
        "and stores the decimal integer (arbitrary precision); reads past the end store NUL or zero respectively. " +
        "When resuming, input starts at the previous result's inputConsumed offset (the unconsumed remainder plus " +
        "any appended input; the token does not store unconsumed input), and input cannot be appended to a token " +
        "issued with the input closed. Output is the full output without state and only this call's increment " +
        "with state; character output is the Unicode character for the popped value, number output is decimal " +
        "digits followed by a newline. Steps and inputConsumed are cumulative across resumes; one step is one " +
        "instruction, including mark and end. Continuable results (step_limit, timeout, runtime_error) carry a " +
        "fresh stateToken for resuming in whitespace_run or whitespace_step; completed results do not, and " +
        "output_limit results carry none either because outputText already contains a prefix of the incomplete " +
        "step's output (use whitespace_step for a resumable output_limit stop, or re-run with a larger " +
        "maxOutputBytes). Execution is bounded by maxSteps, timeoutMs, and maxOutputBytes (server-side caps " +
        "apply), plus resource limits of 1000000 stack values, heap entries, and call-stack depth and 65536-byte " +
        "integers (exceeding one is runtime_error). Check the status field of the result for the outcome; " +
        "outcomes including invalid_request do not set the MCP isError flag.")]
    public static async Task<WhitespaceRunResult> RunAsync(
        [Description("Whitespace source code in the alphabet selected by format/alphabet (raw space/tab/linefeed by default). At most 1000000 characters. Required unless state embeds the source; when state carries only a source hash, source is required and must match the hash, and a supplied source must match an embedded source by canonical S/T/L form (any alphabet).")] string? source = null,
        [Description("Source alphabet: \"raw\" (default, space/tab/linefeed), \"stl\" (visible S/T/L), \"symbols\" (visible \u2423/\u21e5/\u23ce), or \"custom\" together with the alphabet object. Only describes the supplied source; when resuming it need not match the alphabet the token was issued from.")] string? format = null,
        [Description("Custom alphabet object {space, tab, linefeed} of token strings standing for Space, Tab, and Linefeed. Pass with format omitted or \"custom\". Tokens must be non-empty, pairwise distinct, and at most 1024 characters each; multi-character tokens are allowed (longest match wins).")] WhitespaceCustomAlphabet? alphabet = null,
        [Description("Optional input text (at most 65536 characters). Character input consumes one character (one UTF-16 code unit); number input consumes one newline-terminated decimal line. Input given to whitespace_run is always declared complete: reads past the end store NUL (character) or zero (number). When resuming from state, pass the input starting at the previous result's inputConsumed offset: the unconsumed remainder plus any appended input. Input cannot be appended when the token was issued with the input closed.")] string? input = null,
        [Description("Maximum instructions executed by this call, including when resuming from state. One step is one instruction, including mark and end. Default 10000000, capped at 100000000. The reported steps count is cumulative across resumes.")] long? maxSteps = null,
        [Description("Execution timeout in milliseconds, including source parsing and state token decoding. Default 5000, capped at 30000.")] int? timeoutMs = null,
        [Description("Maximum output bytes returned by this call, counted as UTF-8 bytes. Default 65536, capped at 1048576.")] int? maxOutputBytes = null,
        [Description("State token (stateToken) from an earlier whitespace_step or whitespace_run result, or from the dotnet-whitespace CLI. When given, execution resumes from that state instead of starting over. The token is opaque, at most 1000000 characters, and must be passed back unchanged.")] string? state = null,
        [Description("Whether a stateToken issued by this call embeds the source (canonical S/T/L), so resuming needs no source. Default true, inheriting the incoming token's form when resuming. When false, the token carries only a source hash (smaller) and resuming requires passing the same source again, in any alphabet.")] bool? includeStateSource = null,
        CancellationToken cancellationToken = default)
    {
        if (source is not null && source.Length > MaxSourceLength)
            return WhitespaceStepEngine.InvalidRun($"source must be at most {MaxSourceLength} characters.");
        if (input is not null && input.Length > MaxInputLength)
            return WhitespaceStepEngine.InvalidRun($"input must be at most {MaxInputLength} characters.");
        if (state is not null && state.Length > MaxStateTokenLength)
            return WhitespaceStepEngine.InvalidRun($"state must be at most {MaxStateTokenLength} characters.");
        if (maxSteps is <= 0 || timeoutMs is <= 0 || maxOutputBytes is <= 0)
            return WhitespaceStepEngine.InvalidRun("maxSteps, timeoutMs, and maxOutputBytes must be positive when specified.");
        if (!TryResolveAlphabet(format, alphabet, out var resolvedAlphabet, out var alphabetError))
            return WhitespaceStepEngine.InvalidRun(alphabetError);
        if (state is null && source is null)
            return WhitespaceStepEngine.InvalidRun("source is required when state is not specified.");

        var effectiveMaxSteps = Math.Min(maxSteps ?? DefaultMaxSteps, MaxStepsCap);
        var effectiveTimeoutMs = Math.Min(timeoutMs ?? DefaultTimeoutMs, TimeoutMsCap);
        var effectiveMaxOutputBytes = Math.Min(maxOutputBytes ?? DefaultMaxOutputBytes, MaxOutputBytesCap);

        // The processor loop never yields for non-I/O instructions, so run it on a
        // worker thread to keep the MCP transport responsive to cancellation.
        return await Task.Run(
            () => WhitespaceStepEngine.RunAsync(
                source, resolvedAlphabet, input ?? string.Empty,
                effectiveMaxSteps, effectiveTimeoutMs,
                effectiveMaxOutputBytes, state, includeStateSource,
                ResourceLimits, cancellationToken),
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Executes a Whitespace program up to a total step count
    /// (stateless re-execution), or resumes incrementally from a state
    /// token issued by an earlier call, and returns the machine state
    /// at the stop point.
    /// </summary>
    /// <param name="source">Whitespace source code in the alphabet selected by <paramref name="format"/>/<paramref name="alphabet"/> (raw by default). Optional when <paramref name="state"/> embeds the source; required and hash-checked for hash-only tokens, and must match an embedded source (by canonical form, in any alphabet) when supplied.</param>
    /// <param name="format">"raw" (default), "stl", "symbols", or "custom" (with <paramref name="alphabet"/>). Only describes <paramref name="source"/>.</param>
    /// <param name="alphabet">Custom alphabet object with space/tab/linefeed token strings; pass with <paramref name="format"/> omitted or "custom".</param>
    /// <param name="input">Input text: the full input when re-executing, or, when resuming from <paramref name="state"/>, the input starting at the previous result's <c>inputConsumed</c> offset (the unconsumed remainder plus any appended input; after <c>waiting_input</c> everything was consumed, so just the appended input).</param>
    /// <param name="steps">Total step count to reach (default 1000, capped at 100000000; 0 observes the initial state). Mutually exclusive with <paramref name="state"/>.</param>
    /// <param name="inputClosed">Whether the input is complete; when true, reads past the end store NUL/zero instead of waiting.</param>
    /// <param name="timeoutMs">Execution timeout in milliseconds (default 5000, capped at 30000).</param>
    /// <param name="maxOutputBytes">Maximum output bytes returned (default 65536, capped at 1048576).</param>
    /// <param name="state">State token from an earlier <c>whitespace_step</c> or <c>whitespace_run</c> result (or the dotnet-whitespace CLI); resumes incrementally from that state.</param>
    /// <param name="advanceSteps">Incremental step count when resuming from <paramref name="state"/> (default 1000, capped at 100000000).</param>
    /// <param name="includeStateSource">Whether the issued state token embeds the source (default true, inheriting the incoming token's form when resuming); when false it carries only a source hash and resuming requires passing <paramref name="source"/> again.</param>
    /// <param name="cancellationToken">Cancellation token supplied by the MCP host.</param>
    /// <returns>The structured step result.</returns>
    [McpServerTool(
        Name = "whitespace_step",
        Title = "Step Whitespace",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(WhitespaceStepResult))]
    [Description("Execute a Whitespace program up to a step count and return the machine state " +
        "(program counter, next and last instruction, stack, heap, and call stack) at that point, for debugging. " +
        "Source is raw space/tab/linefeed by default (format \"raw\"); pass format \"stl\" for visible S/T/L notation, " +
        "\"symbols\" for visible \u2423/\u21e5/\u23ce, or an alphabet object {space, tab, linefeed} of custom token strings " +
        "(format omitted or \"custom\"). An alphabet is only an encoding, not program identity: state tokens embed " +
        "canonical S/T/L source, so tokens resume with no format/alphabet argument and a source supplied when " +
        "resuming may use any alphabet whose canonical form matches. " +
        "The server is stateless and offers two ways to advance. " +
        "Without state, every call re-executes from the beginning up to the total steps count: " +
        "increase steps to advance, decrease it to go back, pass the full input text each time, " +
        "and output is the full output from the start. " +
        "With state (a stateToken from an earlier whitespace_step or whitespace_run result, or from the " +
        "dotnet-whitespace CLI), execution resumes incrementally from that exact state for advanceSteps more " +
        "steps: input starts at the previous result's inputConsumed offset (the unconsumed remainder plus any " +
        "appended input), output is only what this call produced, and source may be omitted when the token " +
        "embeds it. steps and state are mutually exclusive. " +
        "Continuable results (paused, waiting_input, timeout, output_limit, runtime_error) carry a fresh " +
        "stateToken; completed results do not. " +
        "If the program needs more input than supplied, status is waiting_input (waitingForInput.kind is \"char\" " +
        "or \"number\"; an unterminated number line also waits) unless inputClosed is true, in which case reads " +
        "past the end store NUL or zero as in whitespace_run. The inputClosed declaration is stored in the issued " +
        "token once the input was fully consumed, so resuming keeps it closed and cannot append more input. " +
        "Stack and heap values are decimal strings (arbitrary precision), truncated to 256 entries each with " +
        "stackTruncated/heapTruncated/callStackTruncated reporting omissions. " +
        "Execution is bounded by steps or advanceSteps, timeoutMs, and maxOutputBytes (server-side caps apply), " +
        "plus resource limits of 1000000 stack values, heap entries, and call-stack depth and 65536-byte " +
        "integers (exceeding one is runtime_error). One step is one instruction, including mark and end. " +
        "Check the status field of the result for the outcome; outcomes including invalid_request do not set " +
        "the MCP isError flag.")]
    public static async Task<WhitespaceStepResult> StepAsync(
        [Description("Whitespace source code in the alphabet selected by format/alphabet (raw space/tab/linefeed by default). At most 1000000 characters. Required unless state embeds the source; when state carries only a source hash, source is required and must match the hash, and a supplied source must match an embedded source by canonical S/T/L form (any alphabet).")] string? source = null,
        [Description("Source alphabet: \"raw\" (default, space/tab/linefeed), \"stl\" (visible S/T/L), \"symbols\" (visible \u2423/\u21e5/\u23ce), or \"custom\" together with the alphabet object. Only describes the supplied source; when resuming it need not match the alphabet the token was issued from.")] string? format = null,
        [Description("Custom alphabet object {space, tab, linefeed} of token strings standing for Space, Tab, and Linefeed. Pass with format omitted or \"custom\". Tokens must be non-empty, pairwise distinct, and at most 1024 characters each; multi-character tokens are allowed (longest match wins).")] WhitespaceCustomAlphabet? alphabet = null,
        [Description("Input text (at most 65536 characters). Character input consumes one character (one UTF-16 code unit); number input consumes one newline-terminated decimal line. Without state, pass the whole input on every call. With state, pass the input starting at the previous result's inputConsumed offset: the unconsumed remainder plus any appended input (after waiting_input everything was consumed, so just the appended input). The token does not store unconsumed input.")] string? input = null,
        [Description("Total step count to reach from the start (re-execution form). One step is one instruction, including mark and end. Default 1000, capped at 100000000. Zero observes the initial state. Mutually exclusive with state; use advanceSteps when resuming.")] long? steps = null,
        [Description("Declare the input complete. When true, reads past the end store NUL (character) or zero (number) and an unterminated final number line is read as-is; when false or omitted, exhausting the input stops with status waiting_input. The declaration is stored in the issued stateToken once the input was fully consumed, so resuming keeps the input closed and cannot append more input.")] bool? inputClosed = null,
        [Description("Execution timeout in milliseconds, including source parsing and state token decoding. Default 5000, capped at 30000.")] int? timeoutMs = null,
        [Description("Maximum output bytes returned by this call, counted as UTF-8 bytes. Default 65536, capped at 1048576.")] int? maxOutputBytes = null,
        [Description("State token (stateToken) from an earlier whitespace_step or whitespace_run result, or from the dotnet-whitespace CLI. When given, execution resumes incrementally from that state instead of re-executing from the start. The token is opaque, at most 1000000 characters, and must be passed back unchanged.")] string? state = null,
        [Description("Incremental step count to advance when resuming from state. One step is one instruction, including mark and end. Default 1000, capped at 100000000. Zero observes the resumed state. Only valid together with state.")] long? advanceSteps = null,
        [Description("Whether the stateToken issued by this call embeds the source (canonical S/T/L), so resuming needs no source. Default true, inheriting the incoming token's form when resuming. When false, the token carries only a source hash (smaller) and resuming requires passing the same source again, in any alphabet.")] bool? includeStateSource = null,
        CancellationToken cancellationToken = default)
    {
        // Shallow validation that does not need the token decoded;
        // requestedSteps here is the clamped steps/advanceSteps value
        // alone, as documented for early invalid_request results.
        var shallowRequested = steps is not null || state is null
            ? Math.Clamp(steps ?? DefaultSteps, 0, MaxStepsCap)
            : Math.Clamp(advanceSteps ?? DefaultAdvanceSteps, 0, MaxStepsCap);
        if (state is not null && steps is not null)
            return WhitespaceStepEngine.InvalidStep(
                "steps and state are mutually exclusive: pass steps to re-execute from the start, or state with advanceSteps to resume.",
                shallowRequested);
        if (state is null && advanceSteps is not null)
            return WhitespaceStepEngine.InvalidStep(
                "advanceSteps is only valid together with state.",
                shallowRequested);
        if (steps is < 0 || advanceSteps is < 0
            || timeoutMs is <= 0 || maxOutputBytes is <= 0)
            return WhitespaceStepEngine.InvalidStep(
                "steps and advanceSteps must not be negative, and timeoutMs and maxOutputBytes must be positive when specified.",
                shallowRequested);
        if (source is not null && source.Length > MaxSourceLength)
            return WhitespaceStepEngine.InvalidStep(
                $"source must be at most {MaxSourceLength} characters.",
                shallowRequested);
        if (input is not null && input.Length > MaxInputLength)
            return WhitespaceStepEngine.InvalidStep(
                $"input must be at most {MaxInputLength} characters.",
                shallowRequested);
        if (state is not null && state.Length > MaxStateTokenLength)
            return WhitespaceStepEngine.InvalidStep(
                $"state must be at most {MaxStateTokenLength} characters.",
                shallowRequested);
        if (!TryResolveAlphabet(format, alphabet, out var resolvedAlphabet, out var alphabetError))
            return WhitespaceStepEngine.InvalidStep(alphabetError, shallowRequested);
        if (state is null && source is null)
            return WhitespaceStepEngine.InvalidStep(
                "source is required when state is not specified.",
                shallowRequested);

        var effectiveTimeoutMs = Math.Min(timeoutMs ?? DefaultTimeoutMs, TimeoutMsCap);
        var effectiveMaxOutputBytes = Math.Min(maxOutputBytes ?? DefaultMaxOutputBytes, MaxOutputBytesCap);

        // As in RunAsync, keep the transport responsive to cancellation.
        return await Task.Run(
            () => WhitespaceStepEngine.StepAsync(
                source, resolvedAlphabet, input ?? string.Empty,
                state is null ? shallowRequested : null,
                state is null ? null : shallowRequested,
                inputClosed ?? false, effectiveTimeoutMs,
                effectiveMaxOutputBytes, state, includeStateSource,
                ResourceLimits, cancellationToken),
            CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>
    /// Decodes a state token into its compact JSON form without
    /// executing anything. Read-only: this server has no reverse
    /// (JSON to token) tool.
    /// </summary>
    /// <param name="state">State token to decode.</param>
    /// <param name="source">Optional source to verify against the token, in the alphabet selected by <paramref name="format"/>/<paramref name="alphabet"/>; verified by canonical S/T/L form and never echoed.</param>
    /// <param name="format">"raw" (default), "stl", "symbols", or "custom" (with <paramref name="alphabet"/>). Only describes <paramref name="source"/>; the token itself needs no format because its embedded source is always canonical S/T/L.</param>
    /// <param name="alphabet">Custom alphabet object with space/tab/linefeed token strings; pass with <paramref name="format"/> omitted or "custom".</param>
    /// <param name="cancellationToken">Cancellation token supplied by the MCP host.</param>
    /// <returns>The structured state result.</returns>
    [McpServerTool(
        Name = "whitespace_state",
        Title = "Inspect Whitespace State Token",
        ReadOnly = true,
        Destructive = false,
        Idempotent = true,
        OpenWorld = false,
        UseStructuredContent = true,
        OutputSchemaType = typeof(WhitespaceStateResult))]
    [Description("Decode a Whitespace state token (stateToken from whitespace_step/whitespace_run, or from the " +
        "dotnet-whitespace CLI state subcommand) into its contents as compact JSON, without executing anything. " +
        "Use it to inspect what a token holds: cumulative steps and input consumption, whether the input was " +
        "declared complete, the embedded source or its hash, and the machine state (program counter, stack, " +
        "heap, call stack, last completed instruction). The state document uses short keys and omits null, " +
        "false, zero, and empty values, so an absent key reads as that default: v format version, lg language " +
        "tag (4 for Whitespace), sr embedded source or sh hex source hash, st steps, ic input consumed, " +
        "cl input closed, x machine state (pc next instruction index, s data stack as decimal strings bottom " +
        "first, h heap [address, value] decimal-string pairs address ascending, cs call stack return addresses " +
        "bottom first, li last completed instruction index; li absent means none is recorded, and li 0 is " +
        "written when present). Stack and heap integers are decimal strings (arbitrary precision). " +
        "The embedded source (sr) is always canonical visible S/T/L notation whatever alphabet the program was " +
        "written in, so the document carries no syntax/alphabet field and decoding needs no format argument. " +
        "The format/alphabet arguments only describe the optional source argument, which is verified against " +
        "the token by canonical form (any alphabet works), enables the program-bound address checks, and is " +
        "never echoed: a hash-only token still reports sh, not sr, even when a matching source is supplied. " +
        "A hash-only token decodes without source, showing sh instead of sr. This tool is read-only " +
        "inspection: the MCP server has no reverse tool, and the JSON document cannot be resumed from " +
        "directly (the dotnet-whitespace CLI state --from-json can turn a document that embeds sr and " +
        "is not a completed state back into a token; hash-only documents and completed states are " +
        "refused there). " +
        "Check the status field of the result for the outcome (completed, invalid_request, or parse_error for an " +
        "unparsable supplied source); outcomes including invalid_request do not set the MCP isError flag.")]
    public static async Task<WhitespaceStateResult> StateAsync(
        [Description("State token (stateToken) from an earlier whitespace_step or whitespace_run result, or from the dotnet-whitespace CLI. The token is opaque, at most 1000000 characters, and must be passed back unchanged.")] string state,
        [Description("Optional Whitespace source text to verify against the token, in the alphabet selected by format/alphabet (raw space/tab/linefeed by default). At most 1000000 characters. Verified by canonical S/T/L form (any alphabet) and never echoed in the result; omit it to decode the token as-is, including hash-only tokens.")] string? source = null,
        [Description("Source alphabet for the optional source argument only: \"raw\" (default, space/tab/linefeed), \"stl\" (visible S/T/L), \"symbols\" (visible \u2423/\u21e5/\u23ce), or \"custom\" together with the alphabet object. It never describes the token, whose embedded source is always canonical S/T/L.")] string? format = null,
        [Description("Custom alphabet object {space, tab, linefeed} of token strings standing for Space, Tab, and Linefeed, describing the optional source argument. Pass with format omitted or \"custom\". Tokens must be non-empty, pairwise distinct, and at most 1024 characters each; multi-character tokens are allowed (longest match wins).")] WhitespaceCustomAlphabet? alphabet = null,
        CancellationToken cancellationToken = default)
    {
        // A crafted call can still pass null for the required
        // argument; report it instead of throwing.
        if (state is null)
            return WhitespaceStateEngine.InvalidState("state is required.");
        if (state.Length > MaxStateTokenLength)
            return WhitespaceStateEngine.InvalidState(
                $"state must be at most {MaxStateTokenLength} characters.");
        if (source is not null && source.Length > MaxSourceLength)
            return WhitespaceStateEngine.InvalidState(
                $"source must be at most {MaxSourceLength} characters.");
        if (!TryResolveAlphabet(format, alphabet, out var resolvedAlphabet, out var alphabetError))
            return WhitespaceStateEngine.InvalidState(alphabetError);

        // Decoding is CPU-bound like execution; keep the transport
        // responsive to cancellation.
        return await Task.Run(
            () => WhitespaceStateEngine.ReadState(
                source, resolvedAlphabet, state, cancellationToken),
            CancellationToken.None).ConfigureAwait(false);
    }

    // Resolves the format/alphabet arguments to an alphabet. The
    // alphabet only describes the supplied source text; a resumed
    // token's program is already canonical, so no format has to
    // match the token. Internal so tests can cover the matrix
    // without going through a tool call.
    internal static bool TryResolveAlphabet(
        string? format,
        WhitespaceCustomAlphabet? alphabet,
        out WhitespaceAlphabet resolved,
        out string error)
    {
        resolved = WhitespaceAlphabet.Raw;
        error = string.Empty;
        var normalizedFormat = format?.Trim().ToLowerInvariant();
        if (normalizedFormat is "")
            normalizedFormat = null;
        if (alphabet is not null)
        {
            if (normalizedFormat is not null and not CustomFormat)
            {
                error = "format and alphabet cannot be combined; omit format or pass \"custom\" with the alphabet object.";
                return false;
            }
            if (alphabet.Space is null || alphabet.Tab is null || alphabet.Linefeed is null)
            {
                error = "alphabet requires space, tab, and linefeed tokens.";
                return false;
            }
            if (alphabet.Space.Length > MaxAlphabetTokenLength
                || alphabet.Tab.Length > MaxAlphabetTokenLength
                || alphabet.Linefeed.Length > MaxAlphabetTokenLength)
            {
                error = $"alphabet tokens must be at most {MaxAlphabetTokenLength} characters.";
                return false;
            }
            try
            {
                resolved = WhitespaceAlphabet.Create(
                    alphabet.Space, alphabet.Tab, alphabet.Linefeed);
            }
            catch (ArgumentException ex)
            {
                error = $"Invalid custom alphabet: {ex.Message}";
                return false;
            }
            return true;
        }
        switch (normalizedFormat)
        {
            case null or RawFormat:
                resolved = WhitespaceAlphabet.Raw;
                return true;
            case StlFormat:
                resolved = WhitespaceAlphabet.Stl;
                return true;
            case SymbolsFormat:
                resolved = WhitespaceAlphabet.Symbols;
                return true;
            case CustomFormat:
                error = "format \"custom\" requires the alphabet object with space, tab, and linefeed tokens.";
                return false;
            default:
                error = "format must be \"raw\", \"stl\", \"symbols\", or \"custom\".";
                return false;
        }
    }
}

/// <summary>
/// Hosts the Whitespace MCP server over stdio.
/// </summary>
public static class WhitespaceMcpServer
{
    /// <summary>
    /// Runs the MCP server on stdin/stdout until the client disconnects or
    /// <paramref name="cancellationToken"/> is cancelled. Nothing is written to
    /// stdout except MCP protocol messages.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Process exit code.</returns>
    // Stdio entry point: binds the server to this process's stdin/stdout,
    // so it cannot run in-process without hijacking the test runner's
    // stdio. The server loop itself is covered through the internal
    // RunAsync(ITransport, ...) overload over pipe transports.
    [ExcludeFromCodeCoverage]
    public static async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        var options = CreateOptions();
        var transport = new StdioServerTransport(options, loggerFactory: null);
        return await RunAsync(transport, options, cancellationToken).ConfigureAwait(false);
    }

    internal static McpServerOptions CreateOptions()
    {
        var serializerOptions = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            TypeInfoResolver = JsonTypeInfoResolver.Combine(
                WhitespaceMcpJsonContext.Default,
                WhitespaceStepJsonContext.Default,
                McpJsonUtilities.DefaultOptions.TypeInfoResolver!),
        };

        return new McpServerOptions
        {
            ServerInfo = new Implementation
            {
                Name = "dotnet-whitespace-mcp",
                Title = "Whitespace (Esolang-NET)",
                Version = ServerVersion,
            },
            ServerInstructions =
                "Use whitespace_run to execute Whitespace programs and verify their output, " +
                "either from source or by passing back a result's stateToken as state to resume from that " +
                "exact state. Use whitespace_step to inspect the machine state (program counter, stack, heap, " +
                "call stack, next instruction) when debugging: re-execute up to a total step count, or resume " +
                "from a stateToken incrementally. Use whitespace_state to decode a stateToken into its " +
                "compact JSON contents (short keys, omitted defaults) without executing; its embedded source " +
                "is always canonical S/T/L, so no format argument is needed for the token itself. " +
                "Source is raw space/tab/linefeed by default; format \"stl\" selects visible S/T/L notation, " +
                "\"symbols\" visible \u2423/\u21e5/\u23ce, and an alphabet object {space, tab, linefeed} a custom alphabet. " +
                "An alphabet is only an encoding, not program identity: state tokens embed canonical S/T/L source, " +
                "so they resume with no format/alphabet argument and are interchangeable with the " +
                "dotnet-whitespace CLI (step subcommand and root --state). " +
                "Execution is one-shot and stateless, bounded by step, time, output, and resource limits. " +
                "Check the status field of every result; outcomes including invalid_request do not set isError.",
            ToolCollection =
            [
                // Explicit registration only; no assembly scanning (Native AOT).
                McpServerTool.Create(
                    (Func<string?, string?, WhitespaceCustomAlphabet?, string?, long?, int?, int?, string?, bool?, CancellationToken, Task<WhitespaceRunResult>>)WhitespaceMcpTools.RunAsync,
                    new McpServerToolCreateOptions { SerializerOptions = serializerOptions }),
                McpServerTool.Create(
                    (Func<string?, string?, WhitespaceCustomAlphabet?, string?, long?, bool?, int?, int?, string?, long?, bool?, CancellationToken, Task<WhitespaceStepResult>>)WhitespaceMcpTools.StepAsync,
                    new McpServerToolCreateOptions { SerializerOptions = serializerOptions }),
                McpServerTool.Create(
                    (Func<string, string?, string?, WhitespaceCustomAlphabet?, CancellationToken, Task<WhitespaceStateResult>>)WhitespaceMcpTools.StateAsync,
                    new McpServerToolCreateOptions { SerializerOptions = serializerOptions }),
            ],
        };
    }

    internal static async Task<int> RunAsync(ITransport transport, McpServerOptions options, CancellationToken cancellationToken = default)
    {
        await using var server = McpServer.Create(transport, options, loggerFactory: null, serviceProvider: null);
        await RunQuietlyAsync(server, cancellationToken).ConfigureAwait(false);
        return 0;
    }

    // Defensive: McpServer.RunAsync currently completes gracefully on
    // cancellation (verified for a pre-cancelled token, mid-run
    // cancellation, and a transport channel faulting with
    // OperationCanceledException), so the catch is unreachable through
    // the SDK today. It stays so a future SDK that propagates
    // cancellation still exits quietly on Ctrl+C / host shutdown
    // instead of dumping a stack trace.
    [ExcludeFromCodeCoverage]
    static async Task RunQuietlyAsync(McpServer server, CancellationToken cancellationToken)
    {
        try
        {
            await server.RunAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Ctrl+C / host shutdown: exit quietly.
        }
    }

    static string ServerVersion
    {
        get
        {
            var assembly = typeof(WhitespaceMcpServer).Assembly;
            return assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? assembly.GetName().Version?.ToString(3)
                ?? "0.0.0";
        }
    }
}
