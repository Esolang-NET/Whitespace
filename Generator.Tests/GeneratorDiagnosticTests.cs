using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Esolang.Whitespace.Generator.Tests;

// Diagnostic paths (WS0001-WS0021), alphabet/defaults resolution, and
// SourcePath matching, driven in-process through the generator.
public sealed class GeneratorDiagnosticTests
{
    static string Wrap(string body) => $$"""
        {{GeneratorHarness.Header}}
        namespace Demo;
        public static partial class Sample
        {
        {{body}}
        }
        """;

    static async Task AssertDiagnostic(string source, string expectedId)
    {
        var (_, diagnostics, _) = GeneratorHarness.Run(source);
        if (!GeneratorHarness.Ids(diagnostics).Contains(expectedId))
            throw new InvalidOperationException(
                $"Expected {expectedId} in [{string.Join(", ", GeneratorHarness.Ids(diagnostics))}] for: {source}");
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains(expectedId);
    }

    [Test]
    public async Task SourceSelectionDiagnostics()
    {
        // WS0001: null inline source, null/blank SourcePath, neither.
        await AssertDiagnostic(Wrap("""
            [GenerateWhitespaceMethod(null)]
            public static partial string M();
            """), "WS0001");
        await AssertDiagnostic(Wrap("""
            [GenerateWhitespaceMethod(SourcePath = null)]
            public static partial string M();
            """), "WS0001");
        await AssertDiagnostic(Wrap("""
            [GenerateWhitespaceMethod(SourcePath = "  ")]
            public static partial string M();
            """), "WS0001");
        await AssertDiagnostic(Wrap("""
            [GenerateWhitespaceMethod]
            public static partial string M();
            """), "WS0001");

        // WS0017: inline source and SourcePath together.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}", SourcePath = "program.ws")]
            public static partial string M();
            """), "WS0017");

        // WS0018: SourcePath matches no AdditionalFiles entry.
        await AssertDiagnostic(Wrap("""
            [GenerateWhitespaceMethod(SourcePath = "missing.ws")]
            public static partial string M();
            """), "WS0018");
    }

    [Test]
    public async Task PartialAndLanguageVersionDiagnostics()
    {
        // WS0011: not partial. A valid sibling still generates.
        var (_, diagnostics, generated) = GeneratorHarness.Run(Wrap($$"""
            [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
            public static string NotPartial() => "";

            [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
            public static partial string Valid();
            """));
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains("WS0011");
        await Assert.That(generated!.Contains("Valid")).IsTrue();
        await Assert.That(generated.Contains("NotPartial")).IsFalse();

        // No attributed methods at all: nothing is generated.
        var (_, emptyDiagnostics, emptyGenerated) = GeneratorHarness.Run("""
            namespace Demo;
            public static class Sample { public static string M() => ""; }
            """);
        await Assert.That(emptyDiagnostics).IsEmpty();
        await Assert.That(emptyGenerated).IsNull();

        // WS0010 below C# 9; C# 9 and Default are accepted.
        var source = Wrap($$"""
            [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
            public static partial string M();
            """);
        var (_, lowDiagnostics, _) = GeneratorHarness.Run(
            source, languageVersion: LanguageVersion.CSharp8);
        await Assert.That(GeneratorHarness.Ids(lowDiagnostics)).Contains("WS0010");
        foreach (var version in new LanguageVersion?[]
                 { LanguageVersion.CSharp9, LanguageVersion.Default, null })
        {
            var (_, versionDiagnostics, _) = GeneratorHarness.Run(
                source, languageVersion: version);
            await Assert.That(GeneratorHarness.Ids(versionDiagnostics))
                .DoesNotContain("WS0010");
        }
    }

    [Test]
    public async Task SignatureBindingDiagnostics()
    {
        var printA = GeneratorHarness.PrintA;
        var echo = GeneratorHarness.EchoChar;
        var cases = new (string Body, string Id)[]
        {
            // WS0002: unsupported return types, including by-ref.
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial double M();""", "WS0002"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial Task<double> M();""", "WS0002"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial IEnumerable<int> M();""", "WS0002"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial ref string M();""", "WS0002"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial ref readonly string M();""", "WS0002"),
            // WS0003: unsupported parameter type. A string? next to
            // another unsupported parameter is normalized into the
            // input, and the unsupported parameter is reported.
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial string M(int value);""", "WS0003"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string input, int value);""", "WS0003"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? input, int value);""", "WS0003"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(int value, string? input);""", "WS0003"),
            // WS0004: duplicated parameter type.
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string a, string b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(TextReader a, TextReader b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(PipeReader a, PipeReader b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial void M(TextWriter a, TextWriter b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial void M(PipeWriter a, PipeWriter b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial string M(CancellationToken a, CancellationToken b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial string M(ILogger a, ILogger b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial string M(ILogger a, ILogger<object> b);""", "WS0004"),
            // WS0004: a string? competing with a string input (in
            // either order) or with another string?, like the Piet
            // generator's duplicate diagnostic for the same shapes.
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string a, string? b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, string b);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, string? b);""", "WS0004"),
            // WS0005: different types competing for one role,
            // including a string? against a reader input.
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string a, TextReader b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(TextReader a, string? b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, PipeReader b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, TextReader b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(PipeReader a, string? b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(TextReader? a, string? b);""", "WS0005"),
            // A duplicate input wins over an unsupported parameter
            // elsewhere, as the binder's duplicate error does.
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, string? b, TextReader c);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string a, string? b, int c);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(int c, string? a, string b);""", "WS0004"),
            // Same-named parameters (CS0100 in the consumer code)
            // still blame the second input parameter.
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, TextReader a);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, string a);""", "WS0004"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(TextReader a, PipeReader b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(PipeReader a, string b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial void M(TextWriter a, PipeWriter b);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial void M(PipeWriter a, TextWriter b);""", "WS0005"),
            // WS0005: ref/out/in parameter modifiers; a params array
            // is simply an unsupported parameter type (WS0003).
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(ref string input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(out string input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(in string input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(ref readonly string input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(ref string? input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(out string? input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(in string? input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(ref readonly string? input);""", "WS0005"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(params string[] input);""", "WS0003"),
            // WS0006: output parameter combined with a returning type.
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial string M(TextWriter output);""", "WS0006"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial string? M(PipeWriter output);""", "WS0006"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial IEnumerable<byte> M(TextWriter output);""", "WS0006"),
            ($$"""[GenerateWhitespaceMethod("{{printA}}")] public static partial Task<string> M(TextWriter output);""", "WS0006"),
        };
        foreach (var (body, id) in cases)
            await AssertDiagnostic(Wrap(body), id);
    }

    // With a string? in the signature, the diagnostic still lands
    // on the parameter the binder would have blamed had it bound
    // the string? in declaration order: the second input parameter
    // for a duplicate, and the unsupported parameter (not the
    // supported string?) for WS0003.
    [Test]
    public async Task NullableStringDiagnostics_PointAtTheOffendingParameter()
    {
        var echo = GeneratorHarness.EchoChar;
        var cases = new (string Body, string Id, string SpanText, string MessagePart)[]
        {
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, string b);""",
                "WS0004", "string b", "'string'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string a, string? b);""",
                "WS0004", "string? b", "'string?'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, string? b, TextReader c);""",
                "WS0004", "string? b", "'string?'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? a, TextReader b);""",
                "WS0005", "TextReader b", "'M'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(TextReader a, string? b);""",
                "WS0005", "string? b", "'M'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(string? input, int value);""",
                "WS0003", "int value", "'value'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(int value, string? input);""",
                "WS0003", "int value", "'value'"),
            ($$"""[GenerateWhitespaceMethod("{{echo}}")] public static partial string M(ref readonly string? input);""",
                "WS0005", "ref readonly string? input", "'M'"),
        };
        foreach (var (body, id, spanText, messagePart) in cases)
        {
            var source = Wrap(body);
            var (output, diagnostics, _) = GeneratorHarness.Run(source);
            var diagnostic = diagnostics.Single(
                d => d.Id.StartsWith("WS", StringComparison.Ordinal));
            await Assert.That(diagnostic.Id).IsEqualTo(id);
            // The span lies within that parameter's declaration
            // text (the binder reports the parameter location,
            // whose exact span is the identifier).
            var span = diagnostic.Location.SourceSpan;
            var declarationStart = source.IndexOf(spanText, StringComparison.Ordinal);
            await Assert.That(declarationStart >= 0
                && span.Start >= declarationStart
                && span.End <= declarationStart + spanText.Length).IsTrue()
                .Because($"span '{source.Substring(span.Start, span.Length)}' "
                    + $"should lie within '{spanText}'");
            await Assert.That(diagnostic.GetMessage()).Contains(messagePart);
            // The error stub still compiles against the defining
            // declaration (including the ref readonly modifier).
            var errors = output.GetDiagnostics()
                .Where(static d => d.Severity == DiagnosticSeverity.Error)
                .Select(static d => d.ToString())
                .ToArray();
            await Assert.That(errors).IsEmpty();
        }
    }

    [Test]
    public async Task InputOutputRequirementDiagnostics()
    {
        var printA = GeneratorHarness.PrintA;
        var echo = GeneratorHarness.EchoChar;
        var noOutput = GeneratorHarness.NoOutput;
        // Read a character and discard it: input without output.
        const string readOnly = "SSSLTLTSSLLLLL";

        // WS0007: output required but not provided.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}")]
            public static partial void M();
            """), "WS0007");
        // WS0008: input required but not provided.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{readOnly}}")]
            public static partial void M();
            """), "WS0008");
        // Both missing: both diagnostics are reported.
        var (_, bothDiagnostics, _) = GeneratorHarness.Run(Wrap($$"""
            [GenerateWhitespaceMethod("{{echo}}")]
            public static partial void M();
            """));
        await Assert.That(GeneratorHarness.Ids(bothDiagnostics)).Contains("WS0007");
        await Assert.That(GeneratorHarness.Ids(bothDiagnostics)).Contains("WS0008");

        // WS0009: input provided but not required.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}")]
            public static partial string M(string input);
            """), "WS0009");
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}")]
            public static partial string M(TextReader input);
            """), "WS0009");
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}")]
            public static partial string M(string? input);
            """), "WS0009");
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}")]
            public static partial string M(string? @event);
            """), "WS0009");

        // WS0012: output writer provided but not required.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{noOutput}}")]
            public static partial void M(TextWriter output);
            """), "WS0012");
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{noOutput}}")]
            public static partial void M(PipeWriter output);
            """), "WS0012");

        // WS0020/WS0021: empty program with logger and token.
        var (_, emptyDiagnostics, _) = GeneratorHarness.Run(Wrap("""
            [GenerateWhitespaceMethod("")]
            public static partial void M(ILogger logger, CancellationToken cancellationToken);
            """));
        await Assert.That(GeneratorHarness.Ids(emptyDiagnostics)).Contains("WS0020");
        await Assert.That(GeneratorHarness.Ids(emptyDiagnostics)).Contains("WS0021");
    }

    [Test]
    public async Task ErrorStub_ThrowsWithDiagnosticId()
    {
        var (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial void MissingOutput();

                [System.CodeDom.Compiler.GeneratedCode("Other", "1.0")]
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial void MarkedMissingOutput();
            }
            """);
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains("WS0007");
        var assembly = GeneratorHarness.Emit(output);
        var ex = Assert.Throws<System.Reflection.TargetInvocationException>(
            () => GeneratorHarness.InvokeStatic(assembly, "Demo.Sample", "MissingOutput"));
        await Assert.That(ex.InnerException).IsTypeOf<NotImplementedException>();
        await Assert.That(ex.InnerException!.Message.Contains("WS0007")).IsTrue();
        Assert.Throws<System.Reflection.TargetInvocationException>(
            () => GeneratorHarness.InvokeStatic(
                assembly, "Demo.Sample", "MarkedMissingOutput"));
    }

    [Test]
    public async Task AlphabetResolution()
    {
        var rawPrintA = GeneratorHarness.PrintA
            .Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');
        var symbolsPrintA = "␣␣␣⇥␣␣␣␣␣⇥⏎⇥⏎␣␣⏎⏎⏎";

        // Explicit Syntax values: Raw, Stl, Symbols.
        var (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod({{SymbolDisplay.FormatLiteral(rawPrintA, quote: true)}}, Syntax = WhitespaceSyntax.Raw)]
                public static partial string Raw();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}", Syntax = WhitespaceSyntax.Stl)]
                public static partial string Stl();

                [GenerateWhitespaceMethod("{{symbolsPrintA}}", Syntax = WhitespaceSyntax.Symbols)]
                public static partial string Symbols();
            }
            """);
        await Assert.That(diagnostics.Where(
            static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)).IsEmpty();
        var assembly = GeneratorHarness.Emit(output);
        foreach (var method in new[] { "Raw", "Stl", "Symbols" })
            await Assert.That(GeneratorHarness.InvokeStatic(assembly, "Demo.Sample", method))
                .IsEqualTo("A");

        // Type defaults, nested type inheriting the outer defaults,
        // inner defaults winning over outer, and a method specification
        // winning over both.
        (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            [WhitespaceDefaults(Syntax = WhitespaceSyntax.Symbols)]
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{symbolsPrintA}}")]
                public static partial string FromTypeDefaults();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}", Syntax = WhitespaceSyntax.Stl)]
                public static partial string MethodWins();

                public static partial class Nested
                {
                    [GenerateWhitespaceMethod("{{symbolsPrintA}}")]
                    public static partial string FromOuterDefaults();
                }

                [WhitespaceDefaults(Space = "0", Tab = "1", Linefeed = "/")]
                public static partial class Inner
                {
                    [GenerateWhitespaceMethod("0001000001/1/00///")]
                    public static partial string FromInnerDefaults();
                }
            }

            [WhitespaceDefaults(Space = "0", Tab = "1", Linefeed = "/")]
            public partial struct StructSample
            {
                [GenerateWhitespaceMethod("0001000001/1/00///")]
                public partial string Run();
            }
            """);
        await Assert.That(diagnostics.Where(
            static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)).IsEmpty();
        assembly = GeneratorHarness.Emit(output);
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "FromTypeDefaults")).IsEqualTo("A");
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample+Nested", "FromOuterDefaults")).IsEqualTo("A");
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample+Inner", "FromInnerDefaults")).IsEqualTo("A");

        // Assembly defaults apply when no nearer scope specifies an
        // alphabet, and unrelated attributes are skipped while looking.
        (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            [assembly: WhitespaceDefaults(Syntax = WhitespaceSyntax.Symbols)]
            namespace Demo;
            [Obsolete]
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{symbolsPrintA}}")]
                public static partial string Run();
            }
            """);
        await Assert.That(diagnostics.Where(
            static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)).IsEmpty();
        assembly = GeneratorHarness.Emit(output);
        await Assert.That(GeneratorHarness.InvokeStatic(assembly, "Demo.Sample", "Run"))
            .IsEqualTo("A");
    }

    [Test]
    public async Task AlphabetDiagnostics()
    {
        var printA = GeneratorHarness.PrintA;
        // WS0016: undefined Syntax value.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}", Syntax = (WhitespaceSyntax)99)]
            public static partial string M();
            """), "WS0016");
        // WS0016: Syntax given a non-enum value.
        await AssertDiagnostic(Wrap($$"""
            [GenerateWhitespaceMethod("{{printA}}", Syntax = "Stl")]
            public static partial string M();
            """), "WS0016");
        // WS0017: Syntax and custom tokens in the same scope (also in
        // a defaults scope).
        await AssertDiagnostic($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            [WhitespaceDefaults(Syntax = WhitespaceSyntax.Stl, Space = "S", Tab = "T", Linefeed = "L")]
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{printA}}")]
                public static partial string M();
            }
            """, "WS0017");
        // WS0016: defaults specifying nothing shadow outer scopes
        // instead of falling through.
        await AssertDiagnostic($$"""
            {{GeneratorHarness.Header}}
            [assembly: WhitespaceDefaults(Syntax = WhitespaceSyntax.Stl)]
            namespace Demo;
            [WhitespaceDefaults]
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{printA}}")]
                public static partial string M();
            }
            """, "WS0016");
        // WS0016: partial custom alphabets are not composed across
        // scopes; each missing-token combination is reported.
        foreach (var specification in new[]
                 {
                     "Space = \"S\"", "Tab = \"T\"", "Linefeed = \"L\"",
                     "Space = \"S\", Tab = \"T\"", "Space = \"S\", Linefeed = \"L\"",
                     "Tab = \"T\", Linefeed = \"L\"",
                 })
        {
            await AssertDiagnostic(Wrap($$"""
                [GenerateWhitespaceMethod("{{printA}}", {{specification}})]
                public static partial string M();
                """), "WS0016");
        }
        // WS0016: empty, duplicate, and null custom tokens.
        foreach (var specification in new[]
                 {
                     "Space = \"\", Tab = \"T\", Linefeed = \"L\"",
                     "Space = \"S\", Tab = \"S\", Linefeed = \"L\"",
                     "Space = null, Tab = \"T\", Linefeed = \"L\"",
                 })
        {
            await AssertDiagnostic(Wrap($$"""
                [GenerateWhitespaceMethod("{{printA}}", {{specification}})]
                public static partial string M();
                """), "WS0016");
        }
    }

    [Test]
    public async Task SourcePathResolution()
    {
        var rawPrintA = GeneratorHarness.PrintA
            .Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');
        var rawPrintB = "SSSTSSSSSTSLTLSSLLL"
            .Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');
        string Source(string sourcePath) => Wrap($$"""
            [GenerateWhitespaceMethod(SourcePath = "{{sourcePath}}")]
            public static partial string M();
            """);
        GeneratorHarness.TestAdditionalText File(string path, string? text)
            => new(path, text);

        async Task<string?> RunAndInvoke(
            string source,
            GeneratorHarness.TestAdditionalText[] files,
            Microsoft.CodeAnalysis.Diagnostics.AnalyzerConfigOptionsProvider? options = null)
        {
            var (output, diagnostics, _) = GeneratorHarness.Run(
                source, files, optionsProvider: options);
            if (diagnostics.Any(
                    static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
                throw new InvalidOperationException(
                    $"Errors [{string.Join(", ", GeneratorHarness.Ids(diagnostics))}] "
                    + $"for files [{string.Join(", ", files.Select(static file => file.Path))}] in: {source}");
            var assembly = GeneratorHarness.Emit(output);
            return (string?)GeneratorHarness.InvokeStatic(assembly, "Demo.Sample", "M");
        }

        // Exact match, path-suffix match, and the ".ws.txt"
        // intermediate suffix (program.ws -> program.ws.ws.txt) are
        // unambiguous.
        await Assert.That(await RunAndInvoke(
            Source("dir/program.ws"), [File("dir/program.ws", rawPrintA)])).IsEqualTo("A");
        await Assert.That(await RunAndInvoke(
            Source("program.ws"), [File("/home/user/program.ws", rawPrintA)])).IsEqualTo("A");
        await Assert.That(await RunAndInvoke(
            Source("program.ws"), [File("program.ws.ws.txt", rawPrintA)])).IsEqualTo("A");
        // Case and directory separators are normalized.
        await Assert.That(await RunAndInvoke(
            Source(@"DIR\\Program.WS"), [File("dir/program.ws", rawPrintA)])).IsEqualTo("A");
        // A null-text file and a non-matching file are skipped, and a
        // worse-ranked candidate after an exact match is ignored.
        await Assert.That(await RunAndInvoke(
            Source("program.ws"),
            [
                File("program.ws", null),
                File("other.ws", rawPrintB),
                File("program.ws", rawPrintA),
                File("/elsewhere/program.ws", rawPrintB),
            ])).IsEqualTo("A");
        // The same file listed twice is one candidate, not ambiguous.
        var (_, duplicateDiagnostics, _) = GeneratorHarness.Run(
            Source("program.ws"),
            [File("/a/program.ws", rawPrintA), File("/a/program.ws", rawPrintA)]);
        await Assert.That(GeneratorHarness.Ids(duplicateDiagnostics))
            .DoesNotContain("WS0019");

        // File-name-only match: WS0019 even for a single candidate.
        var (output, diagnostics, _) = GeneratorHarness.Run(
            Source("dir/program.ws"), [File("/elsewhere/program.ws", rawPrintA)]);
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains("WS0019");
        await Assert.That(GeneratorHarness.InvokeStatic(
            GeneratorHarness.Emit(output), "Demo.Sample", "M")).IsEqualTo("A");

        // Two suffix candidates tie: WS0019, first candidate wins.
        (output, diagnostics, _) = GeneratorHarness.Run(
            Source("program.ws"),
            [File("/a/program.ws", rawPrintA), File("/b/program.ws", rawPrintB)]);
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains("WS0019");
        await Assert.That(GeneratorHarness.InvokeStatic(
            GeneratorHarness.Emit(output), "Demo.Sample", "M")).IsEqualTo("A");

        // Logical path metadata wins over the physical path.
        await Assert.That(await RunAndInvoke(
            Source("program.ws"),
            [File("/tmp/intermediate.ws.txt", rawPrintA)],
            GeneratorHarness.LogicalPaths(("/tmp/intermediate.ws.txt", "program.ws"))))
            .IsEqualTo("A");
        // A blank logical path falls back to the physical path.
        await Assert.That(await RunAndInvoke(
            Source("program.ws"),
            [File("program.ws", rawPrintA)],
            GeneratorHarness.LogicalPaths(("program.ws", "  "))))
            .IsEqualTo("A");
        // Distinct physical files sharing one logical path stay
        // distinct candidates and are named in the warning.
        (output, diagnostics, _) = GeneratorHarness.Run(
            Source("program.ws"),
            [File("/a/copy.ws.txt", rawPrintA), File("/b/copy.ws.txt", rawPrintB)],
            optionsProvider: GeneratorHarness.LogicalPaths(
                ("/a/copy.ws.txt", "program.ws"), ("/b/copy.ws.txt", "program.ws")));
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains("WS0019");
        var warning = diagnostics.First(
            static diagnostic => diagnostic.Id == "WS0019");
        await Assert.That(warning.GetMessage().Contains("/a/copy.ws.txt")).IsTrue();
        await Assert.That(GeneratorHarness.InvokeStatic(
            GeneratorHarness.Emit(output), "Demo.Sample", "M")).IsEqualTo("A");

        // File source with an explicit Syntax, and with defaults
        // overriding the Raw file default.
        await Assert.That(await RunAndInvoke(
            Wrap("""
                [GenerateWhitespaceMethod(SourcePath = "program.ws", Syntax = WhitespaceSyntax.Stl)]
                public static partial string M();
                """),
            [File("program.ws", GeneratorHarness.PrintA)])).IsEqualTo("A");
        await Assert.That(await RunAndInvoke(
            $$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            [WhitespaceDefaults(Syntax = WhitespaceSyntax.Stl)]
            public static partial class Sample
            {
                [GenerateWhitespaceMethod(SourcePath = "program.ws")]
                public static partial string M();
            }
            """,
            [File("program.ws", GeneratorHarness.PrintA)])).IsEqualTo("A");
    }

    [Test]
    public async Task UnresolvedAttributes_DoNotBreakGeneration()
    {
        // Attributes whose type cannot be resolved have a null
        // AttributeClass; the generator's attribute scans must skip
        // them instead of throwing. The consumer compilation itself
        // reports the unknown names, so only generation is asserted.
        var (_, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            [DoesNotExist]
            public static partial class Sample
            {
                [AlsoDoesNotExist]
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Run();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial IAsyncEnumerable<byte> Stream(
                    [DoesNotExist] CancellationToken cancellationToken = default);
            }
            """);
        await Assert.That(diagnostics.Where(
            static diagnostic => diagnostic.Id.StartsWith("WS"))).IsEmpty();
        await Assert.That(generated!.Contains("Run")).IsTrue();
        await Assert.That(generated.Contains("EnumeratorCancellation")).IsTrue();
    }
}
