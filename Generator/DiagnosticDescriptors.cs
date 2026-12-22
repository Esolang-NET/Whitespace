using Microsoft.CodeAnalysis;

namespace Esolang.Whitespace.Generator;

/// <summary>
/// Provides diagnostic definitions reported during source generation.
/// </summary>
public static class DiagnosticDescriptors
{
    const string Category = "Whitespace";

    /// <summary>
    /// WS0001: Invalid source parameter.
    /// </summary>
    public static readonly DiagnosticDescriptor InvalidSourceParameter = new(
        id: "WS0001",
        title: "Invalid source parameter",
        messageFormat: "The method '{0}' must specify exactly one Whitespace source: an inline source argument or a SourcePath, and neither may be null",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0002: Unsupported return type.
    /// </summary>
    public static readonly DiagnosticDescriptor InvalidReturnType = new(
        id: "WS0002",
        title: "Unsupported return type",
        messageFormat: "The method return type '{0}' is not supported for Whitespace code generation",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0003: Unsupported parameter type.
    /// </summary>
    public static readonly DiagnosticDescriptor InvalidParameter = new(
        id: "WS0003",
        title: "Unsupported parameter type",
        messageFormat: "The parameter '{0}' of the method has an unsupported type",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0004: Duplicate parameter type.
    /// </summary>
    public static readonly DiagnosticDescriptor DuplicateParameter = new(
        id: "WS0004",
        title: "Duplicate parameter type",
        messageFormat: "The parameter type '{0}' is duplicated and not supported",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0005: Unsupported parameter pattern.
    /// </summary>
    public static readonly DiagnosticDescriptor NotSupportParameterPattern = new(
        id: "WS0005",
        title: "Unsupported parameter pattern",
        messageFormat: "The method '{0}' uses an unsupported parameter combination (at most one input, one output, one CancellationToken, and one ILogger, none by ref/out/in/ref readonly)",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0006: Return type and output parameter conflict.
    /// </summary>
    public static readonly DiagnosticDescriptor NotSupportParameterAndReturnTypePattern = new(
        id: "WS0006",
        title: "Return type and output parameter conflict",
        messageFormat: "The output parameter type '{0}' cannot be combined with return type '{1}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0007: Required output interface not provided.
    /// </summary>
    public static readonly DiagnosticDescriptor RequiredOutputInterface = new(
        id: "WS0007",
        title: "Required output interface not provided",
        messageFormat: "The Whitespace source requires output, but the method '{0}' does not provide an output mechanism",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0008: Required input interface not provided.
    /// </summary>
    public static readonly DiagnosticDescriptor RequiredInputInterface = new(
        id: "WS0008",
        title: "Required input interface not provided",
        messageFormat: "The Whitespace source requires input, but the method '{0}' does not provide an input mechanism",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0009: Input interface provided but not required.
    /// </summary>
    public static readonly DiagnosticDescriptor UnusedInputParameter = new(
        id: "WS0009",
        title: "Input interface provided but not required",
        messageFormat: "The Whitespace source does not require input, but the method provides input parameter '{0}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Hidden,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0010: Language version may be too low for generated code.
    /// </summary>
    public static readonly DiagnosticDescriptor LanguageVersionTooLow = new(
        id: "WS0010",
        title: "Language version may be too low",
        messageFormat: "The method '{0}' may require C# 9.0 or later, but the current language version is '{1}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0011: Method must be partial.
    /// </summary>
    public static readonly DiagnosticDescriptor MethodMustBePartial = new(
        id: "WS0011",
        title: "Method must be partial",
        messageFormat: "The method '{0}' must be declared as 'partial'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0012: Output interface provided but not required.
    /// </summary>
    public static readonly DiagnosticDescriptor UnusedOutputParameter = new(
        id: "WS0012",
        title: "Output interface provided but not required",
        messageFormat: "The Whitespace source does not require output, but the method provides an output parameter of type '{0}'",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Hidden,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0013: Whitespace parse error.
    /// </summary>
    public static readonly DiagnosticDescriptor ParseError = new(
        id: "WS0013",
        title: "Whitespace parse error",
        messageFormat: "The Whitespace source for method '{0}' could not be parsed: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0014: Undefined label.
    /// </summary>
    public static readonly DiagnosticDescriptor UndefinedLabel = new(
        id: "WS0014",
        title: "Undefined label",
        messageFormat: "The Whitespace source for method '{0}' references an undefined label: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0015: Duplicate label.
    /// </summary>
    public static readonly DiagnosticDescriptor DuplicateLabel = new(
        id: "WS0015",
        title: "Duplicate label",
        messageFormat: "The Whitespace source for method '{0}' defines a label more than once: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0016: Invalid alphabet specification.
    /// </summary>
    public static readonly DiagnosticDescriptor InvalidAlphabet = new(
        id: "WS0016",
        title: "Invalid alphabet specification",
        messageFormat: "The alphabet specification for method '{0}' is invalid: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0017: Conflicting specification.
    /// </summary>
    public static readonly DiagnosticDescriptor ConflictingSpecification = new(
        id: "WS0017",
        title: "Conflicting specification",
        messageFormat: "The specification for method '{0}' is conflicting: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0018: Source file not found.
    /// </summary>
    public static readonly DiagnosticDescriptor SourceFileNotFound = new(
        id: "WS0018",
        title: "Source file not found",
        messageFormat: "The Whitespace source file '{0}' could not be found in AdditionalFiles (add it as a WhitespaceProgram item)",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0019: Ambiguous source file.
    /// </summary>
    public static readonly DiagnosticDescriptor AmbiguousSourceFile = new(
        id: "WS0019",
        title: "Ambiguous source file",
        messageFormat: "The Whitespace source path '{0}' does not uniquely match an AdditionalFiles path (candidates: {1}); the first candidate is used, so specify a more specific path or set WhitespaceLogicalPath to disambiguate",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0020: Logger provided but not required.
    /// </summary>
    public static readonly DiagnosticDescriptor UnusedLoggerParameter = new(
        id: "WS0020",
        title: "Logger provided but not required",
        messageFormat: "The Whitespace source is empty, so the logger provided for method '{0}' is never used",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Hidden,
        isEnabledByDefault: true);

    /// <summary>
    /// WS0021: CancellationToken provided but not required.
    /// </summary>
    public static readonly DiagnosticDescriptor UnusedCancellationTokenParameter = new(
        id: "WS0021",
        title: "CancellationToken provided but not required",
        messageFormat: "The Whitespace source is empty, so the CancellationToken parameter '{0}' is never checked",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Hidden,
        isEnabledByDefault: true);
}
