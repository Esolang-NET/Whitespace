using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Esolang.Whitespace.Generator.Tests;

// Drives the generator in-process over the supported signature shapes
// and instruction kinds, so the emission paths (not just the emitted
// code, which the coverage probe measures) are covered. Each
// compilation is also emitted to prove the generated code compiles.
public sealed class GeneratorShapeTests
{
    static async Task AssertNoGeneratorErrors(
        System.Collections.Immutable.ImmutableArray<Diagnostic> diagnostics)
        => await Assert.That(diagnostics.Where(
            static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)).IsEmpty();

    [Test]
    public async Task ReturnShapes_GenerateCompilableCode()
    {
        var (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial string HiString();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial string? HiNullable();

                [GenerateWhitespaceMethod("")]
                public static partial string EmptyString();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                public static partial void NoOutputVoid();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                public static partial int NoOutputInt();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial Task<string> HiTask();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial Task<string?> HiTaskNullable();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                public static partial Task NoOutputTask();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                public static partial Task<int> NoOutputTaskInt();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial ValueTask<string> HiValueTask();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial ValueTask<string?> HiValueTaskNullable();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                public static partial ValueTask NoOutputValueTask();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                public static partial ValueTask<int> NoOutputValueTaskInt();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial IEnumerable<byte> HiEnumerable();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial IAsyncEnumerable<byte> HiAsyncEnumerable(
                    CancellationToken cancellationToken = default);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial IAsyncEnumerable<byte> HiAsyncEnumerableExplicit(
                    [EnumeratorCancellation] CancellationToken cancellationToken = default);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial IAsyncEnumerable<byte> HiAsyncEnumerableNoToken();

                // Awaited variants: asynchronous I/O through a reader or
                // a writer parameter.
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task<string> EchoTask(TextReader input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task<string?> EchoTaskNullable(TextReader input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial ValueTask<string> EchoValueTask(TextReader input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial ValueTask<string?> EchoValueTaskNullable(TextReader input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial Task HiWriterTask(TextWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial Task<int> HiWriterTaskInt(TextWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial ValueTask HiWriterValueTask(TextWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial ValueTask<int> HiWriterValueTaskInt(TextWriter output);
            }
            """);
        await AssertNoGeneratorErrors(diagnostics);
        var assembly = GeneratorHarness.Emit(output);
        await Assert.That(GeneratorHarness.InvokeStatic(assembly, "Demo.Sample", "HiString"))
            .IsEqualTo("Hi\n");
        var task = (Task<string>)GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoTask", new StringReader("A"))!;
        await Assert.That(await task).IsEqualTo("A");
    }

    [Test]
    public async Task InputOutputShapes_GenerateCompilableCode()
    {
        var (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoString(string input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoTextReader(TextReader input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoNullableTextReader(TextReader? input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoPipeReader(PipeReader input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoNullablePipeReader(PipeReader? input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoNumber}}")]
                public static partial string EchoNumberString(string input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.ReadBoth}}")]
                public static partial Task<string> ReadBothTask(
                    TextReader input, CancellationToken cancellationToken = default);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial void HiTextWriter(TextWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial void HiNullableTextWriter(TextWriter? output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial void HiPipeWriter(PipeWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial int HiPipeWriterInt(PipeWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial Task HiPipeWriterTask(PipeWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial void EchoReaderWriter(TextReader input, TextWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task EchoPipeReaderWriterTask(
                    PipeReader input, PipeWriter output,
                    CancellationToken cancellationToken = default);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial IEnumerable<byte> EchoEnumerable(string input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial IAsyncEnumerable<byte> EchoAsyncEnumerable(
                    TextReader input, CancellationToken cancellationToken = default);
            }
            """);
        await AssertNoGeneratorErrors(diagnostics);
        var assembly = GeneratorHarness.Emit(output);
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoString", "Z")).IsEqualTo("Z");
    }

    // A string? input is accepted like the Piet generator's: the
    // shared binder leaves it unhandled and this generator
    // normalizes it to the string input, with a null argument
    // reading as empty input. Keyword-named and generic-method
    // combinations compile and run the same way.
    [Test]
    public async Task NullableStringInput_GeneratesExecutableCode()
    {
        var (output, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoNullableString(string? input = null);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoNumber}}")]
                public static partial string EchoNumberNullableString(string? input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoKeyword(string? @event);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoGeneric<T>(string? input)
                    where T : class;

                // The normalization preserves the rest of the
                // binding: output writer, logger, and cancellation
                // token alongside the string? input, in any order.
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial void EchoWriterNullable(
                    CancellationToken cancellationToken,
                    ILogger logger,
                    TextWriter output,
                    string? input);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task<string> EchoTaskNullable(string? input);

                // Awaited I/O through the writer, with the string?
                // input read asynchronously.
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task EchoTaskWriterNullable(
                    string? input, TextWriter output);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial IAsyncEnumerable<byte> EchoAsyncEnumerableNullable(
                    string? input, CancellationToken cancellationToken = default);

                // A string? named like a generated local, and an
                // await-named string? (valid unescaped in the
                // non-async defining declaration, a keyword in the
                // async generated body, so it must stay escaped).
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoCollision(string? __wsInput);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task EchoAwaitKeyword(
                    string? await, TextWriter output);
            }

            public partial class InstanceSample
            {
                readonly ILogger logger = null!;

                // Instance method with a member logger: the
                // normalization preserves the logger binding.
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public partial string EchoInstance(string? input);
            }

            #nullable disable
            public static partial class ObliviousSample
            {
                // Oblivious string input (nullable annotations
                // disabled): bound by the shared binder as the
                // string input, and a null argument likewise reads
                // as empty input.
                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial string EchoOblivious(string input);
            }
            #nullable enable
            """);
        await AssertNoGeneratorErrors(diagnostics);
        await Assert.That(generated).IsNotNull();
        await Assert.That(generated!.Contains("string? input")).IsTrue();
        await Assert.That(generated.Contains(
            "new global::System.IO.StringReader(input ?? string.Empty)")).IsTrue();
        await Assert.That(generated.Contains(
            "new global::System.IO.StringReader(@event ?? string.Empty)")).IsTrue();
        await Assert.That(generated.Contains(
            "new global::System.IO.StringReader(@await ?? string.Empty)")).IsTrue();
        // The member logger binding survives the normalization.
        await Assert.That(generated.Contains("LogInstruction(this.logger,")).IsTrue();
        var errors = output.GetDiagnostics()
            .Where(static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(static diagnostic => diagnostic.ToString())
            .ToArray();
        await Assert.That(errors).IsEmpty()
            .Because("generated code must compile for a string? input");
        var assembly = GeneratorHarness.Emit(output);
        // Null reads as empty input: read-char at end of input
        // stores NUL, read-number stores 0, exactly like "".
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoNullableString", [null]))
            .IsEqualTo(GeneratorHarness.InvokeStatic(
                assembly, "Demo.Sample", "EchoNullableString", ""));
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoNullableString", "Z")).IsEqualTo("Z");
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoNumberNullableString", [null]))
            .IsEqualTo(GeneratorHarness.InvokeStatic(
                assembly, "Demo.Sample", "EchoNumberNullableString", ""));
#pragma warning disable RS1035 // The expected newline is the platform one the generated code uses.
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoNumberNullableString", "42\n"))
            .IsEqualTo("42" + Environment.NewLine);
#pragma warning restore RS1035
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoKeyword", [null]))
            .IsEqualTo(GeneratorHarness.InvokeStatic(
                assembly, "Demo.Sample", "EchoKeyword", ""));
        var generic = assembly.GetType("Demo.Sample")!
            .GetMethod("EchoGeneric")!.MakeGenericMethod(typeof(string));
        await Assert.That(generic.Invoke(null, [null]))
            .IsEqualTo(generic.Invoke(null, [""]));
        await Assert.That(generic.Invoke(null, ["Z"])).IsEqualTo("Z");
        var writer = new StringWriter();
        GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoWriterNullable",
            CancellationToken.None, null, writer, null);
        await Assert.That(writer.ToString()).IsEqualTo("\0");
        var task = (Task<string>)GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoTaskNullable", [null])!;
        await Assert.That(await task).IsEqualTo("\0");
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.ObliviousSample", "EchoOblivious", [null]))
            .IsEqualTo(GeneratorHarness.InvokeStatic(
                assembly, "Demo.ObliviousSample", "EchoOblivious", ""));
        var asyncWriter = new StringWriter();
        await (Task)GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoTaskWriterNullable", null, asyncWriter)!;
        await Assert.That(asyncWriter.ToString()).IsEqualTo("\0");
        var asyncEnumerable = (IAsyncEnumerable<byte>)GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoAsyncEnumerableNullable",
            null, CancellationToken.None)!;
        var bytes = new List<byte>();
        await foreach (var b in asyncEnumerable)
            bytes.Add(b);
        await Assert.That(bytes).IsEquivalentTo(new byte[] { 0 });
        await Assert.That(GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoCollision", [null])).IsEqualTo("\0");
        var awaitWriter = new StringWriter();
        await (Task)GeneratorHarness.InvokeStatic(
            assembly, "Demo.Sample", "EchoAwaitKeyword", null, awaitWriter)!;
        await Assert.That(awaitWriter.ToString()).IsEqualTo("\0");
        var instance = Activator.CreateInstance(
            assembly.GetType("Demo.InstanceSample")!)!;
        await Assert.That(instance.GetType().GetMethod("EchoInstance")!
            .Invoke(instance, [null])).IsEqualTo("\0");
    }

    [Test]
    public async Task InstructionKindsAndRuntimeFeatures_GenerateCompilableCode()
    {
        // Arithmetic (add/subtract/multiply/divide/modulo), stack
        // operations (duplicate/copy/swap/discard/slide), heap
        // store/retrieve, and flow (mark/call/jump/jump-if-zero/
        // jump-if-negative/return/end with two call targets) between
        // them use every instruction kind and runtime helper.
        var (output, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.Arithmetic}}")]
                public static partial string Arithmetic(ILogger logger);

                [GenerateWhitespaceMethod("{{GeneratorHarness.StackOps}}")]
                public static partial string StackOps();

                [GenerateWhitespaceMethod("{{GeneratorHarness.HeapOps}}")]
                public static partial string HeapOps();

                [GenerateWhitespaceMethod("{{GeneratorHarness.Flow}}")]
                public static partial string Flow(CancellationToken cancellationToken = default);

                // Return with no call instruction anywhere: statically
                // empty call stack.
                [GenerateWhitespaceMethod("LTL")]
                public static partial string ReturnWithoutCall();

                // Push literals beyond int and beyond long range.
                [GenerateWhitespaceMethod("{{GeneratorHarness.BigNumbers}}")]
                public static partial string BigNumbers();
            }
            """);
        await AssertNoGeneratorErrors(diagnostics);
        await Assert.That(generated).IsNotNull();
        foreach (var helper in new[]
                 {
                     "Require", "Pop", "CopyValue", "Slide", "Divide", "Modulo",
                     "PopReturnAddress", "OutputCharText", "LogInstruction",
                 })
            await Assert.That(generated!.Contains($" {helper}(")).IsTrue();
        var assembly = GeneratorHarness.Emit(output);
        await Assert.That(GeneratorHarness.InvokeStatic(assembly, "Demo.Sample", "Flow", CancellationToken.None))
            .IsEqualTo("AABC");
    }

    [Test]
    public async Task LoggerShapes_GenerateCompilableCode()
    {
        var (output, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial string WithLogger(ILogger logger);

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial string WithGenericLogger(ILogger<object> logger);

                [GenerateWhitespaceMethod("{{GeneratorHarness.EchoChar}}")]
                public static partial Task<string> EchoWithLogger(
                    string input, ILogger logger,
                    CancellationToken cancellationToken = default);

                // Empty program: the logger is never used (WS0020).
                [GenerateWhitespaceMethod("")]
                public static partial void EmptyWithLogger(ILogger logger);
            }

            public partial class FieldLogger(ILogger? logger)
            {
                readonly ILogger? logger = logger;

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public partial string Run();
            }

            public partial class PrimaryConstructorLogger(ILogger<PrimaryConstructorLogger> logger)
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public partial string Run();
            }

            public static partial class StaticFieldLogger
            {
                static readonly ILogger? logger = null;

                [GenerateWhitespaceMethod("{{GeneratorHarness.Hi}}")]
                public static partial string Run();
            }
            """);
        await Assert.That(GeneratorHarness.Ids(diagnostics)).Contains("WS0020");
        await Assert.That(diagnostics.Where(
            static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)).IsEmpty();
        // Instance field loggers are reached through this.; a static
        // field logger is not.
        await Assert.That(generated!.Contains("LogInstruction(this.logger")).IsTrue();
        await Assert.That(generated.Contains("LogInstruction(logger")).IsTrue();
        GeneratorHarness.Emit(output);
    }

    [Test]
    public async Task AccessibilityAndContainingTypes_GenerateCompilableCode()
    {
        var (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public partial class Instance
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Public();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                private partial string Private();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                protected partial string Protected();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                internal partial string Internal();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                protected internal partial string ProtectedInternal();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                private protected partial string PrivateProtected();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                partial void Classic();

                public string RunAll() => Public() + Private() + Protected()
                    + Internal() + ProtectedInternal() + PrivateProtected();
            }

            public static partial class Generic
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Method<T, U>();

                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                static partial void Classic();

                public static void Run() => Classic();
            }

            public static partial class Outer<T>
            {
                public static partial class Inner
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial string Run();
                }

                public static partial class InnerGeneric<U>
                {
                    [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                    public static partial string Run();
                }
            }

            public partial struct StructSample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public partial record RecordSample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }

            public partial record struct RecordStructSample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }
            """);
        await AssertNoGeneratorErrors(diagnostics);
        var assembly = GeneratorHarness.Emit(output);
        var instance = Activator.CreateInstance(assembly.GetType("Demo.Instance")!)!;
        await Assert.That(assembly.GetType("Demo.Instance")!
            .GetMethod("RunAll")!.Invoke(instance, null)).IsEqualTo("AAAAAA");
    }

    [Test]
    public async Task GenericMethodConstraints_GenerateCompilableCode()
    {
        // The generated implementation must repeat every constraint
        // of the defining declaration: omitting one is CS0761, and a
        // nullability-only difference (class? versus class, notnull
        // omitted) is CS8667, so warnings fail this test too.
        var (output, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Unconstrained<T>();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Reference<T>() where T : class;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string NullableReference<T>() where T : class?;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Value<T>() where T : struct;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string NotNull<T>() where T : notnull;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string NotNullDisposable<T>()
                    where T : notnull, IDisposable;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Unmanaged<T>() where T : unmanaged;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Constructible<T>() where T : new();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Base<T>() where T : Exception;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Disposable<T>() where T : IDisposable;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string NullableDisposable<T>()
                    where T : IDisposable?;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string ReferenceDisposableConstructible<T>()
                    where T : class, IDisposable, new();

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string ValueComparable<T>()
                    where T : struct, IComparable<T>;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string NullableSequence<T>()
                    where T : IEnumerable<string?>;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Multiple<T, U>()
                    where T : class where U : struct;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string TypeParameter<T, U>()
                    where T : U where U : class;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Keyword<@event>() where @event : class;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string EnumConstraint<T>() where T : Enum;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string DelegateConstraint<T>() where T : Delegate;

                // Classic partial method (no accessibility) with a
                // constraint: the implementation repeats the constraint
                // and still omits accessibility.
                [GenerateWhitespaceMethod("{{GeneratorHarness.NoOutput}}")]
                static partial void Classic<T>() where T : class;

                public static void RunClassic() => Classic<string>();
            }

            // Containing-type constraints stay on the user's partial
            // part only; the generated part repeats just the type
            // parameter list.
            public partial class Constrained<T> where T : class, IDisposable, new()
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();

                // A method constraint may name the containing type's
                // type parameter.
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string RunGeneric<U>() where U : T;
            }
            """);
        await AssertNoGeneratorErrors(diagnostics);
        await Assert.That(output.GetDiagnostics().Where(
            static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning))
            .IsEmpty();
        await Assert.That(generated!.Contains(
            "where T : class, global::System.IDisposable, new()")).IsTrue();
        await Assert.That(generated.Contains("where @event : class")).IsTrue();
        var assembly = GeneratorHarness.Emit(output);
        var sample = assembly.GetType("Demo.Sample")!;
        await Assert.That(sample.GetMethod("Reference")!
            .MakeGenericMethod(typeof(string)).Invoke(null, null)).IsEqualTo("A");
        await Assert.That(sample.GetMethod("Multiple")!
            .MakeGenericMethod(typeof(string), typeof(int)).Invoke(null, null))
            .IsEqualTo("A");
        await Assert.That(sample.GetMethod("Keyword")!
            .MakeGenericMethod(typeof(string)).Invoke(null, null)).IsEqualTo("A");
    }

#if NET
    [Test]
    public async Task GenericMethodRuntimeGatedConstraints_GenerateCompilableCode()
    {
        // allows ref struct needs C# 13 and a runtime with by-ref-like
        // generics, and a partial method implementation inside an
        // interface is a default interface implementation; both are
        // CS9240/CS8701 on net48, so this runs on the .NET hosts only.
        // The interface case also pins variance copying (out T) with
        // the containing-type constraint staying on the user's part.
        var (output, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Allows<T>() where T : allows ref struct;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string DisposableAllows<T>()
                    where T : IDisposable, allows ref struct;

                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string ConstructibleAllows<T>()
                    where T : new(), allows ref struct;
            }

            public partial interface ISample<out T> where T : class
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public partial string Run();
            }
            """, languageVersion: LanguageVersion.CSharp13);
        await AssertNoGeneratorErrors(diagnostics);
        await Assert.That(output.GetDiagnostics().Where(
            static diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning))
            .IsEmpty();
        await Assert.That(generated!.Contains(
            "where T : global::System.IDisposable, allows ref struct")).IsTrue();
        var assembly = GeneratorHarness.Emit(output);
        await Assert.That(assembly.GetType("Demo.Sample")!.GetMethod("Allows")!
            .MakeGenericMethod(typeof(int)).Invoke(null, null)).IsEqualTo("A");
    }
#endif

    [Test]
    public async Task GenericMethodConstraints_ErrorStubStillCompiles()
    {
        // The throwing stub for a rejected program goes through the
        // same signature emission, constraints included.
        var (output, diagnostics, _) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            namespace Demo;
            public static partial class Sample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial double Broken<T>() where T : class, IDisposable;
            }
            """);
        await Assert.That(diagnostics.Any(
            static diagnostic => diagnostic.Severity == DiagnosticSeverity.Error))
            .IsTrue();
        await Assert.That(output.GetDiagnostics().Where(
            static diagnostic => diagnostic.Id is "CS0761" or "CS8667")).IsEmpty();
        GeneratorHarness.Emit(output);
    }

    [Test]
    public async Task GlobalNamespaceAndGeneratedCodeAttribute()
    {
        var (output, diagnostics, generated) = GeneratorHarness.Run($$"""
            {{GeneratorHarness.Header}}
            public static partial class GlobalSample
            {
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Run();

                // Already marked as generated: the implementation must
                // not add a second GeneratedCodeAttribute (CS0579).
                [System.CodeDom.Compiler.GeneratedCode("Other", "1.0")]
                [GenerateWhitespaceMethod("{{GeneratorHarness.PrintA}}")]
                public static partial string Marked();
            }
            """);
        await AssertNoGeneratorErrors(diagnostics);
        await Assert.That(generated!.Contains("namespace Demo")).IsFalse();
        var assembly = GeneratorHarness.Emit(output);
        await Assert.That(GeneratorHarness.InvokeStatic(assembly, "GlobalSample", "Marked"))
            .IsEqualTo("A");
    }

    [Test]
    public async Task Utils_TypeDeclarations()
    {
        var compilation = Microsoft.CodeAnalysis.CSharp.CSharpCompilation.Create(
            "UtilsTests",
            [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText("""
                namespace Demo;
                public partial interface ISample<out T, in U> { }
                public partial struct StructSample { }
                public partial record struct RecordStructSample { }
                public readonly partial struct ReadonlyStructSample { }
                public ref partial struct RefStructSample { }
                public partial record RecordSample { }
                public partial class ClassSample<T> { }
                public enum EnumSample { A }
                """)],
            GeneratorHarness.References);
        INamedTypeSymbol Type(string name)
            => compilation.GetTypeByMetadataName("Demo." + name)!;

        await Assert.That(Utils.ToTypeDeclarationBeforeOpeningBrace(Type("ISample`2"), true))
            .IsEqualTo("partial interface ISample<out T,in U>");
        await Assert.That(Utils.ToTypeDeclarationBeforeOpeningBrace(Type("StructSample"), true))
            .IsEqualTo("partial struct StructSample");
        await Assert.That(
            Utils.ToTypeDeclarationBeforeOpeningBrace(Type("RecordStructSample"), true))
            .IsEqualTo("partial record struct RecordStructSample");
        await Assert.That(
            Utils.ToTypeDeclarationBeforeOpeningBrace(Type("ReadonlyStructSample"), true))
            .IsEqualTo("readonly partial struct ReadonlyStructSample");
        await Assert.That(Utils.ToTypeDeclarationBeforeOpeningBrace(Type("RefStructSample"), true))
            .IsEqualTo("ref partial struct RefStructSample");
        await Assert.That(Utils.ToTypeDeclarationBeforeOpeningBrace(Type("RecordSample"), true))
            .IsEqualTo("partial record RecordSample");
        await Assert.That(Utils.ToTypeDeclarationBeforeOpeningBrace(Type("ClassSample`1"), false))
            .IsEqualTo("class ClassSample<T>");
        Assert.Throws<ArgumentException>(
            () => Utils.ToTypeDeclarationBeforeOpeningBrace(Type("EnumSample"), true));
    }
}
