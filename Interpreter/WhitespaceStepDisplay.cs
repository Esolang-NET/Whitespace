using Esolang.Whitespace.Interpreter.Step;
using System.Globalization;
using System.Text.Json;

namespace Esolang.Whitespace.Interpreter;

// Rendering for the step subcommand and the bounded root execution.
// Program output goes to stdout and the status/state report to
// stderr, so piping stdout captures exactly the program output;
// --json instead prints the shared MCP-shaped result (including
// stateToken) as one JSON line on stdout and nothing on stderr.

/// <summary>
/// Renders shared run/step results for the CLI and maps their status
/// to process exit codes.
/// </summary>
public static class WhitespaceStepDisplay
{
    /// <summary>
    /// Exit code for a run/step result status: <c>completed</c>,
    /// <c>paused</c>, <c>step_limit</c>, and <c>output_limit</c> are
    /// normal outcomes (<c>0</c>), <c>waiting_input</c> is <c>3</c> so
    /// scripts can append input and retry, <c>timeout</c> is
    /// <c>124</c> (the <c>timeout</c> command convention), and errors
    /// (<c>invalid_request</c>, <c>parse_error</c>,
    /// <c>runtime_error</c>) are <c>1</c>.
    /// </summary>
    /// <param name="status">Result status.</param>
    /// <returns>The process exit code.</returns>
    public static int ExitCodeFor(string status) => status switch
    {
        "completed" or "paused" or "step_limit" or "output_limit" => 0,
        "waiting_input" => 3,
        "timeout" => 124,
        _ => 1,
    };

    /// <summary>
    /// Writes a step result: JSON on stdout when
    /// <paramref name="json"/> is set, otherwise program output on
    /// stdout and the status/state report on stderr.
    /// </summary>
    /// <param name="result">The step result.</param>
    /// <param name="json">Whether to emit JSON instead of text.</param>
    /// <param name="output">Stdout writer.</param>
    /// <param name="error">Stderr writer.</param>
    /// <returns>The process exit code for the result status.</returns>
    public static int WriteStepResult(
        WhitespaceStepResult result, bool json, TextWriter output, TextWriter error)
    {
        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(
                result, WhitespaceStepJsonContext.Default.WhitespaceStepResult));
            return ExitCodeFor(result.Status);
        }

        output.Write(result.OutputText);
        output.Flush();
        error.WriteLine(
            $"status: {result.Status} (steps {result.Steps}/{result.RequestedSteps})");
        if (result.WaitingForInput is { } waiting)
            error.WriteLine($"waiting for input: {waiting.Kind}");
        if (result.State is { } state)
        {
            error.WriteLine(
                $"program counter: {state.ProgramCounter}  next: {state.NextCommand ?? "(none)"}  last: {state.LastCommand ?? "(none)"}");
            error.WriteLine(
                $"stack (depth {state.StackDepth}): [{string.Join(", ", state.Stack)}]"
                + (state.StackTruncated ? " (truncated)" : string.Empty));
            error.WriteLine(
                $"heap (count {state.HeapCount}): ["
                + string.Join(", ", state.Heap.Select(
                    static entry => $"{entry.Address}={entry.Value}"))
                + "]"
                + (state.HeapTruncated ? " (truncated)" : string.Empty));
            error.WriteLine(
                $"call stack (depth {state.CallStackDepth}): ["
                + string.Join(", ", state.CallStack.Select(
                    static address => address.ToString(CultureInfo.InvariantCulture)))
                + "]"
                + (state.CallStackTruncated ? " (truncated)" : string.Empty));
        }
        error.WriteLine($"input consumed: {result.InputConsumed}");
        if (result.Truncated)
            error.WriteLine("output truncated: true");
        if (result.Error is not null)
            error.WriteLine($"error: {result.Error}");
        WriteStateToken(result.StateToken, result.StateTokenUnavailableReason, error);
        return ExitCodeFor(result.Status);
    }

    /// <summary>
    /// Writes a run result: JSON on stdout when
    /// <paramref name="json"/> is set, otherwise program output on
    /// stdout and the status/token report on stderr.
    /// </summary>
    /// <param name="result">The run result.</param>
    /// <param name="json">Whether to emit JSON instead of text.</param>
    /// <param name="output">Stdout writer.</param>
    /// <param name="error">Stderr writer.</param>
    /// <returns>The process exit code for the result status.</returns>
    public static int WriteRunResult(
        WhitespaceRunResult result, bool json, TextWriter output, TextWriter error)
    {
        if (json)
        {
            output.WriteLine(JsonSerializer.Serialize(
                result, WhitespaceStepJsonContext.Default.WhitespaceRunResult));
            return ExitCodeFor(result.Status);
        }

        output.Write(result.OutputText);
        output.Flush();
        error.WriteLine($"status: {result.Status} (steps {result.Steps})");
        error.WriteLine($"input consumed: {result.InputConsumed}");
        if (result.Truncated)
            error.WriteLine("output truncated: true");
        if (result.Error is not null)
            error.WriteLine($"error: {result.Error}");
        WriteStateToken(result.StateToken, result.StateTokenUnavailableReason, error);
        return ExitCodeFor(result.Status);
    }

    static void WriteStateToken(string? stateToken, string? unavailableReason, TextWriter error)
    {
        error.WriteLine(stateToken is not null
            ? $"stateToken: {stateToken}"
            : "stateToken: (none)");
        if (unavailableReason is not null)
            error.WriteLine($"stateToken unavailable: {unavailableReason}");
    }
}
