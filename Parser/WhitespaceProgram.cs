using System.Collections.ObjectModel;
using System.Numerics;
using System.Text;

namespace Esolang.Whitespace.Parser;

/// <summary>One significant token in Whitespace source.</summary>
public enum WhitespaceToken
{
    /// <summary>Space.</summary>
    Space,

    /// <summary>Tab.</summary>
    Tab,

    /// <summary>Linefeed.</summary>
    Linefeed,
}

/// <summary>The 24 Whitespace 0.3 instruction kinds.</summary>
public enum WhitespaceInstructionKind
{
    /// <summary>Push a number.</summary>
    Push,
    /// <summary>Duplicate the top stack value.</summary>
    Duplicate,
    /// <summary>Copy the nth stack value to the top.</summary>
    Copy,
    /// <summary>Swap the top two stack values.</summary>
    Swap,
    /// <summary>Discard the top stack value.</summary>
    Discard,
    /// <summary>Slide values below the top off the stack.</summary>
    Slide,
    /// <summary>Add the top two stack values.</summary>
    Add,
    /// <summary>Subtract the top stack value from the second value.</summary>
    Subtract,
    /// <summary>Multiply the top two stack values.</summary>
    Multiply,
    /// <summary>Floor-divide the second stack value by the top value.</summary>
    Divide,
    /// <summary>Floor-modulo the second stack value by the top value.</summary>
    Modulo,
    /// <summary>Store a value in the heap.</summary>
    Store,
    /// <summary>Retrieve a value from the heap.</summary>
    Retrieve,
    /// <summary>Mark a label.</summary>
    Mark,
    /// <summary>Call a subroutine.</summary>
    Call,
    /// <summary>Jump unconditionally.</summary>
    Jump,
    /// <summary>Pop a value and jump if it is zero.</summary>
    JumpIfZero,
    /// <summary>Pop a value and jump if it is negative.</summary>
    JumpIfNegative,
    /// <summary>Return from a subroutine.</summary>
    Return,
    /// <summary>End the program.</summary>
    End,
    /// <summary>Pop and output a character.</summary>
    OutputChar,
    /// <summary>Pop and output a number followed by a newline.</summary>
    OutputNumber,
    /// <summary>Read a character and store it in the heap.</summary>
    ReadChar,
    /// <summary>Read a number and store it in the heap.</summary>
    ReadNumber,
}

/// <summary>A position in Whitespace source text.</summary>
public readonly struct WhitespaceSourcePosition : IEquatable<WhitespaceSourcePosition>
{
    /// <summary>Initializes a source position.</summary>
    /// <param name="tokenIndex">Index among significant tokens.</param>
    /// <param name="offset">Character offset in the original source.</param>
    /// <param name="line">One-based line.</param>
    /// <param name="column">One-based column.</param>
    public WhitespaceSourcePosition(int tokenIndex, int offset, int line, int column)
    {
        TokenIndex = tokenIndex;
        Offset = offset;
        Line = line;
        Column = column;
    }

    /// <summary>Index among significant tokens.</summary>
    public int TokenIndex { get; }
    /// <summary>Character offset in the original source.</summary>
    public int Offset { get; }
    /// <summary>One-based line.</summary>
    public int Line { get; }
    /// <summary>One-based column.</summary>
    public int Column { get; }

    /// <inheritdoc/>
    public bool Equals(WhitespaceSourcePosition other)
        => TokenIndex == other.TokenIndex && Offset == other.Offset && Line == other.Line && Column == other.Column;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is WhitespaceSourcePosition other && Equals(other);
    /// <inheritdoc/>
    public override int GetHashCode()
    {
        unchecked { return ((TokenIndex * 397 ^ Offset) * 397 ^ Line) * 397 ^ Column; }
    }
    /// <summary>Compares two positions for equality.</summary>
    public static bool operator ==(WhitespaceSourcePosition left, WhitespaceSourcePosition right) => left.Equals(right);
    /// <summary>Compares two positions for inequality.</summary>
    public static bool operator !=(WhitespaceSourcePosition left, WhitespaceSourcePosition right) => !left.Equals(right);
    /// <inheritdoc/>
    public override string ToString() => $"line {Line}, column {Column} (offset {Offset}, token {TokenIndex})";
}

/// <summary>A Whitespace label: a sequence of Space/Tab bits.</summary>
public sealed class WhitespaceLabel : IEquatable<WhitespaceLabel>
{
    /// <summary>Initializes a label from its bits.</summary>
    /// <param name="bits">Bits as <c>0</c> (Space) and <c>1</c> (Tab) characters; may be empty.</param>
    /// <exception cref="ArgumentNullException"><paramref name="bits"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="bits"/> contains another character.</exception>
    public WhitespaceLabel(string bits)
    {
        if (bits is null) throw new ArgumentNullException(nameof(bits));
        foreach (var bit in bits)
            if (bit is not ('0' or '1'))
                throw new ArgumentException("Label bits must contain only '0' and '1'.", nameof(bits));
        Bits = bits;
    }

    /// <summary>Bits as <c>0</c> (Space) and <c>1</c> (Tab) characters.</summary>
    public string Bits { get; }

    /// <summary>Label in visible S/T notation, without the terminating L.</summary>
    public string Visible => Bits.Replace('0', 'S').Replace('1', 'T');

    /// <inheritdoc/>
    public bool Equals(WhitespaceLabel? other) => other is not null && Bits == other.Bits;
    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as WhitespaceLabel);
    /// <inheritdoc/>
    public override int GetHashCode() => Bits.GetHashCode();
    /// <summary>Compares two labels for equality.</summary>
    public static bool operator ==(WhitespaceLabel? left, WhitespaceLabel? right)
        => left is null ? right is null : left.Equals(right);
    /// <summary>Compares two labels for inequality.</summary>
    public static bool operator !=(WhitespaceLabel? left, WhitespaceLabel? right) => !(left == right);
    /// <inheritdoc/>
    public override string ToString() => Visible;
}

/// <summary>One parsed Whitespace instruction.</summary>
public sealed class WhitespaceInstruction
{
    /// <summary>Initializes an instruction.</summary>
    /// <param name="kind">Instruction kind.</param>
    /// <param name="number">Number operand for push/copy/slide.</param>
    /// <param name="label">Label operand for mark/call/jump instructions.</param>
    /// <param name="position">Source position.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not defined.</exception>
    /// <exception cref="ArgumentException">Operands do not match <paramref name="kind"/>.</exception>
    public WhitespaceInstruction(
        WhitespaceInstructionKind kind,
        BigInteger? number = null,
        WhitespaceLabel? label = null,
        WhitespaceSourcePosition position = default)
    {
        if (!Enum.IsDefined(typeof(WhitespaceInstructionKind), kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown instruction kind.");
        var needsNumber = kind is WhitespaceInstructionKind.Push or WhitespaceInstructionKind.Copy or WhitespaceInstructionKind.Slide;
        var needsLabel = kind is WhitespaceInstructionKind.Mark or WhitespaceInstructionKind.Call
            or WhitespaceInstructionKind.Jump or WhitespaceInstructionKind.JumpIfZero
            or WhitespaceInstructionKind.JumpIfNegative;
        if (needsNumber != number.HasValue)
            throw new ArgumentException(needsNumber ? "This instruction requires a number operand." : "This instruction does not take a number operand.", nameof(number));
        if (needsLabel != label is not null)
            throw new ArgumentException(needsLabel ? "This instruction requires a label operand." : "This instruction does not take a label operand.", nameof(label));
        Kind = kind;
        Number = number;
        Label = label;
        Position = position;
    }

    /// <summary>Instruction kind.</summary>
    public WhitespaceInstructionKind Kind { get; }
    /// <summary>Number operand, when present.</summary>
    public BigInteger? Number { get; }
    /// <summary>Label operand, when present.</summary>
    public WhitespaceLabel? Label { get; }
    /// <summary>Source position of the first significant token.</summary>
    public WhitespaceSourcePosition Position { get; }
    /// <summary>
    /// Resolved mark instruction index for call/jump instructions;
    /// the instruction's own index for mark; otherwise null.
    /// </summary>
    public int? TargetIndex { get; internal set; }

    internal WhitespaceInstruction WithTarget(int? target)
        => new(Kind, Number, Label, Position) { TargetIndex = target };

    /// <summary>Stable kebab-case command name used in step reporting.</summary>
    public string CommandName
    {
        get
        {
            // The constructor rejects undefined kinds; the guard
            // keeps the throw without an unreachable switch arm,
            // and the discard arm below is ReadNumber.
            if ((uint)Kind > (uint)WhitespaceInstructionKind.ReadNumber) throw new InvalidOperationException("Unknown instruction kind.");
            return Kind switch
            {
                WhitespaceInstructionKind.Push => "push",
                WhitespaceInstructionKind.Duplicate => "duplicate",
                WhitespaceInstructionKind.Copy => "copy",
                WhitespaceInstructionKind.Swap => "swap",
                WhitespaceInstructionKind.Discard => "discard",
                WhitespaceInstructionKind.Slide => "slide",
                WhitespaceInstructionKind.Add => "add",
                WhitespaceInstructionKind.Subtract => "subtract",
                WhitespaceInstructionKind.Multiply => "multiply",
                WhitespaceInstructionKind.Divide => "divide",
                WhitespaceInstructionKind.Modulo => "modulo",
                WhitespaceInstructionKind.Store => "store",
                WhitespaceInstructionKind.Retrieve => "retrieve",
                WhitespaceInstructionKind.Mark => "mark",
                WhitespaceInstructionKind.Call => "call",
                WhitespaceInstructionKind.Jump => "jump",
                WhitespaceInstructionKind.JumpIfZero => "jump-if-zero",
                WhitespaceInstructionKind.JumpIfNegative => "jump-if-negative",
                WhitespaceInstructionKind.Return => "return",
                WhitespaceInstructionKind.End => "end",
                WhitespaceInstructionKind.OutputChar => "output-char",
                WhitespaceInstructionKind.OutputNumber => "output-number",
                WhitespaceInstructionKind.ReadChar => "read-char",
                _ => "read-number",
            };
        }
    }

    /// <inheritdoc/>
    public override string ToString()
        => Number.HasValue ? $"{CommandName} {Number.Value}"
            : Label is not null ? $"{CommandName} {Label.Visible}"
            : CommandName;
}

/// <summary>An immutable parsed Whitespace program with resolved labels.</summary>
public sealed class WhitespaceProgram
{
    readonly WhitespaceInstruction[] instructions;
    readonly ReadOnlyDictionary<string, int> labels;

    /// <summary>Initializes a program and resolves its labels.</summary>
    /// <param name="instructions">Instructions in execution order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="instructions"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// An instruction is null, a label is duplicated, or a call/jump
    /// references an undefined label.
    /// </exception>
    public WhitespaceProgram(IEnumerable<WhitespaceInstruction> instructions)
    {
        if (instructions is null) throw new ArgumentNullException(nameof(instructions));
        var list = new List<WhitespaceInstruction>();
        foreach (var instruction in instructions)
        {
            if (instruction is null)
                throw new ArgumentException("Instructions must not contain null.", nameof(instructions));
            list.Add(instruction);
        }

        var labelMap = new Dictionary<string, int>();
        for (var i = 0; i < list.Count; i++)
        {
            var instruction = list[i];
            if (instruction.Kind != WhitespaceInstructionKind.Mark) continue;
            var bits = instruction.Label!.Bits;
            if (labelMap.ContainsKey(bits))
                throw new ArgumentException($"Duplicate label '{instruction.Label.Visible}'.", nameof(instructions));
            labelMap.Add(bits, i);
        }

        this.instructions = new WhitespaceInstruction[list.Count];
        for (var i = 0; i < list.Count; i++)
        {
            var instruction = list[i];
            int? target = null;
            if (instruction.Kind == WhitespaceInstructionKind.Mark)
            {
                target = i;
            }
            else if (instruction.Label is not null)
            {
                if (!labelMap.TryGetValue(instruction.Label.Bits, out var resolved))
                    throw new ArgumentException($"Undefined label '{instruction.Label.Visible}'.", nameof(instructions));
                target = resolved;
            }
            this.instructions[i] = instruction.WithTarget(target);
        }
        labels = new ReadOnlyDictionary<string, int>(labelMap);
        Instructions = new ReadOnlyCollection<WhitespaceInstruction>(this.instructions);
    }

    /// <summary>Instructions in execution order.</summary>
    public IReadOnlyList<WhitespaceInstruction> Instructions { get; }

    /// <summary>Label bits to mark instruction index.</summary>
    public IReadOnlyDictionary<string, int> Labels => labels;

    /// <summary>Canonical source in visible S/T/L notation.</summary>
    public string CanonicalSource => WhitespaceParser.Format(this, WhitespaceAlphabet.Stl);

    /// <summary>Formats this program in an alphabet.</summary>
    /// <param name="alphabet">Alphabet to use; defaults to raw space/tab/linefeed.</param>
    /// <returns>Formatted source without comments.</returns>
    public string Format(WhitespaceAlphabet? alphabet = null)
        => WhitespaceParser.Format(this, alphabet ?? WhitespaceAlphabet.Raw);

    internal static string EncodeTokens(IEnumerable<WhitespaceToken> tokens, WhitespaceAlphabet alphabet)
    {
        var builder = new StringBuilder();
        foreach (var token in tokens) builder.Append(alphabet[token]);
        return builder.ToString();
    }
}

/// <summary>A Whitespace parse error with source position.</summary>
public sealed class WhitespaceParseException : FormatException
{
    /// <summary>Initializes a parse exception.</summary>
    /// <param name="message">Error message.</param>
    /// <param name="position">Source position.</param>
    public WhitespaceParseException(string message, WhitespaceSourcePosition position)
        : base($"{message} ({position})") => Position = position;

    /// <summary>Source position of the error.</summary>
    public WhitespaceSourcePosition Position { get; }
}
