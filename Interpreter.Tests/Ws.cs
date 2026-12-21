using System.Text;
using System.Text.Json;

namespace Esolang.Whitespace.Interpreter.Tests;

/// <summary>
/// Tiny STL-notation assembler for test programs, plus a CLI runner
/// that captures stdout and stderr separately. One step is one
/// instruction, including mark and end.
/// </summary>
static class Ws
{
    public const string Duplicate = "SLS";
    public const string Swap = "SLT";
    public const string Discard = "SLL";
    public const string Add = "TSSS";
    public const string Subtract = "TSST";
    public const string Multiply = "TSSL";
    public const string Divide = "TSTS";
    public const string Modulo = "TSTT";
    public const string Store = "TTS";
    public const string Retrieve = "TTT";
    public const string Return = "LTL";
    public const string End = "LLL";
    public const string OutputChar = "TLSS";
    public const string OutputNumber = "TLST";
    public const string ReadChar = "TLTS";
    public const string ReadNumber = "TLTT";

    public static string Push(long value)
    {
        var builder = new StringBuilder("SS");
        builder.Append(value < 0 ? 'T' : 'S');
        var magnitude = Math.Abs(value);
        if (magnitude == 0)
        {
            builder.Append('L');
            return builder.ToString();
        }
        var bits = new StringBuilder();
        while (magnitude > 0)
        {
            bits.Append((magnitude & 1) == 1 ? 'T' : 'S');
            magnitude >>= 1;
        }
        for (var i = bits.Length - 1; i >= 0; i--)
            builder.Append(bits[i]);
        builder.Append('L');
        return builder.ToString();
    }

    // Label operands are S/T bit strings terminated by L.
    public static string Mark(string label) => "LSS" + label + "L";
    public static string Call(string label) => "LST" + label + "L";
    public static string Jump(string label) => "LSL" + label + "L";
    public static string JumpIfZero(string label) => "LTS" + label + "L";
    public static string JumpIfNegative(string label) => "LTT" + label + "L";

    public static readonly string PrintA = Push(65) + OutputChar + End;
    public static readonly string PrintAB =
        Push(65) + OutputChar + Push(66) + OutputChar + End;
    // U+1F600: output-char above the BMP, emitted as a string event.
    public static readonly string PrintEmoji = Push(0x1F600) + OutputChar + End;
    public static readonly string PrintNumber123 = Push(123) + OutputNumber + End;
    // push 0; read-char; push 0; retrieve; output-char; end.
    public static readonly string EchoChar =
        Push(0) + ReadChar + Push(0) + Retrieve + OutputChar + End;
    // push 0; read-number; push 0; retrieve; output-number; end.
    public static readonly string EchoNumber =
        Push(0) + ReadNumber + Push(0) + Retrieve + OutputNumber + End;
    public static readonly string Loop = Mark("S") + Jump("S");
    // Prints A, then divides by zero.
    public static readonly string DivZeroAfterA =
        Push(65) + OutputChar + Push(1) + Push(0) + Divide + End;
    // heap[10] = 42; call S; end; S: push 7; return.
    public static readonly string HeapAndCall =
        Push(10) + Push(42) + Store + Call("S") + End
        + Mark("S") + Push(7) + Return;

    public static string ToRaw(string stl) =>
        stl.Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');

    public static string ToSymbols(string stl) => stl
        .Replace("S", "\u2423").Replace("T", "\u21e5").Replace("L", "\u23ce");

    public sealed class CliResult(int exitCode, string output, string error)
    {
        public int ExitCode { get; } = exitCode;
        public string Output { get; } = output;
        public string Error { get; } = error;
    }

    public sealed class CliJsonResult(int exitCode, JsonElement root, string error)
    {
        public int ExitCode { get; } = exitCode;
        public JsonElement Root { get; } = root;
        public string Error { get; } = error;
    }

    public static async Task<CliResult> RunCliAsync(
        string[] args, string input = "", CancellationToken cancellationToken = default)
    {
        using var reader = new StringReader(input);
        using var writer = new StringWriter(new StringBuilder());
        using var errorWriter = new StringWriter(new StringBuilder());
        var originalError = Console.Error;
        // Capturing stderr is the point of this helper; every caller
        // is [NotInParallel] and the original writer is restored.
#pragma warning disable TUnit0055
        Console.SetError(errorWriter);
#pragma warning restore TUnit0055
        try
        {
            var exitCode = await Program.RunAsync(
                args, reader, writer, cancellationToken);
            return new CliResult(exitCode, writer.ToString(), errorWriter.ToString());
        }
        finally
        {
#pragma warning disable TUnit0055
            Console.SetError(originalError);
#pragma warning restore TUnit0055
        }
    }

    public static async Task<CliJsonResult> RunCliJsonAsync(
        string[] args, string input = "")
    {
        var result = await RunCliAsync(args, input);
        using var document = JsonDocument.Parse(result.Output);
        return new CliJsonResult(
            result.ExitCode, document.RootElement.Clone(), result.Error);
    }

    public static string TempFile(string contents, string extension = ".ws")
    {
        var path = Path.Combine(
            Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllText(path, contents);
        return path;
    }

    public static string MissingFile() => Path.Combine(
        Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ws");
}
