using Esolang.Whitespace.Processor;
using System.ComponentModel;
using System.Text.Json.Serialization;

namespace Esolang.Whitespace.Interpreter.Step;

/// <summary>Structured result of a Whitespace run execution.</summary>
/// <param name="Status">completed, step_limit, timeout, output_limit, invalid_request, parse_error, or runtime_error.</param>
/// <param name="OutputText">Output text; only this call's increment when resuming.</param>
/// <param name="Truncated">Whether output was cut by the output limit.</param>
/// <param name="Error">Error detail, or null on completion.</param>
/// <param name="Steps">Cumulative completed steps (one instruction each, including mark/end).</param>
/// <param name="InputConsumed">Cumulative input characters consumed.</param>
/// <param name="StateToken">Token to continue from a continuable stop, or null.</param>
/// <param name="StateTokenUnavailableReason">Why no token was issued, or null.</param>
public sealed record WhitespaceRunResult(
    [property: JsonPropertyName("status")]
    [property: Description("Outcome: completed, step_limit, timeout, output_limit, invalid_request, parse_error, or runtime_error. Always check this field; outcomes do not set the MCP isError flag.")]
    string Status,
    [property: JsonPropertyName("outputText")]
    [property: Description("Program output: full output from the start, or only this call's increment when resuming from a state token. Character output is as-is; number output is decimal digits followed by a newline.")]
    string OutputText,
    [property: JsonPropertyName("truncated")]
    [property: Description("Whether output was cut off by maxOutputBytes.")]
    bool Truncated,
    [property: JsonPropertyName("error")]
    [property: Description("Error or limit detail, or null when status is completed.")]
    string? Error,
    [property: JsonPropertyName("steps")]
    [property: Description("Cumulative completed steps, including steps before a resumed token. One step is one instruction, including mark and end.")]
    long Steps,
    [property: JsonPropertyName("inputConsumed")]
    [property: Description("Cumulative input characters consumed. When resuming, supply only input beyond this count, re-supplying any unconsumed remainder.")]
    long InputConsumed,
    [property: JsonPropertyName("stateToken")]
    [property: Description("Opaque state token to pass back as the state argument to continue without re-executing. Issued for step_limit, timeout, and runtime_error stops; null otherwise or when issuance was given up.")]
    string? StateToken,
    [property: JsonPropertyName("stateTokenUnavailableReason")]
    [property: Description("Why no stateToken was issued for a continuable stop, or null.")]
    string? StateTokenUnavailableReason);

/// <summary>Most recently completed step in a step state.</summary>
/// <param name="Command">Kebab-case command name.</param>
/// <param name="InstructionIndex">Executed instruction index.</param>
/// <param name="NextInstructionIndex">Program counter after the step.</param>
/// <param name="StackDepth">Stack depth after the step.</param>
public sealed record WhitespaceStepLastStep(
    [property: JsonPropertyName("command")]
    [property: Description("Command executed: push, duplicate, copy, swap, discard, slide, add, subtract, multiply, divide, modulo, store, retrieve, mark, call, jump, jump-if-zero, jump-if-negative, return, end, output-char, output-number, read-char, or read-number.")]
    string Command,
    [property: JsonPropertyName("instructionIndex")]
    [property: Description("Index of the executed instruction.")]
    int InstructionIndex,
    [property: JsonPropertyName("nextInstructionIndex")]
    [property: Description("Program counter after the step.")]
    int NextInstructionIndex,
    [property: JsonPropertyName("stackDepth")]
    [property: Description("Data-stack depth after the step.")]
    int StackDepth);

/// <summary>A heap entry in a step state; integers are decimal strings.</summary>
/// <param name="Address">Heap address as a decimal string.</param>
/// <param name="Value">Stored value as a decimal string.</param>
public sealed record WhitespaceStepHeapEntry(
    [property: JsonPropertyName("address")]
    [property: Description("Heap address as a decimal string (arbitrary precision).")]
    string Address,
    [property: JsonPropertyName("value")]
    [property: Description("Stored value as a decimal string (arbitrary precision).")]
    string Value);

/// <summary>Whitespace interpreter state at a step boundary.</summary>
/// <param name="ProgramCounter">Next instruction index.</param>
/// <param name="NextCommand">Next command name, or null when finished.</param>
/// <param name="LastCommand">Last completed command, or null.</param>
/// <param name="LastStep">Last completed step, or null.</param>
/// <param name="Stack">Stack values as decimal strings, bottom first, top kept when truncated.</param>
/// <param name="StackDepth">Full stack depth.</param>
/// <param name="StackTruncated">Whether stack values were omitted.</param>
/// <param name="Heap">Heap entries, address ascending, possibly truncated.</param>
/// <param name="HeapCount">Full heap entry count.</param>
/// <param name="HeapTruncated">Whether heap entries were omitted.</param>
/// <param name="CallStack">Return addresses, bottom first, top kept when truncated.</param>
/// <param name="CallStackDepth">Full call-stack depth.</param>
/// <param name="CallStackTruncated">Whether return addresses were omitted.</param>
public sealed record WhitespaceStepState(
    [property: JsonPropertyName("programCounter")]
    [property: Description("Next instruction index; equals the instruction count when finished.")]
    int ProgramCounter,
    [property: JsonPropertyName("nextCommand")]
    [property: Description("Next command name, or null when finished.")]
    string? NextCommand,
    [property: JsonPropertyName("lastCommand")]
    [property: Description("Command of the most recently completed step, or null.")]
    string? LastCommand,
    [property: JsonPropertyName("lastStep")]
    [property: Description("Most recently completed step, or null before the first step.")]
    WhitespaceStepLastStep? LastStep,
    [property: JsonPropertyName("stack")]
    [property: Description("Data stack as decimal strings, bottom first. At most the top 256 values are included.")]
    IReadOnlyList<string> Stack,
    [property: JsonPropertyName("stackDepth")]
    [property: Description("Full data-stack depth.")]
    long StackDepth,
    [property: JsonPropertyName("stackTruncated")]
    [property: Description("Whether stack values were omitted.")]
    bool StackTruncated,
    [property: JsonPropertyName("heap")]
    [property: Description("Heap entries sorted by address; at most 256 are included. Addresses and values are decimal strings.")]
    IReadOnlyList<WhitespaceStepHeapEntry> Heap,
    [property: JsonPropertyName("heapCount")]
    [property: Description("Full heap entry count.")]
    long HeapCount,
    [property: JsonPropertyName("heapTruncated")]
    [property: Description("Whether heap entries were omitted.")]
    bool HeapTruncated,
    [property: JsonPropertyName("callStack")]
    [property: Description("Return addresses, bottom first. At most the top 256 are included.")]
    IReadOnlyList<int> CallStack,
    [property: JsonPropertyName("callStackDepth")]
    [property: Description("Full call-stack depth.")]
    long CallStackDepth,
    [property: JsonPropertyName("callStackTruncated")]
    [property: Description("Whether return addresses were omitted.")]
    bool CallStackTruncated);

/// <summary>Input awaited by a waiting_input step result.</summary>
/// <param name="Kind">char or number.</param>
public sealed record WhitespaceStepWaitingForInput(
    [property: JsonPropertyName("kind")]
    [property: Description("char for character input, number for a decimal integer line terminated by a newline.")]
    string Kind);

/// <summary>Structured result of a Whitespace step execution.</summary>
/// <param name="Status">paused, waiting_input, completed, timeout, output_limit, invalid_request, parse_error, or runtime_error.</param>
/// <param name="OutputText">Output up to the stop point; increment only when resuming.</param>
/// <param name="Steps">Cumulative completed steps.</param>
/// <param name="RequestedSteps">Requested cumulative step count after clamping.</param>
/// <param name="Truncated">Whether output was cut by the output limit.</param>
/// <param name="InputConsumed">Cumulative input characters consumed.</param>
/// <param name="WaitingForInput">Awaited input for waiting_input, otherwise null.</param>
/// <param name="State">State at the stop point, or null when execution did not start.</param>
/// <param name="Error">Error detail, or null for paused/waiting_input/completed.</param>
/// <param name="StateToken">Token to resume, or null.</param>
/// <param name="StateTokenUnavailableReason">Why no token was issued, or null.</param>
public sealed record WhitespaceStepResult(
    [property: JsonPropertyName("status")]
    [property: Description("Outcome: paused, waiting_input, completed, timeout, output_limit, invalid_request, parse_error, or runtime_error. Always check this field; outcomes do not set the MCP isError flag.")]
    string Status,
    [property: JsonPropertyName("outputText")]
    [property: Description("Output up to the stop point; only this call's increment when resuming from a state token. Output of an incomplete step is not included.")]
    string OutputText,
    [property: JsonPropertyName("steps")]
    [property: Description("Cumulative completed steps. One step is one instruction, including mark and end; reaching end exactly reports completed.")]
    long Steps,
    [property: JsonPropertyName("requestedSteps")]
    [property: Description("Requested cumulative step count after clamping.")]
    long RequestedSteps,
    [property: JsonPropertyName("truncated")]
    [property: Description("Whether output was cut off by maxOutputBytes.")]
    bool Truncated,
    [property: JsonPropertyName("inputConsumed")]
    [property: Description("Cumulative input characters consumed. Input awaited by waiting_input is not consumed.")]
    long InputConsumed,
    [property: JsonPropertyName("waitingForInput")]
    [property: Description("Awaited input when status is waiting_input; otherwise null.")]
    WhitespaceStepWaitingForInput? WaitingForInput,
    [property: JsonPropertyName("state")]
    [property: Description("Interpreter state at the last completed step boundary, or null when execution did not start.")]
    WhitespaceStepState? State,
    [property: JsonPropertyName("error")]
    [property: Description("Error or limit detail, or null when paused, waiting_input, or completed.")]
    string? Error,
    [property: JsonPropertyName("stateToken")]
    [property: Description("Opaque state token to pass back as the state argument to resume without re-executing; null when completed or issuance was given up.")]
    string? StateToken,
    [property: JsonPropertyName("stateTokenUnavailableReason")]
    [property: Description("Why no stateToken was issued for a resumable stop, or null.")]
    string? StateTokenUnavailableReason);

/// <summary>
/// Structured result of decoding a state token into its JSON
/// form (<c>whitespace_state</c> / CLI <c>state</c>).
/// </summary>
/// <param name="Status">completed, invalid_request, or parse_error.</param>
/// <param name="Error">Error detail, or null when status is completed.</param>
/// <param name="State">
/// Decoded state JSON document (compact short keys, omitted
/// defaults), or null when decoding failed.
/// </param>
public sealed record WhitespaceStateResult(
    [property: JsonPropertyName("status")]
    [property: Description("Outcome: completed, invalid_request, or parse_error. Always check this field; outcomes do not set the MCP isError flag.")]
    string Status,
    [property: JsonPropertyName("error")]
    [property: Description("Error detail, or null when status is completed.")]
    string? Error,
    [property: JsonPropertyName("state")]
    [property: Description("Decoded state token as a compact JSON document: v (format version), lg (language tag, 4 for Whitespace), sr (embedded canonical S/T/L source) or sh (hex source hash), st (steps), ic (input consumed), cl (input closed), x (machine state: pc, s stack, h heap pairs, cs call stack, li last instruction index; li absent means none is recorded, and li 0 is written when present). Null, false, zero, and empty collections are omitted, so an absent key reads as that default. This result is read-only inspection; the MCP server has no reverse tool (the CLI state --from-json can turn a document embedding sr back into a token, refusing hash-only and completed states).")]
    WhitespaceStateJsonDocument? State);
