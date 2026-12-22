using System.Globalization;
using System.Text;
using Esolang.Processor;
using Esolang.Whitespace.Parser;
using Esolang.Whitespace.Processor;

namespace Esolang.Whitespace.Interpreter.Step;

/// <summary>
/// Shared run/step execution core for the dotnet-whitespace CLI and
/// MCP server: one result shape, one state-token form, one set of
/// semantics. Hosts differ only in the bounds they pass in.
/// </summary>
static class WhitespaceStepEngine
{
    internal const long DefaultSteps = 1_000;
    internal const long DefaultAdvanceSteps = 1_000;
    internal const int MaxStateElements = 256;

    const string RunOutputLimitTokenReason =
        "No state token is issued for an output_limit stop in a run-form execution, " +
        "because outputText already contains a prefix of the incomplete step's output " +
        "and resuming would duplicate it. Re-run with a larger output limit, or use a " +
        "step-form execution, whose output_limit state token is resumable.";

    internal static long SaturatingAdd(long left, long right)
        => left > long.MaxValue - right ? long.MaxValue : left + right;

    sealed record Resolved(
        WhitespaceProgram Program,
        WhitespaceResumeState? Resume,
        long BaseSteps,
        long BaseInputConsumed,
        bool TokenInputClosed,
        bool IncludeStateSource,
        WhitespaceStepInfo? TokenLastStep);

    sealed class ResolutionFailure(string status, string error, long steps = 0, long inputConsumed = 0)
        : Exception(error)
    {
        public string Status { get; } = status;
        public long Steps { get; } = steps;
        public long InputConsumed { get; } = inputConsumed;
    }

    static Resolved Resolve(
        string? source,
        WhitespaceAlphabet alphabet,
        string input,
        string? state,
        bool? includeStateSource,
        CancellationToken timeoutToken,
        CancellationToken cancellationToken,
        int? timeoutMs)
    {
        string? canonical = null;
        WhitespaceProgram? parsed = null;
        if (source is not null)
        {
            try
            {
                parsed = WhitespaceParser.Parse(source, alphabet);
                canonical = parsed.CanonicalSource;
            }
            catch (WhitespaceParseException ex)
            {
                throw new ResolutionFailure("parse_error", ex.Message);
            }
        }
        CheckTimeout(timeoutToken, cancellationToken, timeoutMs);

        if (state is null)
        {
            if (parsed is null)
                throw new ResolutionFailure("invalid_request", "Either source or state is required.");
            return new Resolved(parsed, null, 0, 0, false, includeStateSource ?? true, null);
        }

        if (!WhitespaceStateToken.TryDecode(
                state, canonical, out var snapshot, out var error,
                cancellationToken: timeoutToken))
        {
            CheckTimeout(timeoutToken, cancellationToken, timeoutMs);
            throw new ResolutionFailure("invalid_request", error);
        }
        CheckTimeout(timeoutToken, cancellationToken, timeoutMs);
        if (snapshot!.InputClosed && input.Length > 0)
            throw new ResolutionFailure(
                "invalid_request",
                "State token input was declared complete; appended input is not accepted.",
                snapshot.ResumeState.Steps, snapshot.InputConsumed);
        return new Resolved(
            snapshot.Program,
            snapshot.ResumeState,
            snapshot.ResumeState.Steps,
            snapshot.InputConsumed,
            snapshot.InputClosed,
            includeStateSource ?? snapshot.SourceEmbedded,
            snapshot.LastStep);
    }

    static void CheckTimeout(CancellationToken timeoutToken, CancellationToken cancellationToken, int? timeoutMs)
    {
        if (timeoutToken.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            throw new ResolutionFailure("timeout", $"Execution timed out after {timeoutMs} ms.");
        cancellationToken.ThrowIfCancellationRequested();
    }

    sealed class TimeoutScope : IDisposable
    {
        readonly CancellationTokenSource? timeoutSource;
        readonly CancellationToken injectedTimeoutToken;
        readonly CancellationTokenSource linked;

        TimeoutScope(
            int? timeoutMs,
            CancellationToken cancellationToken,
            CancellationToken timeoutToken)
        {
            // An injected timeout token replaces the CancelAfter
            // timer: tests pass an already-cancelled token so the
            // resolution-timeout path is exercised deterministically
            // instead of racing a 1 ms timer against a huge parse.
            // The caller keeps ownership of the injected token's
            // source; timeoutMs then only supplies the message.
            if (timeoutToken.CanBeCanceled)
            {
                injectedTimeoutToken = timeoutToken;
                linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutToken);
            }
            else if (timeoutMs is { } ms)
            {
                timeoutSource = new CancellationTokenSource();
                timeoutSource.CancelAfter(ms);
                linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
            }
            else
            {
                linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            }
        }

        public CancellationToken Token => linked.Token;
        public CancellationToken TimeoutToken
            => timeoutSource?.Token ?? injectedTimeoutToken;

        public static TimeoutScope Start(
            int? timeoutMs,
            CancellationToken cancellationToken,
            CancellationToken timeoutToken = default)
            => new(timeoutMs, cancellationToken, timeoutToken);

        public void Dispose()
        {
            linked.Dispose();
            timeoutSource?.Dispose();
        }
    }

    internal static async Task<WhitespaceRunResult> RunAsync(
        string? source,
        WhitespaceAlphabet alphabet,
        string input,
        long? maxSteps,
        int? timeoutMs,
        long? maxOutputBytes,
        string? state,
        bool? includeStateSource,
        WhitespaceProcessorOptions? options,
        CancellationToken cancellationToken,
        CancellationToken timeoutToken = default)
    {
        if (ValidateCommon(input, timeoutMs, maxOutputBytes) is { } invalid)
            return InvalidRun(invalid);
        if (maxSteps is < 0)
            return InvalidRun("maxSteps must not be negative.");

        using var scope = TimeoutScope.Start(timeoutMs, cancellationToken, timeoutToken);
        Resolved resolved;
        try
        {
            resolved = Resolve(source, alphabet, input, state, includeStateSource,
                scope.TimeoutToken, cancellationToken, timeoutMs);
        }
        catch (ResolutionFailure failure)
        {
            return new WhitespaceRunResult(
                failure.Status, string.Empty, false, failure.Message,
                failure.Steps, failure.InputConsumed, null, null);
        }

        var target = maxSteps is null ? (long?)null : SaturatingAdd(resolved.BaseSteps, maxSteps.Value);
        var outcome = await ExecuteAsync(
            resolved, input, inputClosed: true, target, stepForm: false,
            timeoutMs, maxOutputBytes, options, scope, cancellationToken).ConfigureAwait(false);
        return new WhitespaceRunResult(
            outcome.Status, outcome.Output, outcome.Truncated, outcome.Error,
            outcome.Context.Steps, outcome.InputConsumed,
            outcome.StateToken, outcome.StateTokenUnavailableReason);
    }

    internal static async Task<WhitespaceStepResult> StepAsync(
        string? source,
        WhitespaceAlphabet alphabet,
        string input,
        long? steps,
        long? advanceSteps,
        bool inputClosed,
        int? timeoutMs,
        long? maxOutputBytes,
        string? state,
        bool? includeStateSource,
        WhitespaceProcessorOptions? options,
        CancellationToken cancellationToken,
        CancellationToken timeoutToken = default)
    {
        var requested = state is null
            ? steps ?? DefaultSteps
            : SaturatingAdd(0, advanceSteps ?? DefaultAdvanceSteps);
        if (ValidateCommon(input, timeoutMs, maxOutputBytes) is { } invalid)
            return InvalidStep(invalid, requested);
        if (steps is < 0 || advanceSteps is < 0)
            return InvalidStep("steps and advanceSteps must not be negative.", requested);
        if (state is null && advanceSteps is not null)
            return InvalidStep("advanceSteps requires a state token; use steps for re-execution.", requested);
        if (state is not null && steps is not null)
            return InvalidStep("steps and state are mutually exclusive; use advanceSteps when resuming.", requested);

        using var scope = TimeoutScope.Start(timeoutMs, cancellationToken, timeoutToken);
        Resolved resolved;
        try
        {
            resolved = Resolve(source, alphabet, input, state, includeStateSource,
                scope.TimeoutToken, cancellationToken, timeoutMs);
        }
        catch (ResolutionFailure failure)
        {
            return new WhitespaceStepResult(
                failure.Status, string.Empty, failure.Steps, requested, false,
                failure.InputConsumed, null, null, failure.Message, null, null);
        }

        var target = state is null
            ? steps ?? DefaultSteps
            : SaturatingAdd(resolved.BaseSteps, advanceSteps ?? DefaultAdvanceSteps);
        var outcome = await ExecuteAsync(
            resolved, input, inputClosed || resolved.TokenInputClosed, target,
            stepForm: true, timeoutMs, maxOutputBytes, options, scope,
            cancellationToken).ConfigureAwait(false);
        return new WhitespaceStepResult(
            outcome.Status, outcome.Output, outcome.Context.Steps, target,
            outcome.Truncated, outcome.InputConsumed, outcome.WaitingForInput,
            BuildState(outcome.Context, resolved.TokenLastStep), outcome.Error,
            outcome.StateToken, outcome.StateTokenUnavailableReason);
    }

    static string? ValidateCommon(string input, int? timeoutMs, long? maxOutputBytes)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (timeoutMs is <= 0) return "timeoutMs must be positive.";
        if (maxOutputBytes is < 0) return "maxOutputBytes must not be negative.";
        return null;
    }

    internal static WhitespaceRunResult InvalidRun(string error, long steps = 0, long inputConsumed = 0)
        => new("invalid_request", string.Empty, false, error, steps, inputConsumed, null, null);

    internal static WhitespaceStepResult InvalidStep(
        string error, long requestedSteps, long steps = 0, long inputConsumed = 0)
        => new("invalid_request", string.Empty, steps, requestedSteps, false,
            inputConsumed, null, null, error, null, null);

    sealed record Outcome(
        string Status,
        string Output,
        bool Truncated,
        string? Error,
        WhitespaceContext Context,
        long InputConsumed,
        WhitespaceStepWaitingForInput? WaitingForInput,
        string? StateToken,
        string? StateTokenUnavailableReason);

    static async Task<Outcome> ExecuteAsync(
        Resolved resolved,
        string input,
        bool inputClosed,
        long? targetSteps,
        bool stepForm,
        int? timeoutMs,
        long? maxOutputBytes,
        WhitespaceProcessorOptions? options,
        TimeoutScope scope,
        CancellationToken cancellationToken)
    {
        var context = new WhitespaceContext(resolved.Program, options, resolved.Resume)
        {
            MaxSteps = targetSteps is > 0 ? targetSteps : null,
        };
        var output = new StringBuilder();
        var outputBytes = 0L;
        var boundaryOutputLength = 0;
        var boundaryOutputBytes = 0L;
        var inputIndex = 0;
        var truncated = false;
        string status;
        string? error = null;
        WhitespaceStepWaitingForInput? waiting = null;

        Outcome Finish(string finishStatus, string? finishError)
        {
            var inputConsumed = SaturatingAdd(resolved.BaseInputConsumed, inputIndex);
            string? token = null;
            string? reason = null;
            var continuable = stepForm
                ? finishStatus is "paused" or "waiting_input" or "timeout" or "output_limit" or "runtime_error"
                : finishStatus is "step_limit" or "timeout" or "runtime_error";
            if (continuable)
            {
                var tokenInputClosed = inputClosed && inputIndex >= input.Length;
                WhitespaceStateToken.TryIssue(
                    context, inputConsumed, tokenInputClosed,
                    resolved.IncludeStateSource, out token, out reason,
                    cancellationToken);
            }
            else if (!stepForm && finishStatus == "output_limit")
            {
                reason = RunOutputLimitTokenReason;
            }
            return new Outcome(
                finishStatus, output.ToString(), truncated, finishError,
                context, inputConsumed, waiting, token, reason);
        }

        if (targetSteps is { } target && context.Steps >= target && !context.IsCompleted)
        {
            return Finish(
                stepForm ? "paused" : "step_limit",
                stepForm ? null : $"Step limit of {target - resolved.BaseSteps} reached.");
        }
        if (context.IsCompleted)
            return Finish("completed", null);

        try
        {
            var processor = new WhitespaceProcessor(context);
            await foreach (var ioEvent in processor
                .RunAsyncEnumerable(emitStepEvents: true, scope.Token)
                .ConfigureAwait(false))
            {
                switch (ioEvent)
                {
                    case IOEvent.InputCharEvent inputChar:
                        if (inputIndex < input.Length)
                        {
                            inputChar.Write(input[inputIndex++]);
                        }
                        else if (inputClosed)
                        {
                            inputChar.Write('\0');
                        }
                        else
                        {
                            waiting = new WhitespaceStepWaitingForInput("char");
                            return Finish("waiting_input", null);
                        }
                        break;
                    case IOEvent.InputLineEvent inputLine:
                    {
                        var newline = input.IndexOf('\n', inputIndex);
                        if (newline >= 0)
                        {
                            var line = input[inputIndex..newline].TrimEnd('\r');
                            inputIndex = newline + 1;
                            inputLine.Write(line);
                        }
                        else if (inputClosed)
                        {
                            var line = input[inputIndex..];
                            inputIndex = input.Length;
                            inputLine.Write(line);
                        }
                        else
                        {
                            waiting = new WhitespaceStepWaitingForInput("number");
                            return Finish("waiting_input", null);
                        }
                        break;
                    }
                    case IOEvent.OutputCharEvent outputChar:
                        if (!TryAppend(output, outputChar.Output.ToString(), maxOutputBytes, ref outputBytes, stepForm))
                        {
                            truncated = true;
                            if (stepForm) Rollback(output, boundaryOutputLength, ref outputBytes, boundaryOutputBytes);
                            return Finish("output_limit", $"Output limit of {maxOutputBytes} bytes reached.");
                        }
                        break;
                    case IOEvent.OutputStringEvent outputString:
                        if (!TryAppend(output, outputString.Output, maxOutputBytes, ref outputBytes, stepForm))
                        {
                            truncated = true;
                            if (stepForm) Rollback(output, boundaryOutputLength, ref outputBytes, boundaryOutputBytes);
                            return Finish("output_limit", $"Output limit of {maxOutputBytes} bytes reached.");
                        }
                        break;
                    case IOEvent.OutputLineEvent outputLine:
                        if (!TryAppend(output, outputLine.Output + "\n", maxOutputBytes, ref outputBytes, stepForm))
                        {
                            truncated = true;
                            if (stepForm) Rollback(output, boundaryOutputLength, ref outputBytes, boundaryOutputBytes);
                            return Finish("output_limit", $"Output limit of {maxOutputBytes} bytes reached.");
                        }
                        break;
                    case IOEvent.StepEvent:
                        boundaryOutputLength = output.Length;
                        boundaryOutputBytes = outputBytes;
                        break;
                    case IOEvent.EndEvent:
                        break;
                }
            }
            status = "completed";
        }
        catch (WhitespaceStepLimitException)
        {
            status = stepForm ? "paused" : "step_limit";
            error = stepForm ? null : $"Step limit of {(targetSteps ?? 0) - resolved.BaseSteps} reached.";
        }
        catch (OperationCanceledException)
            when (scope.TimeoutToken.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            if (stepForm) Rollback(output, boundaryOutputLength, ref outputBytes, boundaryOutputBytes);
            status = "timeout";
            error = $"Execution timed out after {timeoutMs} ms.";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            if (stepForm) Rollback(output, boundaryOutputLength, ref outputBytes, boundaryOutputBytes);
            status = "runtime_error";
            error = ex.Message;
        }

        return Finish(status, error);
    }

    static void Rollback(StringBuilder output, int length, ref long outputBytes, long boundaryBytes)
    {
        output.Length = length;
        outputBytes = boundaryBytes;
    }

    static bool TryAppend(
        StringBuilder output, string text, long? maxOutputBytes,
        ref long outputBytes, bool stepForm)
    {
        var bytes = Encoding.UTF8.GetByteCount(text);
        if (maxOutputBytes is null || outputBytes + bytes <= maxOutputBytes.Value)
        {
            output.Append(text);
            outputBytes += bytes;
            return true;
        }
        if (!stepForm)
        {
            // Run form keeps the fitting prefix of the incomplete
            // step's output (whole runes only).
            foreach (var rune in text.EnumerateRunes())
            {
                var runeText = rune.ToString();
                var runeBytes = Encoding.UTF8.GetByteCount(runeText);
                if (outputBytes + runeBytes > maxOutputBytes.Value) break;
                output.Append(runeText);
                outputBytes += runeBytes;
            }
        }
        return false;
    }

    static WhitespaceStepState BuildState(WhitespaceContext context, WhitespaceStepInfo? tokenLastStep)
    {
        var snapshot = context.CaptureState(MaxStateElements, MaxStateElements, MaxStateElements);
        var last = snapshot.LastStep ?? tokenLastStep;
        return new WhitespaceStepState(
            snapshot.ProgramCounter,
            snapshot.NextCommand,
            last?.Command,
            last is null
                ? null
                : new WhitespaceStepLastStep(
                    last.Command, last.InstructionIndex,
                    last.NextInstructionIndex, last.StackDepth),
            [.. snapshot.Stack.Select(static value => value.ToString(CultureInfo.InvariantCulture))],
            snapshot.StackDepth,
            snapshot.StackTruncated,
            [.. snapshot.Heap.Select(static entry => new WhitespaceStepHeapEntry(
                entry.Address.ToString(CultureInfo.InvariantCulture),
                entry.Value.ToString(CultureInfo.InvariantCulture)))],
            snapshot.HeapCount,
            snapshot.HeapTruncated,
            snapshot.CallStack,
            snapshot.CallStackDepth,
            snapshot.CallStackTruncated);
    }
}
