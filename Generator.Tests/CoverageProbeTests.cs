#if NET11_0_OR_GREATER
using System.IO.Pipelines;
using System.Text;
using Esolang.Whitespace.Generator.CoverageProbe;
using Microsoft.Extensions.Logging;

namespace Esolang.Whitespace.Generator.Tests;

// Exercises every generated method declared in Generator.CoverageProbe
// so the emitted goto-flat bodies and the shared runtime run under the
// coverage collector. The probe project is referenced on net11.0 only
// (matching the CI coverage job), hence the conditional compilation.
public sealed class CoverageProbeTests
{
    const string Hello = "Hello, world!\n";
    const string Hi = "Hi\n";

    // Output-number appends Environment.NewLine, unlike output-char.
#pragma warning disable RS1035 // The expected newline is the platform one the generated code uses.
    static string Numbers(params string[] values)
        => string.Concat(values.Select(static value => value + Environment.NewLine));
#pragma warning restore RS1035

    sealed class TestLogger(bool enabled = true)
        : ILogger<object>, ILogger<WhitespacePrimaryConstructorLoggerProbe>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => enabled;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }

    static async Task<string> CollectAsync(IAsyncEnumerable<byte> bytes)
    {
        var list = new List<byte>();
        await foreach (var value in bytes)
            list.Add(value);
        return Encoding.UTF8.GetString([.. list]);
    }

    static string Collect(IEnumerable<byte> bytes)
        => Encoding.UTF8.GetString([.. bytes]);

    static async Task<PipeReader> ReaderForAsync(string text)
    {
        var pipe = new Pipe();
        await pipe.Writer.WriteAsync(Encoding.UTF8.GetBytes(text));
        await pipe.Writer.CompleteAsync();
        return pipe.Reader;
    }

    static async Task<string> ReadPipeAsync(Pipe pipe)
    {
        await pipe.Writer.CompleteAsync();
        using var reader = new StreamReader(pipe.Reader.AsStream(), Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    static async Task<Exception?> CaptureAsync(Func<Task> action)
    {
        try
        {
            await action();
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    [Test]
    public async Task Probe_Programs_ProduceExpectedOutput()
    {
        await Assert.That(WhitespaceProbe.RunHello()).IsEqualTo(Hello);
        await Assert.That(WhitespaceProbe.RunHi()).IsEqualTo(Hi);
        await Assert.That(WhitespaceProbe.RunNumber()).IsEqualTo(Numbers("42", "-7"));
        await Assert.That(WhitespaceProbe.RunArithmetic())
            .IsEqualTo(Numbers("6", "-4", "1", "-4", "-1", "2", "0"));
        await Assert.That(WhitespaceProbe.RunStackOps())
            .IsEqualTo(Numbers("1", "2", "3", "3", "8", "9"));
        await Assert.That(WhitespaceProbe.RunHeapOps())
            .IsEqualTo("AB" + Numbers("0") + "C");
        await Assert.That(WhitespaceProbe.RunFlow()).IsEqualTo("AABC");
        await Assert.That(WhitespaceProbe.RunFallOffEnd()).IsEqualTo("A");
        await Assert.That(WhitespaceProbe.RunBigNumbers()).IsEqualTo(Numbers(
            "1267650600228229401496703205376",
            "9223372036854775807",
            "-2147483648",
            "-1180591620717411303424"));
        await Assert.That(WhitespaceProbe.RunEmpty()).IsEqualTo("");
        await Assert.That(WhitespaceProbe.RunEmptyNullable()).IsEqualTo("");
        await Assert.That(WhitespaceProbe.RunHiNullable()).IsEqualTo(Hi);
        await Assert.That(WhitespaceProbe.RunHelloFromFile()).IsEqualTo(Hello);
        await Assert.That(WhitespaceProbe.RunHelloFromStlFile()).IsEqualTo(Hello);
        await Assert.That(WhitespaceProbe.RunHiRaw()).IsEqualTo(Hi);
        await Assert.That(WhitespaceProbe.RunHiSymbols()).IsEqualTo(Hi);
        await Assert.That(WhitespaceProbe.RunHiCustomAlphabet()).IsEqualTo(Hi);
        await Assert.That(WhitespaceProbe.RunCustomPrefixAlphabet()).IsEqualTo("A");
        await Assert.That(WhitespaceProbe.RunGenericMethod<int>()).IsEqualTo("A");
    }

    [Test]
    public async Task Probe_ReturnShapes()
    {
        await Assert.That(await WhitespaceProbe.RunHiTask()).IsEqualTo(Hi);
        await Assert.That(await WhitespaceProbe.RunHiTaskNullable()).IsEqualTo(Hi);
        await Assert.That(await WhitespaceProbe.RunHiValueTask()).IsEqualTo(Hi);
        await Assert.That(await WhitespaceProbe.RunHiValueTaskNullable()).IsEqualTo(Hi);
        await Assert.That(Collect(WhitespaceProbe.RunHiEnumerable())).IsEqualTo(Hi);
        await Assert.That(await CollectAsync(WhitespaceProbe.RunHiAsyncEnumerable()))
            .IsEqualTo(Hi);
        await Assert.That(await CollectAsync(WhitespaceProbe.RunHiAsyncEnumerableNoToken()))
            .IsEqualTo(Hi);

        WhitespaceProbe.RunNoOutputVoid();
        await Assert.That(WhitespaceProbe.RunNoOutputInt()).IsEqualTo(0);
        await WhitespaceProbe.RunNoOutputTask();
        await Assert.That(await WhitespaceProbe.RunNoOutputTaskInt()).IsEqualTo(0);
        await WhitespaceProbe.RunNoOutputValueTask();
        await Assert.That(await WhitespaceProbe.RunNoOutputValueTaskInt()).IsEqualTo(0);
        await Assert.That(WhitespaceProbe.RunNoOutputString()).IsEqualTo("");
        await Assert.That(WhitespaceProbe.RunNoOutputNullableString()).IsEqualTo("");
        await Assert.That(await WhitespaceProbe.RunNoOutputTaskString()).IsEqualTo("");
        await Assert.That(await WhitespaceProbe.RunNoOutputTaskNullableString()).IsEqualTo("");
        await Assert.That(await WhitespaceProbe.RunNoOutputValueTaskString()).IsEqualTo("");
        await Assert.That(await WhitespaceProbe.RunNoOutputValueTaskNullableString())
            .IsEqualTo("");
        await Assert.That(Collect(WhitespaceProbe.RunNoOutputEnumerable())).IsEqualTo("");
        await Assert.That(await CollectAsync(WhitespaceProbe.RunNoOutputAsyncEnumerable()))
            .IsEqualTo("");
    }

    [Test]
    public async Task Probe_InputShapes()
    {
        await Assert.That(WhitespaceProbe.RunEchoCharString("A")).IsEqualTo("A");
        await Assert.That(WhitespaceProbe.RunEchoCharString("")).IsEqualTo("\0");
        await Assert.That(WhitespaceProbe.RunEchoCharString(null!)).IsEqualTo("\0");
        await Assert.That(await WhitespaceProbe.RunEchoCharStringTask("B")).IsEqualTo("B");
        await Assert.That(WhitespaceProbe.RunEchoCharTextReader(new StringReader("C")))
            .IsEqualTo("C");
        await Assert.That(
            await WhitespaceProbe.RunEchoCharTextReaderTask(new StringReader("D")))
            .IsEqualTo("D");
        await Assert.That(
            await WhitespaceProbe.RunEchoCharTextReaderTask(new StringReader("")))
            .IsEqualTo("\0");
        await Assert.That(WhitespaceProbe.RunEchoCharNullableTextReader(null))
            .IsEqualTo("\0");
        await Assert.That(
            WhitespaceProbe.RunEchoCharPipeReader(await ReaderForAsync("E")))
            .IsEqualTo("E");
        await Assert.That(
            await WhitespaceProbe.RunEchoCharPipeReaderTask(await ReaderForAsync("F")))
            .IsEqualTo("F");
        await Assert.That(WhitespaceProbe.RunEchoCharNullablePipeReader(null))
            .IsEqualTo("\0");
        await Assert.That(Collect(WhitespaceProbe.RunEchoCharEnumerable("G")))
            .IsEqualTo("G");
        await Assert.That(await CollectAsync(
            WhitespaceProbe.RunEchoCharAsyncEnumerable(new StringReader("H"))))
            .IsEqualTo("H");

        await Assert.That(WhitespaceProbe.RunEchoNumberString("42\n"))
            .IsEqualTo(Numbers("42"));
        await Assert.That(WhitespaceProbe.RunEchoNumberString("")).IsEqualTo(Numbers("0"));
        await Assert.That(WhitespaceProbe.RunEchoNumberString("  -7 \n"))
            .IsEqualTo(Numbers("-7"));
        await Assert.That(await WhitespaceProbe.RunEchoNumberValueTask("3\n"))
            .IsEqualTo(Numbers("3"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunEchoNumberString("abc\n"));

        await Assert.That(WhitespaceProbe.RunReadBothString("A42\n"))
            .IsEqualTo("A" + Numbers("42"));
        await Assert.That(await WhitespaceProbe.RunReadBothTextReaderTask(
            new StringReader("B7\n"))).IsEqualTo("B" + Numbers("7"));

        await Assert.That(WhitespaceProbe.RunFlowInput("1\n")).IsEqualTo("NP");
        await Assert.That(WhitespaceProbe.RunFlowInput("0\n")).IsEqualTo("ZP");
        await Assert.That(WhitespaceProbe.RunFlowInput("-1\n")).IsEqualTo("NM");
    }

    [Test]
    public async Task Probe_OutputShapes()
    {
        var textWriter = new StringWriter();
        WhitespaceProbe.RunHiTextWriterVoid(textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        var pipe = new Pipe();
        WhitespaceProbe.RunHiPipeWriterVoid(pipe.Writer);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        textWriter = new StringWriter();
        await WhitespaceProbe.RunHiTextWriterTask(textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        pipe = new Pipe();
        await WhitespaceProbe.RunHiPipeWriterTask(pipe.Writer);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        textWriter = new StringWriter();
        await WhitespaceProbe.RunHiTextWriterValueTask(textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        pipe = new Pipe();
        await WhitespaceProbe.RunHiPipeWriterValueTask(pipe.Writer);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        textWriter = new StringWriter();
        await Assert.That(WhitespaceProbe.RunHiTextWriterInt(textWriter)).IsEqualTo(0);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        pipe = new Pipe();
        await Assert.That(WhitespaceProbe.RunHiPipeWriterInt(pipe.Writer)).IsEqualTo(0);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        textWriter = new StringWriter();
        await Assert.That(await WhitespaceProbe.RunHiTextWriterTaskInt(textWriter))
            .IsEqualTo(0);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        pipe = new Pipe();
        await Assert.That(await WhitespaceProbe.RunHiPipeWriterTaskInt(pipe.Writer))
            .IsEqualTo(0);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        textWriter = new StringWriter();
        await Assert.That(await WhitespaceProbe.RunHiTextWriterValueTaskInt(textWriter))
            .IsEqualTo(0);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        pipe = new Pipe();
        await Assert.That(await WhitespaceProbe.RunHiPipeWriterValueTaskInt(pipe.Writer))
            .IsEqualTo(0);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        textWriter = new StringWriter();
        await WhitespaceProbe.RunHiTextWriterTaskWithToken(textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo(Hi);

        pipe = new Pipe();
        await WhitespaceProbe.RunHiPipeWriterTaskWithToken(pipe.Writer);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo(Hi);

        // Null writers discard the output instead of throwing.
        WhitespaceProbe.RunHiNullableTextWriter(null);
        WhitespaceProbe.RunHiNullablePipeWriter(null);

        textWriter = new StringWriter();
        WhitespaceProbe.RunNoOutputTextWriter(textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo("");

        pipe = new Pipe();
        await Assert.That(WhitespaceProbe.RunNoOutputPipeWriterInt(pipe.Writer))
            .IsEqualTo(0);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo("");
    }

    [Test]
    public async Task Probe_InputOutputShapes()
    {
        var textWriter = new StringWriter();
        WhitespaceProbe.RunEchoTextReaderTextWriter(new StringReader("A"), textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo("A");

        textWriter = new StringWriter();
        await WhitespaceProbe.RunEchoTextReaderTextWriterTask(
            new StringReader("B"), textWriter);
        await Assert.That(textWriter.ToString()).IsEqualTo("B");

        textWriter = new StringWriter();
        await Assert.That(await WhitespaceProbe.RunEchoStringTextWriterValueTaskInt(
            "C", textWriter)).IsEqualTo(0);
        await Assert.That(textWriter.ToString()).IsEqualTo("C");

        var pipe = new Pipe();
        WhitespaceProbe.RunEchoPipeReaderPipeWriter(
            await ReaderForAsync("D"), pipe.Writer);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo("D");

        pipe = new Pipe();
        await WhitespaceProbe.RunEchoPipeReaderPipeWriterTask(
            await ReaderForAsync("E"), pipe.Writer);
        await Assert.That(await ReadPipeAsync(pipe)).IsEqualTo("E");
    }

    [Test]
    public async Task Probe_LoggerShapes()
    {
        var logger = new TestLogger();
        await Assert.That(WhitespaceProbe.RunArithmeticWithLogger(logger))
            .IsEqualTo(Numbers("6", "-4", "1", "-4", "-1", "2", "0"));
        await Assert.That(logger.Messages.Count > 0).IsTrue();
        await Assert.That(logger.Messages[0].Contains("IP 0")).IsTrue();

        var disabled = new TestLogger(enabled: false);
        await Assert.That(WhitespaceProbe.RunHiWithGenericLogger(disabled)).IsEqualTo(Hi);
        await Assert.That(disabled.Messages).IsEmpty();

        // A null logger is tolerated by the generated runtime.
        await Assert.That(WhitespaceProbe.RunArithmeticWithLogger(null!))
            .IsEqualTo(Numbers("6", "-4", "1", "-4", "-1", "2", "0"));

        var noOutputLogger = new TestLogger();
        WhitespaceProbe.RunNoOutputWithLogger(noOutputLogger);
        await Assert.That(noOutputLogger.Messages.Count > 0).IsTrue();

        var echoLogger = new TestLogger();
        await Assert.That(await WhitespaceProbe.RunEchoWithLogger("A", echoLogger))
            .IsEqualTo("A");
        await Assert.That(echoLogger.Messages.Count > 0).IsTrue();

        // An empty program never logs, even with a logger and a token.
        var emptyLogger = new TestLogger();
        WhitespaceProbe.RunEmptyVoid(emptyLogger);
        await Assert.That(emptyLogger.Messages).IsEmpty();

        var fieldLogger = new TestLogger();
        await Assert.That(new WhitespaceFieldLoggerProbe(fieldLogger).Run()).IsEqualTo(Hi);
        await Assert.That(fieldLogger.Messages.Count > 0).IsTrue();
        await Assert.That(new WhitespaceFieldLoggerProbe(null).Run()).IsEqualTo(Hi);

        var primaryLogger = new TestLogger();
        await Assert.That(new WhitespacePrimaryConstructorLoggerProbe(primaryLogger).Run())
            .IsEqualTo(Hi);
        await Assert.That(primaryLogger.Messages.Count > 0).IsTrue();
    }

    [Test]
    public async Task Probe_Cancellation()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();
        var cancelled = source.Token;

        await Assert.That(WhitespaceProbe.RunHiWithToken()).IsEqualTo(Hi);
        Assert.Throws<OperationCanceledException>(
            () => WhitespaceProbe.RunHiWithToken(cancelled));

        // The empty program has no instruction to check the token at.
        WhitespaceProbe.RunEmptyVoid(new TestLogger(), cancelled);

        var ex = await CaptureAsync(
            async () => await WhitespaceProbe.RunEchoCharStringTask("A", cancelled));
        await Assert.That(ex).IsTypeOf<OperationCanceledException>();

        ex = await CaptureAsync(async () => await CollectAsync(
            WhitespaceProbe.RunHiAsyncEnumerable(cancelled)));
        await Assert.That(ex).IsTypeOf<OperationCanceledException>();

        // The token supplied to GetAsyncEnumerator flows through the
        // generated EnumeratorCancellation parameter.
        ex = await CaptureAsync(async () =>
        {
            await foreach (var value in WhitespaceProbe.RunHiAsyncEnumerable()
                .WithCancellation(cancelled))
                _ = value;
        });
        await Assert.That(ex).IsTypeOf<OperationCanceledException>();
    }

    [Test]
    public async Task Probe_ErrorPrograms()
    {
        await Assert.That(WhitespaceProbe.RunDivideByInput("2\n")).IsEqualTo(Numbers("5"));
        await Assert.That(WhitespaceProbe.RunDivideByInput("-3\n"))
            .IsEqualTo(Numbers("-4"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunDivideByInput("0\n"));

        await Assert.That(WhitespaceProbe.RunModuloByInput("3\n")).IsEqualTo(Numbers("1"));
        await Assert.That(WhitespaceProbe.RunModuloByInput("-3\n"))
            .IsEqualTo(Numbers("-2"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunModuloByInput("0\n"));

        await Assert.That(WhitespaceProbe.RunOutputCharFromInput("65\n")).IsEqualTo("A");
        await Assert.That(WhitespaceProbe.RunOutputCharFromInput("128512\n"))
            .IsEqualTo("\U0001F600");
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunOutputCharFromInput("-1\n"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunOutputCharFromInput("1114112\n"));

        await Assert.That(WhitespaceProbe.RunReturnWhenZero("1\n")).IsEqualTo("S");
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunReturnWhenZero("0\n"));

        await Assert.That(WhitespaceProbe.RunDiscardWhenZero("1\n")).IsEqualTo("A");
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunDiscardWhenZero("0\n"));

        await Assert.That(WhitespaceProbe.RunCopyWhenZero("1\n")).IsEqualTo(Numbers("5"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunCopyWhenZero("0\n"));

        await Assert.That(WhitespaceProbe.RunSlideWhenZero("1\n"))
            .IsEqualTo(Numbers("6", "5"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunSlideWhenZero("0\n"));

        await Assert.That(WhitespaceProbe.RunAddWhenZero("1\n")).IsEqualTo(Numbers("6"));
        Assert.Throws<InvalidOperationException>(
            () => WhitespaceProbe.RunAddWhenZero("0\n"));
    }

    [Test]
    public async Task Probe_ContainingTypesAndDefaults()
    {
        await Assert.That(WhitespaceSymbolsDefaultsProbe.RunPrintA()).IsEqualTo("A");
        await Assert.That(WhitespaceSymbolsDefaultsProbe.RunPrintAStlOverride())
            .IsEqualTo("A");
        await Assert.That(WhitespaceSymbolsDefaultsProbe.Nested.RunPrintA()).IsEqualTo("A");
        await Assert.That(WhitespaceCustomDefaultsProbe.RunPrintA()).IsEqualTo("A");
        await Assert.That(new WhitespaceInstanceProbe().RunAll()).IsEqualTo("AAA");
        await Assert.That(WhitespaceGenericProbe<int>.Run()).IsEqualTo("A");
        await Assert.That(WhitespaceOuterProbe.Inner.Run()).IsEqualTo("A");
        WhitespaceClassicPartialProbe.Run();
    }
}
#endif
