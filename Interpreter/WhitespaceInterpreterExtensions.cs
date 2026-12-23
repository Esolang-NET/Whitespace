using System.CommandLine;

namespace Esolang.Whitespace.Interpreter;

/// <summary>
/// Extension methods for building the Whitespace interpreter command-line interface.
/// </summary>
public static class WhitespaceInterpreterExtensions
{
    /// <summary>
    /// Builds the root command for the dotnet-whitespace CLI: console
    /// execution of a .ws file (or <c>--source</c> text) in the raw
    /// alphabet by default, the bounded <c>--state</c> /
    /// <c>--max-steps</c> resume form, the <c>step</c> subcommand,
    /// and the <c>convert</c> subcommand between raw and visible or
    /// custom alphabets. The alphabet options
    /// (<c>--syntax</c> / <c>--alphabet-*</c>) are recursive and
    /// apply to every form.
    /// </summary>
    /// <typeparam name="T">The command type.</typeparam>
    /// <param name="rootCommand">The root command to configure.</param>
    /// <returns>The configured root command.</returns>
    public static T AddWhitespaceCommands<T>(this T rootCommand)
        where T : Command
    {
        var alphabetOptions = WhitespaceAlphabetOptions.AddTo(
            rootCommand, prefix: string.Empty, recursive: true);

        var pathArgument = PathArgument();
        var sourceOption = SourceOption();
        var stateOption = StateOption();
        var maxStepsOption = new Option<long?>("--max-steps")
        {
            Description = "Maximum steps to execute in this run (with --state, additional steps beyond the token's cumulative count; one step is one instruction, including mark and end). Specifying --state, --max-steps, --input, --json, --timeout-ms, or --max-output-bytes switches to the bounded form: input is supplied up front and declared complete, and the status and state token are reported on standard error (or as JSON with --json). Exit codes in the bounded form: 0 completed/step_limit/output_limit, 124 timeout, 1 error.",
            DefaultValueFactory = _ => null,
        };
        var inputOption = InputOption(
            "Input text supplied up front (\"-\" reads standard input in full). The bounded form declares the input complete: read-char past the end stores NUL and read-number past the end stores zero. With --state, pass only the input beyond the token's inputConsumed, re-supplying any unconsumed remainder; appending input to a token issued with the input closed is an error.");
        var jsonOption = JsonOption(
            "Write the run result as JSON (the MCP whitespace_run result shape, including stateToken) to standard output.");
        var timeoutMsOption = TimeoutOption();
        var maxOutputBytesOption = MaxOutputOption();

        rootCommand.Description =
            "Run Whitespace programs from .ws files (raw space/tab/linefeed by default) or --source text, resume from a state token, step through execution, decode a state token to JSON or turn state JSON back into a token (state subcommand), or convert between raw and visible/custom alphabets.";
        rootCommand.Arguments.Add(pathArgument);
        rootCommand.Options.Add(sourceOption);
        rootCommand.Options.Add(stateOption);
        rootCommand.Options.Add(maxStepsOption);
        rootCommand.Options.Add(inputOption);
        rootCommand.Options.Add(jsonOption);
        rootCommand.Options.Add(timeoutMsOption);
        rootCommand.Options.Add(maxOutputBytesOption);
        rootCommand.Add(BuildStepCommand(alphabetOptions));
        rootCommand.Add(BuildStateCommand(alphabetOptions));
        rootCommand.Add(BuildConvertCommand(alphabetOptions));

        rootCommand.SetAction((parseResult, cancellationToken) =>
            WhitespaceCommandActions.RunRootAsync(
                parseResult,
                alphabetOptions,
                parseResult.GetValue(pathArgument),
                parseResult.GetValue(sourceOption),
                parseResult.GetValue(stateOption),
                parseResult.GetValue(maxStepsOption),
                parseResult.GetValue(inputOption),
                parseResult.GetValue(jsonOption),
                parseResult.GetValue(timeoutMsOption),
                parseResult.GetValue(maxOutputBytesOption),
                cancellationToken));
        return rootCommand;
    }

    static Command BuildStepCommand(WhitespaceAlphabetOptions alphabetOptions)
    {
        var pathArgument = PathArgument();
        var sourceOption = SourceOption();
        var stepsOption = new Option<long?>("--steps")
        {
            Description = "Total step count to reach from the start (default 1000, no upper limit; 0 observes the initial state; one step is one instruction, including mark and end). Mutually exclusive with --state.",
            DefaultValueFactory = _ => null,
        };
        var advanceStepsOption = new Option<long?>("--advance-steps")
        {
            Description = "Step increment to execute when resuming with --state (default 1000; 0 observes the resumed state).",
            DefaultValueFactory = _ => null,
        };
        var stateOption = StateOption();
        var inputOption = InputOption(
            "Input text in full (\"-\" reads standard input in full and implies --input-closed); when resuming, only the input beyond the previous inputConsumed, re-supplying any unconsumed remainder. Exhausting it (including an unterminated number line) stops with waiting_input unless --input-closed is specified; a token issued with the input closed stays closed when resuming and rejects appended input.");
        var inputClosedOption = new Option<bool>("--input-closed")
        {
            Description = "Declare the input complete: read-char past the end stores NUL and read-number past the end stores zero instead of stopping with waiting_input. The declaration is stored in the issued state token once the input was fully consumed.",
            DefaultValueFactory = _ => false,
        };
        var jsonOption = JsonOption(
            "Write the step result as JSON (the MCP whitespace_step result shape, including stateToken) to standard output.");
        var timeoutMsOption = TimeoutOption();
        var maxOutputBytesOption = MaxOutputOption();

        var stepCommand = new Command(
            "step",
            "Execute up to a step count and show the interpreter state: program output on standard output, status and state (program counter, stack, heap, call stack, and the stateToken to resume from) on standard error, or the MCP whitespace_step JSON shape with --json. Exit codes: 0 completed/paused/output_limit, 3 waiting_input, 124 timeout, 1 error.")
        {
            pathArgument,
            sourceOption,
            stepsOption,
            advanceStepsOption,
            stateOption,
            inputOption,
            inputClosedOption,
            jsonOption,
            timeoutMsOption,
            maxOutputBytesOption,
        };
        stepCommand.SetAction((parseResult, cancellationToken) =>
            WhitespaceCommandActions.StepAsync(
                parseResult,
                alphabetOptions,
                parseResult.GetValue(pathArgument),
                parseResult.GetValue(sourceOption),
                parseResult.GetValue(stepsOption),
                parseResult.GetValue(advanceStepsOption),
                parseResult.GetValue(stateOption),
                parseResult.GetValue(inputOption),
                parseResult.GetValue(inputClosedOption),
                parseResult.GetValue(jsonOption),
                parseResult.GetValue(timeoutMsOption),
                parseResult.GetValue(maxOutputBytesOption),
                cancellationToken));
        return stepCommand;
    }

    static Command BuildStateCommand(WhitespaceAlphabetOptions alphabetOptions)
    {
        var tokenArgument = new Argument<string?>("token")
        {
            Description = "State token from a previous step/run result (or the dotnet-whitespace-mcp server) to decode. The token embeds canonical S/T/L source, so the alphabet the program was written in need not be repeated; a hash-only token decodes without a source and shows the source hash instead. Omit it when using --from-json.",
            Arity = ArgumentArity.ZeroOrOne,
        };
        var fromJsonOption = new Option<string?>("--from-json")
        {
            Description = "Reverse direction: read a state JSON document (as written by this subcommand, possibly edited) from this file (\"-\" reads standard input in full) and write the state token it describes to standard output. The document must embed the source (sr, canonical S/T/L): a hash-only document (sh without sr) and a completed state (x.pc at the end of the program) are refused, as are unknown/duplicate keys, non-canonical decimal strings, duplicate heap addresses, and addresses outside the program. Cannot be combined with the token argument, the verification path, --source, or --syntax/--alphabet-* (sr is always canonical S/T/L). There is no --force: Whitespace has no fingerprint state that a reverse conversion would have to drop or restore.",
            DefaultValueFactory = _ => null,
        };
        var pathArgument = new Argument<string?>("path")
        {
            Description = "Optional Whitespace source file to verify against the token (compared by canonical S/T/L form, so any alphabet selected by --syntax/--alphabet-* works; the supplied source is not echoed in the JSON).",
            Arity = ArgumentArity.ZeroOrOne,
        };
        var sourceOption = new Option<string?>("--source")
        {
            Description = "Optional inline Whitespace source text to verify against the token instead of a file, in the alphabet selected by --syntax/--alphabet-* (default raw). The alphabet options describe only this supplied source, never the token: the token's embedded source is always canonical S/T/L.",
            DefaultValueFactory = _ => null,
        };
        var stateCommand = new Command(
            "state",
            "Decode a state token and write its contents as compact JSON, or with --from-json turn a state JSON document back into a state token. Keys are short and null/false/zero/empty collections are omitted, so an absent key reads as that default: v format version, lg language tag (4 for Whitespace), sr embedded canonical S/T/L source or sh hex source hash (hash-only token), st cumulative steps, ic input consumed, cl input closed, x machine state (pc next instruction index, s data stack as decimal strings bottom first, h heap [address, value] decimal-string pairs, cs call stack return addresses, li last completed instruction index; li absent means none is recorded, and li 0 is written when present). No syntax/alphabet field is carried because the embedded source is always canonical S/T/L; --syntax/--alphabet-* only describe an optional verification source (path or --source), which must match the token. Exit codes: 0 decoded/encoded, 1 error.")
        {
            tokenArgument,
            pathArgument,
            sourceOption,
            fromJsonOption,
        };
        stateCommand.SetAction((parseResult, cancellationToken) =>
            WhitespaceCommandActions.StateAsync(
                parseResult,
                alphabetOptions,
                parseResult.GetValue(tokenArgument),
                parseResult.GetValue(pathArgument),
                parseResult.GetValue(sourceOption),
                parseResult.GetValue(fromJsonOption),
                cancellationToken));
        return stateCommand;
    }

    static Command BuildConvertCommand(WhitespaceAlphabetOptions alphabetOptions)
    {
        var pathArgument = PathArgument();
        var sourceOption = SourceOption();
        var outputOption = new Option<string?>("--output", "-o")
        {
            Description = "Write the converted source to this file (UTF-8 without a BOM) instead of standard output (\"-\" is standard output). The converted text is written exactly, without a trailing newline.",
            DefaultValueFactory = _ => null,
        };
        var convertCommand = new Command(
            "convert",
            "Convert Whitespace source between alphabets at the token level: raw .ws to visible S/T/L or symbols (or a custom alphabet), and back. Comments are dropped; the program is not required to be valid. The source alphabet is selected with --syntax/--alphabet-* (default raw), the destination with --to-syntax/--to-alphabet-* (default stl from raw, raw otherwise).")
        {
            pathArgument,
            sourceOption,
            outputOption,
        };
        var toAlphabetOptions = WhitespaceAlphabetOptions.AddTo(
            convertCommand, prefix: "to-", recursive: false);
        convertCommand.SetAction((parseResult, cancellationToken) =>
            WhitespaceCommandActions.ConvertAsync(
                parseResult,
                alphabetOptions,
                toAlphabetOptions,
                parseResult.GetValue(pathArgument),
                parseResult.GetValue(sourceOption),
                parseResult.GetValue(outputOption),
                cancellationToken));
        return convertCommand;
    }

    static Argument<string?> PathArgument() => new("path")
    {
        Description = "Path to a Whitespace source file (.ws, raw space/tab/linefeed unless --syntax/--alphabet-* selects another alphabet; omit when using --source or resuming with --state).",
        Arity = ArgumentArity.ZeroOrOne,
    };

    static Option<string?> SourceOption() => new("--source")
    {
        Description = "Inline Whitespace source text to use instead of a file, in the alphabet selected by --syntax/--alphabet-* (default raw). With --state, a supplied source must match the token (compared by canonical S/T/L form, so any alphabet works).",
        DefaultValueFactory = _ => null,
    };

    static Option<string?> StateOption() => new("--state")
    {
        Description = "State token from a previous step/run result to resume from, without re-executing (path and --source may be omitted when the token embeds the source; a supplied source must match the token). Tokens embed canonical S/T/L source, so the original alphabet need not be repeated, and tokens are interchangeable with the dotnet-whitespace-mcp server.",
        DefaultValueFactory = _ => null,
    };

    static Option<string?> InputOption(string description) => new("--input")
    {
        Description = description,
        DefaultValueFactory = _ => null,
    };

    static Option<bool> JsonOption(string description) => new("--json")
    {
        Description = description,
        DefaultValueFactory = _ => false,
    };

    static Option<int?> TimeoutOption() => new("--timeout-ms")
    {
        Description = "Execution timeout in milliseconds (default: none).",
        DefaultValueFactory = _ => null,
    };

    static Option<long?> MaxOutputOption() => new("--max-output-bytes")
    {
        Description = "Maximum output bytes returned, counted as UTF-8 bytes (default: none).",
        DefaultValueFactory = _ => null,
    };
}
