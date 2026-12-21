using System.IO.Pipelines;
using Microsoft.Extensions.Logging;

namespace Esolang.Whitespace.Generator.CoverageProbe;

// Generated-method declarations exercised by Generator.Tests so the
// emitted goto-flat bodies run under the coverage collector. The CI
// coverage gate measures the generated files of this assembly
// separately from product code; these declarations are what drives
// it.
//
// Whitespace emission varies per program and signature, so the probe
// covers the supported return/input/output/logger shapes against a
// small set of programs (all in visible S/T/L notation unless noted):
// output, no output, empty, input echo, arithmetic with floor
// division/modulo, stack/heap/flow operations, and input-dependent
// error programs. Error programs are shaped so the same method also
// succeeds for another input, covering the lines after the throwing
// instruction; the expected inputs are noted per program below.
public static partial class WhitespaceProbe
{

    const string Hello = "SSSTSSTSSSLTLSSSSSTTSSTSTLTLSSSSSTTSTTSSLTLSSSSSTTSTTSSLTLSSSSSTTSTTTTLTLSSSSSTSTTSSLTLSSSSSTSSSSSLTLSSSSSTTTSTTTLTLSSSSSTTSTTTTLTLSSSSSTTTSSTSLTLSSSSSTTSTTSSLTLSSSSSTTSSTSSLTLSSSSSTSSSSTLTLSSSSSTSTSLTLSSLLL";
    const string Hi = "SSSTSSTSSSLTLSSSSSTTSTSSTLTLSSSSSTSTSLTLSSLLL";
    const string Number = "SSSTSTSTSLTLSTSSTTTTLTLSTLLL";
    const string Arithmetic = "SSSTSTSLSSSTTLTSSSSSSTSTLTSSTSSSTSSLTSSLSSSTSTLTSTSTLSTSSTTTTLSSSTSLTSTSTLSTSSTTTTLSSSTSLTSTTTLSTSSSTTTLSSTTSLTSTSTLSTSSSTTTLSSTTSLTSTTTLSTSSSTTSLSSSTTLTSTSTLSTSSSTTSLSSSTTLTSTTTLSTLLL";
    const string StackOps = "SSSTLSSSTSLSSSTTLSTSSTSLTLSTSLTTLSTSLSTLSTSTLSTLTLSTSSSTSSTLSSSTSSSLSTLSLTLSTTLSTSSSTTTLSLLLLL";
    const string HeapOps = "SSSLSSSTSSSSSTLTTSSSSTLSSSTSSSSTSLTTSSSSLTTTTLSSSSSTLTTTTLSSSSSTSLTTTTLSTSSSLSSSTSSSSTTLTTSSSSLTTTTLSSLLL";
    const string Flow = "LSTSLLSTSLLSLTLLSSTLSSSTLLTSSSLSSSTSSSSTSLTLSSLSSSSLSSSTLLTTSTLSSSTSSSSTTLTLSSLSSSTLLLLLSSSLSSSTSSSSSTLTLSSLTL";
    const string FlowInput = "SSSLTLTTSSSLTTTLTSSLSSSTSSTTTSLTLSSLSLTLLSSSLSSSTSTTSTSLTLSSLSSTLSSSLTTTLTTSSLSSSTSTSSSSLTLSSLSLSTLLSSSSLSSSTSSTTSTLTLSSLSSSTLLLL";
    const string FallOffEnd = "SSSTSSSSSTLTLSS";
    const string NoOutput = "SSSTLSSSTSLTSSSSLLLLL";
    const string EchoChar = "SSSLTLTSSSSLTTTTLSSLLL";
    const string EchoNumber = "SSSLTLTTSSSLTTTTLSTLLL";
    const string ReadBoth = "SSSLTLTSSSSTLTLTTSSSLTTTTLSSSSSTLTTTTLSTLLL";
    const string BigNumbers = "SSSTSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSLTLSTSSSTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTTLTLSTSSTTSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSLTLSTSSTTSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSSLTLSTLLL";
    const string DivideByInput = "SSSLTLTTSSSTSTSLSSSLTTTTSTSTLSTLLL";
    const string ModuloByInput = "SSSLTLTTSSSTSTSLSSSLTTTTSTTTLSTLLL";
    const string OutputCharFromInput = "SSSLTLTTSSSLTTTTLSSLLL";
    const string ReturnWhenZero = "SSSLTLTTSSSLTTTLTSSLLSTTLLSLSSLLSSSLLTLLSSTLSSSTSTSSTTLTLSSLTLLSSSSLLLL";
    const string DiscardWhenZero = "SSSLTLTTSSSLTTTLTSSLSSSTSSSSSTLTLSSSSSTLSLLLLLLSSSLSLLLLL";
    const string CopyWhenZero = "SSSTSTLSSSLTLTTSSSLTTTLTSSLTLSTLLLLSSSLSTSSTTLTLSTLLL";
    const string SlideWhenZero = "SSSTSTLSSSTTSLSSSLTLTTSSSLTTTLTSSLTLSTTLSTLLLLSSSLSTLSTSTLTLSTLLL";
    const string AddWhenZero = "SSSTSTLSSSLTLTTSSSLTTTLTSSLSSSTLTSSSTLSTLLLLSSSLTSSSTLSTLLL";
    const string PrintA = "SSSTSSSSSTLTLSSLLL";
    const string Empty = "";

    [GenerateWhitespaceMethod(Hello)]
    public static partial string RunHello();

    [GenerateWhitespaceMethod(Hi)]
    public static partial string RunHi();

    [GenerateWhitespaceMethod(Number)]
    public static partial string RunNumber();

    [GenerateWhitespaceMethod(Arithmetic)]
    public static partial string RunArithmetic();

    [GenerateWhitespaceMethod(StackOps)]
    public static partial string RunStackOps();

    [GenerateWhitespaceMethod(HeapOps)]
    public static partial string RunHeapOps();

    [GenerateWhitespaceMethod(Flow)]
    public static partial string RunFlow();

    [GenerateWhitespaceMethod(FallOffEnd)]
    public static partial string RunFallOffEnd();

    [GenerateWhitespaceMethod(BigNumbers)]
    public static partial string RunBigNumbers();

    [GenerateWhitespaceMethod(Empty)]
    public static partial string RunEmpty();

    [GenerateWhitespaceMethod(Empty)]
    public static partial string? RunEmptyNullable();

    [GenerateWhitespaceMethod(Empty)]
    public static partial void RunEmptyVoid(ILogger logger, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(Hi)]
    public static partial string? RunHiNullable();

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task<string> RunHiTask();

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task<string?> RunHiTaskNullable();

    [GenerateWhitespaceMethod(Hi)]
    public static partial ValueTask<string> RunHiValueTask();

    [GenerateWhitespaceMethod(Hi)]
    public static partial ValueTask<string?> RunHiValueTaskNullable();

    [GenerateWhitespaceMethod(Hi)]
    public static partial IEnumerable<byte> RunHiEnumerable();

    [GenerateWhitespaceMethod(Hi)]
    public static partial IAsyncEnumerable<byte> RunHiAsyncEnumerable(CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(Hi)]
    public static partial IAsyncEnumerable<byte> RunHiAsyncEnumerableNoToken();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial void RunNoOutputVoid();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial int RunNoOutputInt();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial Task RunNoOutputTask();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial Task<int> RunNoOutputTaskInt();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial ValueTask RunNoOutputValueTask();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial ValueTask<int> RunNoOutputValueTaskInt();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial string RunNoOutputString();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial string? RunNoOutputNullableString();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial Task<string> RunNoOutputTaskString();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial Task<string?> RunNoOutputTaskNullableString();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial ValueTask<string> RunNoOutputValueTaskString();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial ValueTask<string?> RunNoOutputValueTaskNullableString();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial IEnumerable<byte> RunNoOutputEnumerable();

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial IAsyncEnumerable<byte> RunNoOutputAsyncEnumerable(CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial string RunEchoCharString(string input);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial Task<string> RunEchoCharStringTask(string input, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial string RunEchoCharTextReader(TextReader input);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial Task<string> RunEchoCharTextReaderTask(TextReader input, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial string RunEchoCharNullableTextReader(TextReader? input);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial string RunEchoCharPipeReader(PipeReader input);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial Task<string> RunEchoCharPipeReaderTask(PipeReader input, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial string RunEchoCharNullablePipeReader(PipeReader? input);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial IEnumerable<byte> RunEchoCharEnumerable(string input);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial IAsyncEnumerable<byte> RunEchoCharAsyncEnumerable(TextReader input, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(EchoNumber)]
    public static partial string RunEchoNumberString(string input);

    [GenerateWhitespaceMethod(EchoNumber)]
    public static partial ValueTask<string?> RunEchoNumberValueTask(string input);

    [GenerateWhitespaceMethod(ReadBoth)]
    public static partial string RunReadBothString(string input);

    [GenerateWhitespaceMethod(ReadBoth)]
    public static partial Task<string> RunReadBothTextReaderTask(TextReader input, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(FlowInput)]
    public static partial string RunFlowInput(string input);

    [GenerateWhitespaceMethod(Hi)]
    public static partial void RunHiTextWriterVoid(TextWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial void RunHiPipeWriterVoid(PipeWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task RunHiTextWriterTask(TextWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task RunHiPipeWriterTask(PipeWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial ValueTask RunHiTextWriterValueTask(TextWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial ValueTask RunHiPipeWriterValueTask(PipeWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial int RunHiTextWriterInt(TextWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial int RunHiPipeWriterInt(PipeWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task<int> RunHiTextWriterTaskInt(TextWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task<int> RunHiPipeWriterTaskInt(PipeWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial ValueTask<int> RunHiTextWriterValueTaskInt(TextWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial ValueTask<int> RunHiPipeWriterValueTaskInt(PipeWriter output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task RunHiTextWriterTaskWithToken(TextWriter output, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(Hi)]
    public static partial Task RunHiPipeWriterTaskWithToken(PipeWriter output, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(Hi)]
    public static partial void RunHiNullableTextWriter(TextWriter? output);

    [GenerateWhitespaceMethod(Hi)]
    public static partial void RunHiNullablePipeWriter(PipeWriter? output);

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial void RunNoOutputTextWriter(TextWriter output);

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial int RunNoOutputPipeWriterInt(PipeWriter output);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial void RunEchoTextReaderTextWriter(TextReader input, TextWriter output);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial Task RunEchoTextReaderTextWriterTask(TextReader input, TextWriter output, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial ValueTask<int> RunEchoStringTextWriterValueTaskInt(string input, TextWriter output);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial void RunEchoPipeReaderPipeWriter(PipeReader input, PipeWriter output);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial Task RunEchoPipeReaderPipeWriterTask(PipeReader input, PipeWriter output, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(Arithmetic)]
    public static partial string RunArithmeticWithLogger(ILogger logger);

    [GenerateWhitespaceMethod(Hi)]
    public static partial string RunHiWithGenericLogger(ILogger<object> logger);

    [GenerateWhitespaceMethod(NoOutput)]
    public static partial void RunNoOutputWithLogger(ILogger logger);

    [GenerateWhitespaceMethod(EchoChar)]
    public static partial Task<string> RunEchoWithLogger(string input, ILogger logger, CancellationToken cancellationToken = default);

    [GenerateWhitespaceMethod(Hi)]
    public static partial string RunHiWithToken(CancellationToken cancellationToken = default);

    // DivideByInput: "2" -> 5, "-3" -> -4 (floor), "0" -> InvalidOperationException.
    [GenerateWhitespaceMethod(DivideByInput)]
    public static partial string RunDivideByInput(string input);

    // ModuloByInput: "3" -> 1, "-3" -> -2 (floor), "0" -> InvalidOperationException.
    [GenerateWhitespaceMethod(ModuloByInput)]
    public static partial string RunModuloByInput(string input);

    // OutputCharFromInput: "65" -> A, "128512" -> surrogate pair, "-1"/"1114112" -> InvalidOperationException.
    [GenerateWhitespaceMethod(OutputCharFromInput)]
    public static partial string RunOutputCharFromInput(string input);

    // EchoNumber invalid input: "abc" -> InvalidOperationException; "" -> 0.
    // ReturnWhenZero: "1" -> S, "0" -> InvalidOperationException (empty call stack).
    [GenerateWhitespaceMethod(ReturnWhenZero)]
    public static partial string RunReturnWhenZero(string input);

    // DiscardWhenZero: "1" -> A, "0" -> InvalidOperationException (stack underflow).
    [GenerateWhitespaceMethod(DiscardWhenZero)]
    public static partial string RunDiscardWhenZero(string input);

    // CopyWhenZero: "1" -> 5, "0" -> InvalidOperationException (copy index).
    [GenerateWhitespaceMethod(CopyWhenZero)]
    public static partial string RunCopyWhenZero(string input);

    // SlideWhenZero: "1" -> 6,5, "0" -> InvalidOperationException (slide count).
    [GenerateWhitespaceMethod(SlideWhenZero)]
    public static partial string RunSlideWhenZero(string input);

    // AddWhenZero: "1" -> 6, "0" -> InvalidOperationException (stack underflow).
    [GenerateWhitespaceMethod(AddWhenZero)]
    public static partial string RunAddWhenZero(string input);

    [GenerateWhitespaceMethod("   \t  \t   \n\t\n     \t\t \t  \t\n\t\n     \t \t \n\t\n  \n\n\n", Syntax = WhitespaceSyntax.Raw)]
    public static partial string RunHiRaw();

    [GenerateWhitespaceMethod("␣␣␣⇥␣␣⇥␣␣␣⏎⇥⏎␣␣␣␣␣⇥⇥␣⇥␣␣⇥⏎⇥⏎␣␣␣␣␣⇥␣⇥␣⏎⇥⏎␣␣⏎⏎⏎", Syntax = WhitespaceSyntax.Symbols)]
    public static partial string RunHiSymbols();

    [GenerateWhitespaceMethod("[S][S][S][T][S][S][T][S][S][S][L][T][L][S][S][S][S][S][T][T][S][T][S][S][T][L][T][L][S][S][S][S][S][T][S][T][S][L][T][L][S][S][L][L][L]", Space = "[S]", Tab = "[T]", Linefeed = "[L]")]
    public static partial string RunHiCustomAlphabet();

    // Prefix alphabet (Space="x", Tab="xy"): longest match decodes push 65, output-char, end.
    [GenerateWhitespaceMethod("xxxxyxxxxxxyzxyzxxzzz", Space = "x", Tab = "xy", Linefeed = "z")]
    public static partial string RunCustomPrefixAlphabet();

    [GenerateWhitespaceMethod(SourcePath = "hello.ws")]
    public static partial string RunHelloFromFile();

    [GenerateWhitespaceMethod(SourcePath = "hello-stl.ws", Syntax = WhitespaceSyntax.Stl)]
    public static partial string RunHelloFromStlFile();

    [GenerateWhitespaceMethod(PrintA)]
    public static partial string RunGenericMethod<T>();

}

[WhitespaceDefaults(Syntax = WhitespaceSyntax.Symbols)]
public static partial class WhitespaceSymbolsDefaultsProbe
{
    [GenerateWhitespaceMethod("␣␣␣⇥␣␣␣␣␣⇥⏎⇥⏎␣␣⏎⏎⏎")]
    public static partial string RunPrintA();

    [GenerateWhitespaceMethod(WhitespaceProbePrintA, Syntax = WhitespaceSyntax.Stl)]
    public static partial string RunPrintAStlOverride();

    const string WhitespaceProbePrintA = "SSSTSSSSSTLTLSSLLL";

    public static partial class Nested
    {
        [GenerateWhitespaceMethod("␣␣␣⇥␣␣␣␣␣⇥⏎⇥⏎␣␣⏎⏎⏎")]
        public static partial string RunPrintA();
    }
}

[WhitespaceDefaults(Space = "0", Tab = "1", Linefeed = "/")]
public static partial class WhitespaceCustomDefaultsProbe
{
    [GenerateWhitespaceMethod("0001000001/1/00///")]
    public static partial string RunPrintA();
}

public partial class WhitespaceFieldLoggerProbe(ILogger? logger)
{
    readonly ILogger? logger = logger;

    [GenerateWhitespaceMethod("SSSTSSTSSSLTLSSSSSTTSTSSTLTLSSSSSTSTSLTLSSLLL")]
    public partial string Run();
}

public partial class WhitespacePrimaryConstructorLoggerProbe(ILogger<WhitespacePrimaryConstructorLoggerProbe> logger)
{
    [GenerateWhitespaceMethod("SSSTSSTSSSLTLSSSSSTTSTSSTLTLSSSSSTSTSLTLSSLLL")]
    public partial string Run();
}

public partial class WhitespaceInstanceProbe
{
    [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
    public partial string Run();

    [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
    private partial string RunPrivate();

    [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
    protected partial string RunProtected();

    public string RunAll() => Run() + RunPrivate() + RunProtected();
}

public static partial class WhitespaceGenericProbe<T>
{
    [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
    public static partial string Run();
}

public static partial class WhitespaceOuterProbe
{
    public static partial class Inner
    {
        [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
        public static partial string Run();
    }
}

public static partial class WhitespaceClassicPartialProbe
{
    // Classic partial method: no accessibility on the defining
    // declaration, void, no parameters.
    [GenerateWhitespaceMethod("SSSTLSSSTSLTSSSSLLLLL")]
    static partial void RunClassic();

    public static void Run() => RunClassic();
}
