using Esolang.Interpreter;
using Esolang.Whitespace.Interpreter.Step;
using Esolang.Whitespace.Parser;
using Esolang.Whitespace.Processor;
using System.CommandLine;
using System.Text;

namespace Esolang.Whitespace.Interpreter;

// The root command (console execution, plus the bounded
// --state/--max-steps/--input/--json form), the `step` subcommand,
// the `state` subcommand, and the `convert` subcommand. Bounded and step execution run
// through the shared WhitespaceStepEngine core the MCP
// whitespace_run/whitespace_step tools use, so the result shape,
// state tokens, and execution semantics are identical across the CLI
// and MCP surfaces; the CLI differs only in its bounds (no step cap,
// timeout/output limits opt-in, no resource limits) and in
// presenting program output on stdout with the summary on stderr (or
// the MCP JSON shape on stdout with --json). State tokens embed
// canonical S/T/L source, so the alphabet a program was written in
// never has to be repeated when resuming, and a source supplied
// alongside --state is matched by canonical form, in whatever
// alphabet it is given.
static class WhitespaceCommandActions
{
    public static async Task<int> RunRootAsync(
        ParseResult parseResult,
        WhitespaceAlphabetOptions alphabetOptions,
        string? path,
        string? source,
        string? state,
        long? maxSteps,
        string? input,
        bool json,
        int? timeoutMs,
        long? maxOutputBytes,
        CancellationToken cancellationToken)
    {
        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;
        // Any of the bounded-form options switches the root command
        // from console execution to the shared whitespace_run core
        // (state-token resume, step/time/output bounds, --input
        // text, --json result).
        var bounded = state is not null || maxSteps is not null
            || input is not null || json
            || timeoutMs is not null || maxOutputBytes is not null;
        if (!bounded)
            return await RunConsoleAsync(
                parseResult, alphabetOptions, path, source, error, cancellationToken);

        string? validationError = null;
        if (!alphabetOptions.TryResolve(parseResult, out var alphabet, out _, out var alphabetError))
            validationError = alphabetError;
        else if (!string.IsNullOrWhiteSpace(path) && source is not null)
            validationError = "path and --source cannot be specified together.";
        else if (string.IsNullOrWhiteSpace(path) && source is null && state is null)
            validationError = "Specify either path, --source, or --state.";
        else if (maxSteps is <= 0 || timeoutMs is <= 0 || maxOutputBytes is <= 0)
            validationError = "--max-steps, --timeout-ms, and --max-output-bytes must be positive when specified.";
        if (validationError is not null)
            return WhitespaceStepDisplay.WriteRunResult(
                WhitespaceStepEngine.InvalidRun(validationError), json, output, error);

        try
        {
            var (sourceText, loadError) = await LoadSourceAsync(path, source, cancellationToken);
            if (loadError is not null)
                return WhitespaceStepDisplay.WriteRunResult(
                    new WhitespaceRunResult(
                        "parse_error", string.Empty, false, loadError, 0, 0, null, null),
                    json, output, error);
            var inputText = await ResolveInputAsync(input, cancellationToken);
            var result = await WhitespaceStepEngine.RunAsync(
                sourceText, alphabet, inputText, maxSteps, timeoutMs,
                maxOutputBytes, state, includeStateSource: true,
                options: null, cancellationToken);
            return WhitespaceStepDisplay.WriteRunResult(result, json, output, error);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Ctrl+C: exit quietly with the shell convention code.
            return 130;
        }
    }

    // Console execution: source from a file or --source, I/O
    // connected to the terminal. Reads past the end of input store
    // NUL (read-char) or zero (read-number), as in the bounded form.
    static async Task<int> RunConsoleAsync(
        ParseResult parseResult,
        WhitespaceAlphabetOptions alphabetOptions,
        string? path,
        string? source,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        if (!alphabetOptions.TryResolve(parseResult, out var alphabet, out _, out var alphabetError))
        {
            error.WriteLine($"error: {alphabetError}");
            return 1;
        }
        if (!string.IsNullOrWhiteSpace(path) && source is not null)
        {
            error.WriteLine("error: path and --source cannot be specified together.");
            return 1;
        }
        if (string.IsNullOrWhiteSpace(path) && source is null)
        {
            error.WriteLine("error: Specify either path or --source.");
            return 1;
        }
        try
        {
            var (sourceText, loadError) = await LoadSourceAsync(path, source, cancellationToken);
            if (loadError is not null)
            {
                error.WriteLine($"error: {loadError}");
                return 1;
            }
            var program = WhitespaceParser.Parse(sourceText!, alphabet);
            var processor = new WhitespaceProcessor(program);
            return await processor.RunToConsoleAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return 130;
        }
        catch (Exception ex) when (ex is WhitespaceParseException or WhitespaceRuntimeException)
        {
            error.WriteLine($"error: {ex.Message}");
            return 1;
        }
    }

    public static async Task<int> StepAsync(
        ParseResult parseResult,
        WhitespaceAlphabetOptions alphabetOptions,
        string? path,
        string? source,
        long? steps,
        long? advanceSteps,
        string? state,
        string? input,
        bool inputClosed,
        bool json,
        int? timeoutMs,
        long? maxOutputBytes,
        CancellationToken cancellationToken)
    {
        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;
        // requestedSteps for an early invalid_request mirrors the
        // MCP shallow-validation form: the steps total, or the
        // advance increment alone when resuming, clamped at zero.
        var shallowRequested = Math.Max(
            0,
            steps is not null || state is null
                ? steps ?? WhitespaceStepEngine.DefaultSteps
                : advanceSteps ?? WhitespaceStepEngine.DefaultAdvanceSteps);
        string? validationError = null;
        if (!alphabetOptions.TryResolve(parseResult, out var alphabet, out _, out var alphabetError))
            validationError = alphabetError;
        else if (state is not null && steps is not null)
            validationError = "--steps and --state are mutually exclusive: pass --steps to re-execute from the start, or --state with --advance-steps to resume.";
        else if (state is null && advanceSteps is not null)
            validationError = "--advance-steps is only valid together with --state.";
        else if (steps is < 0 || advanceSteps is < 0
            || timeoutMs is <= 0 || maxOutputBytes is <= 0)
            validationError = "--steps and --advance-steps must not be negative, and --timeout-ms and --max-output-bytes must be positive when specified.";
        else if (!string.IsNullOrWhiteSpace(path) && source is not null)
            validationError = "path and --source cannot be specified together.";
        else if (string.IsNullOrWhiteSpace(path) && source is null && state is null)
            validationError = "Specify either path, --source, or --state.";
        if (validationError is not null)
            return WhitespaceStepDisplay.WriteStepResult(
                WhitespaceStepEngine.InvalidStep(validationError, shallowRequested),
                json, output, error);

        try
        {
            var (sourceText, loadError) = await LoadSourceAsync(path, source, cancellationToken);
            if (loadError is not null)
                return WhitespaceStepDisplay.WriteStepResult(
                    new WhitespaceStepResult(
                        "parse_error", string.Empty, 0, shallowRequested,
                        false, 0, null, null, loadError, null, null),
                    json, output, error);
            var (inputText, inputFromStdin) = await ResolveInputWithStdinFlagAsync(
                input, cancellationToken);
            // Standard input read in full is known-complete input,
            // so --input - implies --input-closed.
            var result = await WhitespaceStepEngine.StepAsync(
                sourceText, alphabet, inputText, steps, advanceSteps,
                inputClosed || inputFromStdin, timeoutMs, maxOutputBytes,
                state, includeStateSource: true, options: null,
                cancellationToken);
            return WhitespaceStepDisplay.WriteStepResult(result, json, output, error);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return 130;
        }
    }

    // Token-level alphabet conversion: comments are dropped and the
    // program is not required to be valid, so a raw .ws file becomes
    // visible notation (and back) exactly token for token. The
    // converted text is written without a trailing newline, to
    // stdout or to the --output file (UTF-8 without a BOM).
    public static async Task<int> ConvertAsync(
        ParseResult parseResult,
        WhitespaceAlphabetOptions alphabetOptions,
        WhitespaceAlphabetOptions toAlphabetOptions,
        string? path,
        string? source,
        string? outputPath,
        CancellationToken cancellationToken)
    {
        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;
        string? validationError = null;
        if (!alphabetOptions.TryResolve(parseResult, out var from, out _, out var fromError))
            validationError = fromError;
        else if (!toAlphabetOptions.TryResolve(parseResult, out var to, out var toSpecified, out var toError))
            validationError = toError;
        else if (!string.IsNullOrWhiteSpace(path) && source is not null)
            validationError = "path and --source cannot be specified together.";
        else if (string.IsNullOrWhiteSpace(path) && source is null)
            validationError = "Specify either path or --source.";
        else
        {
            // Default destination: visible S/T/L from raw, raw from
            // anything else, so a bare `convert program.ws` shows the
            // program and `convert --syntax stl visible.txt` writes
            // the .ws form.
            if (!toSpecified)
                to = from == WhitespaceAlphabet.Raw
                    ? WhitespaceAlphabet.Stl
                    : WhitespaceAlphabet.Raw;
            try
            {
                var (sourceText, loadError) = await LoadSourceAsync(path, source, cancellationToken);
                if (loadError is not null)
                {
                    error.WriteLine($"error: {loadError}");
                    return 1;
                }
                var converted = WhitespaceParser.Convert(sourceText!, from, to);
                if (outputPath is null or "-")
                {
                    output.Write(converted);
                    output.Flush();
                }
                else
                {
                    await File.WriteAllTextAsync(
                        outputPath, converted, new UTF8Encoding(false), cancellationToken);
                }
                return 0;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return 130;
            }
            catch (Exception ex) when (IsIoFailure(ex))
            {
                error.WriteLine($"error: {ex.Message}");
                return 1;
            }
        }
        error.WriteLine($"error: {validationError}");
        return 1;
    }

    // State token inspection and its reverse. Decoding: decode
    // the token and write its compact JSON form (short keys,
    // omitted defaults) as the only stdout output. The token
    // embeds canonical S/T/L source, so no alphabet is needed
    // for the token itself; the recursive --syntax/--alphabet-*
    // options only describe an optional verification source
    // (path or --source, any alphabet), which must match the
    // token and is not echoed. A hash-only token decodes without
    // a source, showing the source hash (sh). Encoding
    // (--from-json): read a state JSON document from a file (or
    // stdin) and write the token it describes; hash-only
    // documents and completed states are refused, with each
    // refusal reason on stderr. There is no --force: Whitespace
    // has no fingerprint state that the reverse direction would
    // have to drop or restore, so nothing needs forcing.
    public static async Task<int> StateAsync(
        ParseResult parseResult,
        WhitespaceAlphabetOptions alphabetOptions,
        string? token,
        string? path,
        string? source,
        string? fromJson,
        CancellationToken cancellationToken)
    {
        var output = parseResult.InvocationConfiguration.Output;
        var error = parseResult.InvocationConfiguration.Error;
        string? validationError = null;
        var alphabetValid = alphabetOptions.TryResolve(
            parseResult, out var alphabet, out var alphabetSpecified,
            out var alphabetError);
        if (!string.IsNullOrWhiteSpace(path) && source is not null)
            validationError = "path and --source cannot be specified together.";
        else if (fromJson is not null
            && (token is not null || !string.IsNullOrWhiteSpace(path) || source is not null))
            validationError = "--from-json cannot be combined with a state token, a verification path, or --source.";
        else if (fromJson is not null && alphabetSpecified)
            validationError = "--from-json cannot be combined with --syntax/--alphabet-*: the embedded source (sr) is always canonical S/T/L.";
        else if (!alphabetValid)
            validationError = alphabetError;
        else if (fromJson is not null && string.IsNullOrWhiteSpace(fromJson))
            validationError = "--from-json requires a file path or \"-\" for standard input.";
        else if (fromJson is null && token is null)
            validationError = "Specify either a state token to decode or --from-json to encode.";
        if (validationError is not null)
        {
            error.WriteLine($"error: {validationError}");
            return 1;
        }
        try
        {
            if (fromJson is not null)
                return await EncodeStateAsync(
                    fromJson, output, error, cancellationToken);
            var (sourceText, loadError) = await LoadSourceAsync(path, source, cancellationToken);
            if (loadError is not null)
            {
                error.WriteLine($"error: {loadError}");
                return 1;
            }
            var result = WhitespaceStateEngine.ReadState(
                sourceText, alphabet, token!, cancellationToken);
            if (result.State is null)
            {
                error.WriteLine($"error: {result.Error}");
                return 1;
            }
            output.WriteLine(WhitespaceStateJson.Serialize(result.State));
            return 0;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return 130;
        }
    }

    // The --from-json direction of the state subcommand: JSON
    // text from a file ("-" is stdin in full) to a token on
    // stdout. Every refusal reason is written to stderr with its
    // warning code; the token is the only stdout output.
    static async Task<int> EncodeStateAsync(
        string fromJson,
        TextWriter output,
        TextWriter error,
        CancellationToken cancellationToken)
    {
        string json;
        try
        {
            json = await ReadJsonTextAsync(fromJson, cancellationToken);
        }
        catch (Exception ex) when (IsIoFailure(ex))
        {
            error.WriteLine($"error: {ex.Message}");
            return 1;
        }
        var encoded = WhitespaceStateJson.TrySetState(
            json, out var token, out var warnings, cancellationToken);
        foreach (var warning in warnings)
        {
            error.WriteLine(
                $"{(encoded ? "warning" : "error")}: [{warning.Code}] {warning.Message}");
        }
        if (!encoded)
            return 1;
        output.WriteLine(token);
        return 0;
    }

    // Reads state JSON from a file ("-" is stdin), capping the
    // read just past the accepted document length so a huge file
    // or stream is refused by TrySetState instead of being
    // buffered whole first. A leading byte-order mark is
    // stripped on both paths (the file reader already consumes
    // one; stdin text may still carry it).
    static async Task<string> ReadJsonTextAsync(
        string fromJson, CancellationToken cancellationToken)
    {
        using var fileReader = fromJson == "-"
            ? null
            : new StreamReader(File.OpenRead(fromJson));
        var reader = fileReader ?? Console.In;
        var builder = new StringBuilder();
        var buffer = new char[8192];
        int read;
        while (builder.Length <= WhitespaceStateJson.MaxJsonLength
            && (read = await reader.ReadAsync(
                    buffer.AsMemory(), cancellationToken)) > 0)
        {
            builder.Append(buffer, 0, read);
        }
        var text = builder.ToString();
        return text.StartsWith('\uFEFF') ? text[1..] : text;
    }

    // Loads source text from --source or from a UTF-8 text file
    // (a BOM is stripped). A missing/unreadable file is reported as
    // an error message instead of throwing, so bounded/step forms
    // can surface it as a parse_error result.
    static async Task<(string? Source, string? Error)> LoadSourceAsync(
        string? path, string? source, CancellationToken cancellationToken)
    {
        if (source is not null)
            return (source, null);
        if (string.IsNullOrWhiteSpace(path))
            return (null, null);
        try
        {
            return (await File.ReadAllTextAsync(path, cancellationToken), null);
        }
        catch (Exception ex) when (IsIoFailure(ex))
        {
            return (null, ex.Message);
        }
    }

    static bool IsIoFailure(Exception ex)
        => ex is IOException or UnauthorizedAccessException or ArgumentException;

    // --input TEXT is the full input text; --input - reads stdin to
    // the end. No --input means empty input. The run form always
    // declares the input complete; the step form additionally needs
    // to know whether stdin was read in full (which closes it).
    static async Task<string> ResolveInputAsync(
        string? input, CancellationToken cancellationToken)
        => (await ResolveInputWithStdinFlagAsync(input, cancellationToken)).Text;

    static async Task<(string Text, bool FromStdin)> ResolveInputWithStdinFlagAsync(
        string? input, CancellationToken cancellationToken)
    {
        if (input is null)
            return (string.Empty, false);
        if (input != "-")
            return (input, false);
        return (await Console.In.ReadToEndAsync(cancellationToken), true);
    }
}
