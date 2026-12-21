using System.Collections.Immutable;
using Basic.Reference.Assemblies;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.Logging;

namespace Esolang.Whitespace.Generator.Tests;

// Shared in-memory driver harness: the generator only runs in this
// process (and is therefore only measured) when tests drive it
// directly, unlike the coverage probe where it runs inside the
// compiler during that project's build.
static class GeneratorHarness
{
    public const string PrintA = "SSSTSSSSSTLTLSSLLL";
    public const string Hi = "SSSTSSTSSSLTLSSSSSTTSTSSTLTLSSSSSTSTSLTLSSLLL";
    public const string NoOutput = "SSSTLSSSTSLTSSSSLLLLL";
    public const string EchoChar = "SSSLTLTSSSSLTTTTLSSLLL";
    public const string EchoNumber = "SSSLTLTTSSSLTTTTLSTLLL";
    public const string ReadBoth = "SSSLTLTSSSSTLTLTTSSSLTTTTLSSSSSTLTTTTLSTLLL";
    public const string Arithmetic = "SSSTSTSLSSSTTLTSSSSSSTSTLTSSTSSSTSSLTSSLSSSTSTLTSTSTLSTSSTTTTLSSSTSLTSTSTLSTSSTTTTLSSSTSLTSTTTLSTSSSTTTLSSTTSLTSTSTLSTSSSTTTLSSTTSLTSTTTLSTSSSTTSLSSSTTLTSTSTLSTSSSTTSLSSSTTLTSTTTLSTLLL";
    public const string StackOps = "SSSTLSSSTSLSSSTTLSTSSTSLTLSTSLTTLSTSLSTLSTSTLSTLTLSTSSSTSSTLSSSTSSSLSTLSLTLSTTLSTSSSTTTLSLLLLL";
    public const string HeapOps = "SSSLSSSTSSSSSTLTTSSSSTLSSSTSSSSTSLTTSSSSLTTTTLSSSSSTLTTTTLSSSSSTSLTTTTLSTSSSLSSSTSSSSTTLTTSSSSLTTTTLSSLLL";
    public const string Flow = "LSTSLLSTSLLSLTLLSSTLSSSTLLTSSSLSSSTSSSSTSLTLSSLSSSSLSSSTLLTTSTLSSSTSSSSTTLTLSSLSSSTLLLLLSSSLSSSTSSSSSTLTLSSLTL";
    public const string BigNumbers = "SSSTSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSLTLSTSSSTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTLTLSTSSTTSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSLTLSTSSTTSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSLTLSTLLL";
    public const string Header = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.IO.Pipelines;
        using System.Runtime.CompilerServices;
        using System.Threading;
        using System.Threading.Tasks;
        using Microsoft.Extensions.Logging;
        using Esolang.Whitespace;

        """;

    public sealed class TestAdditionalText(string path, string? text) : AdditionalText
    {
        public override string Path { get; } = path;

        public override SourceText? GetText(CancellationToken cancellationToken = default)
            => text is null ? null : SourceText.From(text);
    }

    sealed class TestAnalyzerConfigOptions(string? logicalPath) : AnalyzerConfigOptions
    {
        public override bool TryGetValue(string key, out string value)
        {
            value = key == "build_metadata.AdditionalFiles.WhitespaceLogicalPath"
                ? logicalPath!
                : null!;
            return value is not null;
        }
    }

    sealed class TestAnalyzerConfigOptionsProvider(
        IReadOnlyDictionary<string, string> logicalPaths)
        : AnalyzerConfigOptionsProvider
    {
        static readonly AnalyzerConfigOptions Empty = new TestAnalyzerConfigOptions(null);

        public override AnalyzerConfigOptions GlobalOptions => Empty;

        public override AnalyzerConfigOptions GetOptions(SyntaxTree tree) => Empty;

        public override AnalyzerConfigOptions GetOptions(AdditionalText text)
            => logicalPaths.TryGetValue(text.Path, out var logicalPath)
                ? new TestAnalyzerConfigOptions(logicalPath)
                : Empty;
    }

    public static AnalyzerConfigOptionsProvider LogicalPaths(
        params (string PhysicalPath, string LogicalPath)[] paths)
        => new TestAnalyzerConfigOptionsProvider(
            paths.ToDictionary(static pair => pair.PhysicalPath, static pair => pair.LogicalPath));

    // Reference assemblies must match the test host's target framework:
    // feeding net11 references to a net10 (or net48) host makes the
    // emitted assembly unloadable and breaks type identity for the
    // runtime assemblies added below (ILogger, PipeReader, ...).
    // Same shape as the sibling language generator tests.
    static ImmutableArray<MetadataReference> CreateReferences()
    {
        IEnumerable<PortableExecutableReference> references =
#if NET11_0_OR_GREATER
            Net110.References.All;
#elif NET10_0_OR_GREATER
            Net100.References.All;
#elif NET472_OR_GREATER
            Net472.References.All;
#else
            throw new InvalidOperationException("Unsupported target framework for generator tests.");
#endif
        var referenceList = references.ToList();
        void AddIfMissing(string assemblyName, string location)
        {
            var present = referenceList.Any(reference =>
                string.Equals(
                    Path.GetFileNameWithoutExtension(reference.FilePath),
                    assemblyName,
                    StringComparison.OrdinalIgnoreCase));
            if (!present && !string.IsNullOrWhiteSpace(location))
                referenceList.Add(MetadataReference.CreateFromFile(location));
        }
        AddIfMissing("System.IO.Pipelines", typeof(System.IO.Pipelines.PipeReader).Assembly.Location);
        AddIfMissing("Microsoft.Extensions.Logging.Abstractions", typeof(ILogger).Assembly.Location);
#if !NET
        AddIfMissing("System.Memory", typeof(Memory<>).Assembly.Location);
        referenceList.Add(MetadataReference.CreateFromFile(typeof(ValueTask).Assembly.Location));
        referenceList.Add(MetadataReference.CreateFromFile(typeof(IAsyncEnumerable<>).Assembly.Location));
#endif
        return [.. referenceList];
    }

    public static readonly ImmutableArray<MetadataReference> References = CreateReferences();

    public static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics, string? Generated)
        Run(
            string source,
            AdditionalText[]? additionalTexts = null,
            LanguageVersion? languageVersion = LanguageVersion.CSharp12,
            AnalyzerConfigOptionsProvider? optionsProvider = null)
    {
        var parseOptions = languageVersion is { } version
            ? new CSharpParseOptions(version)
            : CSharpParseOptions.Default;
        var syntaxTree = CSharpSyntaxTree.ParseText(source, parseOptions);
        var compilation = CSharpCompilation.Create(
            "GeneratorTests",
            [syntaxTree],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new MethodGenerator().AsSourceGenerator()],
            additionalTexts: additionalTexts ?? [],
            parseOptions: parseOptions,
            optionsProvider: optionsProvider);
        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation, out var output, out var diagnostics);
        var generated = driver.GetRunResult().Results
            .SelectMany(static result => result.GeneratedSources)
            .FirstOrDefault(static generatedSource =>
                generatedSource.HintName == MethodGenerator.GeneratedMethodsFileName)
            .SourceText?.ToString();
        return (output, diagnostics, generated);
    }

    public static string[] Ids(ImmutableArray<Diagnostic> diagnostics)
        => [.. diagnostics.Select(static diagnostic => diagnostic.Id)];

    public static System.Reflection.Assembly Emit(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
            throw new InvalidOperationException(string.Join(
                "\n", result.Diagnostics
                    .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                    .Select(static diagnostic => diagnostic.ToString())));
#pragma warning disable RS1035 // Test harness loads the emitted assembly to execute generated code.
        return System.Reflection.Assembly.Load(stream.ToArray());
#pragma warning restore RS1035
    }

    public static object? InvokeStatic(
        System.Reflection.Assembly assembly,
        string typeName,
        string methodName,
        params object?[] args)
        => assembly.GetType(typeName)!.GetMethod(methodName)!.Invoke(null, args);
}
