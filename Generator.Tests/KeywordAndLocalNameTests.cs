using Microsoft.CodeAnalysis;

namespace Esolang.Whitespace.Generator.Tests;

// Keyword-named user identifiers and collisions between generated
// local names and user names must not produce broken generated code:
// every shape here is compiled (generator output included) and must
// have no error diagnostics.
public sealed class KeywordAndLocalNameTests
{
    static async Task AssertCompiles(string source, bool expectGeneratorError = false)
    {
        var (output, diagnostics, _) = GeneratorHarness.Run(source);
        var generatorErrors = diagnostics
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .Select(static d => d.ToString())
            .ToArray();
        await Assert.That(generatorErrors.Length > 0).IsEqualTo(expectGeneratorError);
        var errors = output.GetDiagnostics()
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .Select(static d => d.ToString())
            .ToArray();
        await Assert.That(errors).IsEmpty()
            .Because("generated code must compile for keyword names and local-name collisions");
        GeneratorHarness.Emit(output);
    }

    [Test]
    public Task KeywordNames_SuccessPathCompiles()
        => AssertCompiles($$"""
            {{GeneratorHarness.Header}}
            namespace @event.@namespace
            {
                public partial class @class
                {
                    // Empty program: the parameter names appear only in
                    // the generated signature, which this generator
                    // emits. References to input/logger parameters in
                    // the body come from the shared binder's
                    // expressions and are covered there.
                    [GenerateWhitespaceMethod("")]
                    public static partial string @event(string @class, ILogger @object);

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial string @string<@event>() where @event : class;

                    // Contextual keywords are escaped too, so the
                    // generated declaration cannot be misparsed.
                    [GenerateWhitespaceMethod("")]
                    public static partial string record(string value);

                    // Contextual-keyword type parameter names are
                    // not escaped by EscapeKeywordIdentifiers and
                    // would be misparsed as modifiers.
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial string Contextual<@partial, @async>()
                        where @partial : class where @async : @partial;
                }

                public partial class LoggerParameter
                {
                    [GenerateWhitespaceMethod("")]
                    public partial string RunWithLoggerParameter(ILogger @class);
                }

                public partial class Outer
                {
                    public partial struct @struct
                    {
                        [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                        public partial string Run();
                    }
                }

                public partial class @file
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public partial string Run();
                }

                public partial record @record
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public partial string Run();
                }

                public partial class Constrained<@event> where @event : @class
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public partial string Run();
                }

                public partial class Contextual<@scoped>
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public partial string Run();
                }
            }

            namespace @global
            {
                public partial class Sample
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial string Run();

                }
            }
            """);

    [Test]
    public Task KeywordNames_ErrorStubCompiles()
        => AssertCompiles($$"""
            {{GeneratorHarness.Header}}
            namespace @event.@namespace
            {
                public partial class @class
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial double @event(string @class, ILogger @object);

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial double @string<@event>() where @event : class;

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial double Params(params string[] @class);

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial double RefKinds(in int @event, ref int @object, out int @string);

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial double Scoped<@scoped>(@scoped value);

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial @async Async<@async>();

                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial @partial Partial<@partial>();
                }
            }
            """, expectGeneratorError: true);

    [Test]
    public Task GeneratedLocals_DoNotCollideWithParameterNames()
        => AssertCompiles($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string Stack(string __wsStack);

                [GenerateWhitespaceMethod("{{GeneratorHarness.HeapOps}}")]
                public static partial string Heap(CancellationToken __wsHeap);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Flow}}")]
                public static partial string CallStack(CancellationToken __wsCallStack);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Arithmetic}}")]
                public static partial string A(CancellationToken __wsA);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Arithmetic}}")]
                public static partial string B(CancellationToken __wsB);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Text(CancellationToken __wsText);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoNumber}}")]
                public static partial string Line(string input, CancellationToken __wsLine);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string Read(string input, CancellationToken __wsRead);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task<string> Buffer(TextReader input, CancellationToken __wsBuffer);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoNumber}}")]
                public static partial Task<string> AsyncLine(TextReader input, CancellationToken __wsLine);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial Task AsyncOutput(TextWriter __wsOutput);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial ValueTask<string> AsyncReturn(CancellationToken __wsOutput);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Flow}}")]
                public static partial string ReturnAddress(CancellationToken __wsReturnAddress);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string Input(string __wsInput);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial void Output(TextWriter __wsOutput);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string PipeReaderCapture(PipeReader __wsPipeReader);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial void PipeWriterCapture(PipeWriter __wsPipeWriter);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial IAsyncEnumerable<byte> Byte(CancellationToken __wsByte);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Label(CancellationToken __ws_0);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string EndLabel(CancellationToken __ws_End);

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string LaterLabel(CancellationToken __ws_1);

                // Both the base name and the first prefixed form are
                // taken, so the prefix must grow again.
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string DoubleCollision(string __wsStack, CancellationToken __ws___wsStack);
            }
            """);

    [Test]
    public Task GeneratedLocals_DoNotCollideWithTypeParameterOrMemberNames()
        => AssertCompiles($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public partial class Generic<__wsStack>
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run<__wsHeap>();
            }

            public partial class LoggerShadow
            {
                private readonly ILogger __wsStack = null!;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public partial class PrimaryConstructorLogger(ILogger __wsStack)
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public partial class LoggerBase
            {
                protected readonly ILogger __wsStack = null!;
            }

            public partial class LoggerDerived : LoggerBase
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public partial class MemberShadow
            {
                private int __wsOutput;
                private int System;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public partial class OuterGeneric<__wsStack>
            {
                public partial class Inner
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public partial string Run();
                }
            }

            public partial class __wsStack
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public static partial class SystemTypeParameter
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial Task<string> Generated<System>();
            }
            """);

    [Test]
    public async Task GeneratedLocals_KeepUsualNamesWhenNothingCollides()
    {
        var (_, _, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Run();
            }
            """);
        await Assert.That(generated).Contains("var __wsStack =");
        await Assert.That(generated).DoesNotContain("__ws___wsStack");
    }

    // The shared binder returns the raw token name in Abstractions
    // 4.1.1 and the escaped form (@event) for keyword names from
    // the next release; the [EnumeratorCancellation] placement must
    // match either form or the token from GetAsyncEnumerator is
    // silently unconsumed (CS8425).
    [Test]
    public async Task KeywordCancellationToken_AsyncEnumerable_GetsEnumeratorCancellation()
    {
        var (output, _, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial IAsyncEnumerable<byte> Stream(CancellationToken @event);
            }
            """);
        await Assert.That(generated)
            .Contains("[global::System.Runtime.CompilerServices.EnumeratorCancellation]");
        await Assert.That(output.GetDiagnostics()
            .Where(static d => d.Id == "CS8425")).IsEmpty();
        await Assert.That(output.GetDiagnostics()
            .Where(static d => d.Severity == DiagnosticSeverity.Error)).IsEmpty();
    }

    [Test]
    public async Task MatchesBinderName_AcceptsRawAndEscapedForms()
    {
        await Assert.That(Utils.MatchesBinderName("event", "event")).IsTrue();
        await Assert.That(Utils.MatchesBinderName("event", "@event")).IsTrue();
        await Assert.That(Utils.MatchesBinderName("record", "@record")).IsTrue();
        await Assert.That(Utils.MatchesBinderName("token", "token")).IsTrue();
        await Assert.That(Utils.MatchesBinderName("token", "@token")).IsTrue();
        await Assert.That(Utils.MatchesBinderName("token", "@@token")).IsFalse();
        await Assert.That(Utils.MatchesBinderName("event", "object")).IsFalse();
        await Assert.That(Utils.MatchesBinderName("event", null)).IsFalse();
    }
}
