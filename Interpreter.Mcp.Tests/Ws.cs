using System.Text;

namespace Esolang.Whitespace.Interpreter.Mcp.Tests;

/// <summary>
/// Tiny STL-notation assembler for test programs. One step is one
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

}
