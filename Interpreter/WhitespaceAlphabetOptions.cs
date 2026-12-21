using Esolang.Whitespace.Parser;
using System.CommandLine;

namespace Esolang.Whitespace.Interpreter;

/// <summary>
/// The alphabet options of the dotnet-whitespace CLI: a predefined
/// syntax selection (<c>--syntax raw|stl|symbols</c>) or a custom
/// alphabet given as three token strings
/// (<c>--alphabet-space</c> / <c>--alphabet-tab</c> /
/// <c>--alphabet-linefeed</c>). The source-alphabet options are
/// recursive, so they can be given before or after a subcommand; the
/// <c>convert</c> subcommand adds a second, <c>--to-</c>-prefixed set
/// for the destination alphabet. An alphabet is only an encoding at
/// the parse/format boundary: it is not part of a program's identity,
/// and state tokens always embed canonical S/T/L source, so programs
/// and tokens move freely between alphabets.
/// </summary>
public sealed class WhitespaceAlphabetOptions
{
    readonly Option<string?> syntax;
    readonly Option<string?> space;
    readonly Option<string?> tab;
    readonly Option<string?> linefeed;
    readonly string prefix;

    WhitespaceAlphabetOptions(
        string prefix,
        Option<string?> syntax,
        Option<string?> space,
        Option<string?> tab,
        Option<string?> linefeed)
    {
        this.prefix = prefix;
        this.syntax = syntax;
        this.space = space;
        this.tab = tab;
        this.linefeed = linefeed;
    }

    /// <summary>
    /// Adds alphabet options to a command. With an empty
    /// <paramref name="prefix"/> these are the source-alphabet options
    /// (<c>--syntax</c>, <c>--alphabet-*</c>); with prefix
    /// <c>"to-"</c> they are the convert destination options
    /// (<c>--to-syntax</c>, <c>--to-alphabet-*</c>).
    /// </summary>
    /// <param name="command">The command to add the options to.</param>
    /// <param name="prefix">Option name prefix: <c>""</c> or <c>"to-"</c>.</param>
    /// <param name="recursive">Whether the options also apply to subcommands.</param>
    /// <returns>The option binder.</returns>
    public static WhitespaceAlphabetOptions AddTo(Command command, string prefix, bool recursive)
    {
        var destination = prefix.Length > 0;
        var syntax = new Option<string?>($"--{prefix}syntax")
        {
            Description = destination
                ? "Destination alphabet for convert: \"raw\" (space/tab/linefeed), \"stl\" (visible S/T/L), or \"symbols\" (visible \u2423/\u21e5/\u23ce). Default: stl when converting from raw, otherwise raw. Cannot be combined with --to-alphabet-*."
                : "Source alphabet: \"raw\" (space/tab/linefeed, the default; .ws files), \"stl\" (visible S/T/L), or \"symbols\" (visible \u2423/\u21e5/\u23ce). Cannot be combined with --alphabet-*.",
            DefaultValueFactory = _ => null,
            Recursive = recursive,
        };
        var space = new Option<string?>($"--{prefix}alphabet-space")
        {
            Description = $"Token standing for Space in a custom {(destination ? "destination" : "source")} alphabet. Give all three --{prefix}alphabet-* options together; tokens must be non-empty and pairwise distinct (multi-character tokens are allowed, longest match wins).",
            DefaultValueFactory = _ => null,
            Recursive = recursive,
        };
        var tab = new Option<string?>($"--{prefix}alphabet-tab")
        {
            Description = $"Token standing for Tab in a custom {(destination ? "destination" : "source")} alphabet (see --{prefix}alphabet-space).",
            DefaultValueFactory = _ => null,
            Recursive = recursive,
        };
        var linefeed = new Option<string?>($"--{prefix}alphabet-linefeed")
        {
            Description = $"Token standing for Linefeed in a custom {(destination ? "destination" : "source")} alphabet (see --{prefix}alphabet-space).",
            DefaultValueFactory = _ => null,
            Recursive = recursive,
        };
        command.Options.Add(syntax);
        command.Options.Add(space);
        command.Options.Add(tab);
        command.Options.Add(linefeed);
        return new WhitespaceAlphabetOptions(prefix, syntax, space, tab, linefeed);
    }

    /// <summary>
    /// Resolves the alphabet selected on the command line. When no
    /// alphabet option was given, <paramref name="alphabet"/> is the
    /// raw alphabet and <paramref name="specified"/> is
    /// <see langword="false"/> (the convert subcommand uses that to
    /// pick its destination default).
    /// </summary>
    /// <param name="parseResult">The parsed command line.</param>
    /// <param name="alphabet">The resolved alphabet (raw when unspecified or invalid).</param>
    /// <param name="specified">Whether any alphabet option was given explicitly.</param>
    /// <param name="error">The validation error, or null on success.</param>
    /// <returns>Whether the options form a valid alphabet selection.</returns>
    public bool TryResolve(
        ParseResult parseResult,
        out WhitespaceAlphabet alphabet,
        out bool specified,
        out string? error)
    {
        var syntaxValue = parseResult.GetValue(syntax);
        var spaceValue = parseResult.GetValue(space);
        var tabValue = parseResult.GetValue(tab);
        var linefeedValue = parseResult.GetValue(linefeed);
        var customCount = (spaceValue is not null ? 1 : 0)
            + (tabValue is not null ? 1 : 0)
            + (linefeedValue is not null ? 1 : 0);
        specified = syntaxValue is not null || customCount > 0;
        alphabet = WhitespaceAlphabet.Raw;
        error = null;

        if (syntaxValue is not null && customCount > 0)
        {
            error = $"--{prefix}syntax and --{prefix}alphabet-* cannot be specified together.";
            return false;
        }
        if (customCount is > 0 and < 3)
        {
            error = $"--{prefix}alphabet-space, --{prefix}alphabet-tab, and --{prefix}alphabet-linefeed must be specified together.";
            return false;
        }
        if (customCount == 3)
        {
            try
            {
                alphabet = WhitespaceAlphabet.Create(spaceValue!, tabValue!, linefeedValue!);
            }
            catch (ArgumentException ex)
            {
                error = $"Invalid custom alphabet: {ex.Message}";
                return false;
            }
            return true;
        }
        if (syntaxValue is not null)
        {
            switch (syntaxValue.Trim().ToLowerInvariant())
            {
                case "raw":
                    alphabet = WhitespaceAlphabet.Raw;
                    return true;
                case "stl":
                    alphabet = WhitespaceAlphabet.Stl;
                    return true;
                case "symbols":
                    alphabet = WhitespaceAlphabet.Symbols;
                    return true;
                default:
                    error = $"--{prefix}syntax must be \"raw\", \"stl\", or \"symbols\".";
                    return false;
            }
        }
        return true;
    }
}
