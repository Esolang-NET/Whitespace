using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Esolang.Whitespace.Generator.Tests;

public sealed class WhitespaceMethodGeneratorTests
{
    sealed class TestAdditionalText(string path, string text) : AdditionalText
    {
        public override string Path { get; } = path;
        public override SourceText GetText(CancellationToken cancellationToken = default)
            => SourceText.From(text);
    }

    static (Compilation Output, ImmutableArray<Diagnostic> Diagnostics) RunGenerator(
        string source,
        params AdditionalText[] additionalTexts)
    {
        var syntaxTree = CSharpSyntaxTree.ParseText(
            source, new CSharpParseOptions(LanguageVersion.CSharp12));
        var compilation = CSharpCompilation.Create(
            "GeneratorTests",
            [syntaxTree],
            GeneratorHarness.References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        GeneratorDriver driver = CSharpGeneratorDriver.Create(
            [new MethodGenerator().AsSourceGenerator()],
            additionalTexts: additionalTexts,
            parseOptions: new CSharpParseOptions(LanguageVersion.CSharp12));
        driver = driver.RunGeneratorsAndUpdateCompilation(
            compilation, out var output, out var diagnostics);
        return (output, diagnostics);
    }

    static System.Reflection.Assembly Emit(Compilation compilation)
    {
        using var stream = new MemoryStream();
        var result = compilation.Emit(stream);
        if (!result.Success)
            throw new InvalidOperationException(string.Join(
                "\n", result.Diagnostics.Select(static d => d.ToString())));
        #pragma warning disable RS1035 // Test harness loads the emitted assembly to execute generated code.
        return System.Reflection.Assembly.Load(stream.ToArray());
#pragma warning restore RS1035
    }

    static object? Invoke(System.Reflection.Assembly assembly, string typeName, string methodName, params object?[] args)
        => assembly.GetType(typeName)!.GetMethod(methodName)!.Invoke(null, args);

    [Test]
    public async Task InlineStl_GeneratesExecutableMethod()
    {
        var (output, diagnostics) = RunGenerator("""
            namespace Demo;
            public static partial class Sample
            {
                [Esolang.Whitespace.GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
                public static partial string PrintA();
            }
            """);
        await Assert.That(diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
            .IsEmpty();
        await Assert.That(Invoke(Emit(output), "Demo.Sample", "PrintA")).IsEqualTo("A");
    }

    [Test]
    public async Task InlineCustomAlphabet_AndDefaultsResolution()
    {
        var (output, diagnostics) = RunGenerator("""
            using Esolang.Whitespace;
            namespace Demo;
            [WhitespaceDefaults(Space = "[S]", Tab = "[T]", Linefeed = "[L]")]
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("[S][S][S][T][S][S][S][S][S][T][L][T][L][S][S][L][L][L]")]
                public static partial string PrintA();

                // Method scope wins over the type defaults.
                [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL", Syntax = WhitespaceSyntax.Stl)]
                public static partial string PrintAAgain();
            }
            """);
        await Assert.That(diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
            .IsEmpty();
        var assembly = Emit(output);
        await Assert.That(Invoke(assembly, "Demo.Sample", "PrintA")).IsEqualTo("A");
        await Assert.That(Invoke(assembly, "Demo.Sample", "PrintAAgain")).IsEqualTo("A");
    }

    [Test]
    public async Task AssemblyDefaults_Apply()
    {
        var (output, diagnostics) = RunGenerator("""
            using Esolang.Whitespace;
            [assembly: WhitespaceDefaults(Syntax = WhitespaceSyntax.Symbols)]
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("\u2423\u2423\u2423\u21e5\u2423\u2423\u2423\u2423\u2423\u21e5\u23ce\u21e5\u23ce\u2423\u2423\u23ce\u23ce\u23ce")]
                public static partial string PrintA();
            }
            """);
        await Assert.That(diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
            .IsEmpty();
        await Assert.That(Invoke(Emit(output), "Demo.Sample", "PrintA")).IsEqualTo("A");
    }

    [Test]
    public async Task SourcePath_RawFile_GeneratesExecutableMethod()
    {
        var raw = "SSSTSSSSSTLTLSSLLL".Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');
        var (output, diagnostics) = RunGenerator(
            """
            namespace Demo;
            public static partial class Sample
            {
                [Esolang.Whitespace.GenerateWhitespaceMethod(SourcePath = "program.ws")]
                public static partial string PrintA();
            }
            """,
            new TestAdditionalText("program.ws", raw));
        await Assert.That(diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
            .IsEmpty();
        await Assert.That(Invoke(Emit(output), "Demo.Sample", "PrintA")).IsEqualTo("A");
    }

    [Test]
    public async Task FactorialRecursion_GeneratedCodeExecutes()
    {
        // fact(10) via call/return, output-number.
        var program =
            "SSSTSTSL" +          // push 10
            "LSTSL" +             // call S
            "TLST" +              // output-number
            "LLL" +               // end
            "LSSSL" +             // mark S
            "SLS" + "LTSTL" +     // dup; jump-if-zero T
            "SLS" + "SSSTL" + "TSST" + "LSTSL" + "TSSL" + "LTL" +
            "LSSTL" +             // mark T
            "SLL" + "SSSTL" + "LTL";
        var (output, diagnostics) = RunGenerator($$"""
            namespace Demo;
            public static partial class Sample
            {
                [Esolang.Whitespace.GenerateWhitespaceMethod("{{program}}")]
                public static partial string Factorial();
            }
            """);
        await Assert.That(diagnostics.Where(static d => d.Severity == DiagnosticSeverity.Error))
            .IsEmpty();
        // output-number appends Environment.NewLine.
#pragma warning disable RS1035 // The expected newline is the platform one the generated code uses.
        await Assert.That(Invoke(Emit(output), "Demo.Sample", "Factorial"))
            .IsEqualTo("3628800" + Environment.NewLine);
#pragma warning restore RS1035
    }

    [Test]
    public async Task Diagnostics_ParseAndLabelErrors()
    {
        var (_, parseDiagnostics) = RunGenerator("""
            namespace Demo;
            public static partial class Sample
            {
                [Esolang.Whitespace.GenerateWhitespaceMethod("STT")]
                public static partial string Bad();
            }
            """);
        await Assert.That(parseDiagnostics.Select(static d => d.Id)).Contains("WS0013");

        var (_, labelDiagnostics) = RunGenerator("""
            namespace Demo;
            public static partial class Sample
            {
                [Esolang.Whitespace.GenerateWhitespaceMethod("LSTTL")]
                public static partial string Bad();
            }
            """);
        await Assert.That(labelDiagnostics.Select(static d => d.Id)).Contains("WS0014");

        var (_, duplicateDiagnostics) = RunGenerator("""
            namespace Demo;
            public static partial class Sample
            {
                [Esolang.Whitespace.GenerateWhitespaceMethod("LSSSLLSSSL")]
                public static partial string Bad();
            }
            """);
        await Assert.That(duplicateDiagnostics.Select(static d => d.Id)).Contains("WS0015");
    }

    [Test]
    public async Task Diagnostics_InvalidAlphabetAndConflicts()
    {
        var (_, diagnostics) = RunGenerator("""
            using Esolang.Whitespace;
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("SSSL", Space = "S", Tab = "S", Linefeed = "L")]
                public static partial string Bad();
            }
            """);
        await Assert.That(diagnostics.Select(static d => d.Id)).Contains("WS0016");

        var (_, conflictDiagnostics) = RunGenerator("""
            using Esolang.Whitespace;
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("SSSL", Syntax = WhitespaceSyntax.Stl, Space = "S", Tab = "T", Linefeed = "L")]
                public static partial string Bad();
            }
            """);
        await Assert.That(conflictDiagnostics.Select(static d => d.Id)).Contains("WS0017");
    }
}
