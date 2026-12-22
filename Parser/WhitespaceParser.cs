using System.Numerics;
using System.Text;

namespace Esolang.Whitespace.Parser;

/// <summary>
/// Parser and formatter for Whitespace 0.3 programs. Characters that
/// do not start an alphabet token are comments; tokenization uses
/// longest match so multi-character alphabet tokens work.
/// </summary>
public static class WhitespaceParser
{
    internal readonly struct TokenAt
    {
        public TokenAt(WhitespaceToken token, WhitespaceSourcePosition position)
        {
            Token = token;
            Position = position;
        }
        public WhitespaceToken Token { get; }
        public WhitespaceSourcePosition Position { get; }
    }

    /// <summary>Parses Whitespace source.</summary>
    /// <param name="source">Source text.</param>
    /// <param name="alphabet">Alphabet; defaults to raw space/tab/linefeed.</param>
    /// <returns>The parsed program with resolved labels.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is null.</exception>
    /// <exception cref="WhitespaceParseException">The source is not a valid program.</exception>
    public static WhitespaceProgram Parse(string source, WhitespaceAlphabet? alphabet = null)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return Parse(source.AsSpan(), alphabet);
    }

    /// <summary>Parses Whitespace source.</summary>
    /// <param name="source">Source text.</param>
    /// <param name="alphabet">Alphabet; defaults to raw space/tab/linefeed.</param>
    /// <returns>The parsed program with resolved labels.</returns>
    /// <exception cref="WhitespaceParseException">The source is not a valid program.</exception>
    public static WhitespaceProgram Parse(ReadOnlySpan<char> source, WhitespaceAlphabet? alphabet = null)
    {
        var tokens = Tokenize(source, alphabet ?? WhitespaceAlphabet.Raw);
        var cursor = new Cursor(tokens, source.Length);
        var instructions = new List<WhitespaceInstruction>();
        while (!cursor.AtEnd)
            instructions.Add(ParseInstruction(cursor));

        try
        {
            return new WhitespaceProgram(instructions);
        }
        catch (ArgumentException ex)
        {
            // Label resolution failures are parse errors at the
            // offending instruction.
            var offender = FindLabelOffender(instructions, ex.Message);
            throw new WhitespaceParseException(ex.Message, offender?.Position ?? EndPosition(tokens, source.Length));
        }
    }

    /// <summary>Tries to parse Whitespace source.</summary>
    /// <param name="source">Source text.</param>
    /// <param name="program">Parsed program on success.</param>
    /// <param name="error">Parse error on failure.</param>
    /// <param name="alphabet">Alphabet; defaults to raw space/tab/linefeed.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public static bool TryParse(
        string source,
        out WhitespaceProgram? program,
        out WhitespaceParseException? error,
        WhitespaceAlphabet? alphabet = null)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return TryParse(source.AsSpan(), out program, out error, alphabet);
    }

    /// <summary>Tries to parse Whitespace source.</summary>
    /// <param name="source">Source text.</param>
    /// <param name="program">Parsed program on success.</param>
    /// <param name="error">Parse error on failure.</param>
    /// <param name="alphabet">Alphabet; defaults to raw space/tab/linefeed.</param>
    /// <returns>Whether parsing succeeded.</returns>
    public static bool TryParse(
        ReadOnlySpan<char> source,
        out WhitespaceProgram? program,
        out WhitespaceParseException? error,
        WhitespaceAlphabet? alphabet = null)
    {
        try
        {
            program = Parse(source, alphabet);
            error = null;
            return true;
        }
        catch (WhitespaceParseException ex)
        {
            program = null;
            error = ex;
            return false;
        }
    }

    /// <summary>Formats a program in an alphabet, without comments.</summary>
    /// <param name="program">Program to format.</param>
    /// <param name="alphabet">Alphabet; defaults to raw space/tab/linefeed.</param>
    /// <returns>Formatted source.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="program"/> is null.</exception>
    public static string Format(WhitespaceProgram program, WhitespaceAlphabet? alphabet = null)
    {
        if (program is null) throw new ArgumentNullException(nameof(program));
        var alpha = alphabet ?? WhitespaceAlphabet.Raw;
        var builder = new StringBuilder();
        foreach (var instruction in program.Instructions)
            foreach (var token in EncodeInstruction(instruction))
                builder.Append(alpha[token]);
        return builder.ToString();
    }

    /// <summary>
    /// Converts source between alphabets at the token level. Comments
    /// are dropped; the program is not required to be valid.
    /// </summary>
    /// <param name="source">Source text.</param>
    /// <param name="from">Source alphabet.</param>
    /// <param name="to">Destination alphabet.</param>
    /// <returns>Converted source.</returns>
    /// <exception cref="ArgumentNullException">An argument is null.</exception>
    public static string Convert(string source, WhitespaceAlphabet from, WhitespaceAlphabet to)
    {
        if (source is null) throw new ArgumentNullException(nameof(source));
        return Convert(source.AsSpan(), from, to);
    }

    /// <summary>
    /// Converts source between alphabets at the token level. Comments
    /// are dropped; the program is not required to be valid.
    /// </summary>
    /// <param name="source">Source text.</param>
    /// <param name="from">Source alphabet.</param>
    /// <param name="to">Destination alphabet.</param>
    /// <returns>Converted source.</returns>
    /// <exception cref="ArgumentNullException">An alphabet is null.</exception>
    public static string Convert(ReadOnlySpan<char> source, WhitespaceAlphabet from, WhitespaceAlphabet to)
    {
        if (from is null) throw new ArgumentNullException(nameof(from));
        if (to is null) throw new ArgumentNullException(nameof(to));
        var builder = new StringBuilder();
        foreach (var tokenAt in Tokenize(source, from))
            builder.Append(to[tokenAt.Token]);
        return builder.ToString();
    }

    internal static List<TokenAt> Tokenize(ReadOnlySpan<char> source, WhitespaceAlphabet alphabet)
    {
        var candidates = new[]
        {
            (Token: WhitespaceToken.Space, Text: alphabet.Space),
            (Token: WhitespaceToken.Tab, Text: alphabet.Tab),
            (Token: WhitespaceToken.Linefeed, Text: alphabet.Linefeed),
        };
        Array.Sort(candidates, static (a, b) => b.Text.Length.CompareTo(a.Text.Length));

        var result = new List<TokenAt>();
        var line = 1;
        var column = 1;
        var i = 0;
        while (i < source.Length)
        {
            var matched = false;
            foreach (var (token, text) in candidates)
            {
                if (i + text.Length > source.Length) continue;
                if (!source.Slice(i, text.Length).SequenceEqual(text.AsSpan())) continue;
                result.Add(new TokenAt(token, new WhitespaceSourcePosition(result.Count, i, line, column)));
                for (var j = 0; j < text.Length; j++)
                    Advance(source[i + j], ref line, ref column);
                i += text.Length;
                matched = true;
                break;
            }
            if (!matched)
            {
                Advance(source[i], ref line, ref column);
                i++;
            }
        }
        return result;
    }

    static void Advance(char c, ref int line, ref int column)
    {
        if (c == '\n')
        {
            line++;
            column = 1;
        }
        else
        {
            column++;
        }
    }

    #pragma warning disable IDE0056 // System.Index is unavailable on netstandard2.0.
    static WhitespaceSourcePosition EndPosition(List<TokenAt> tokens, int sourceLength)
        => tokens.Count == 0
            ? new WhitespaceSourcePosition(0, sourceLength, 1, sourceLength + 1)
            : tokens[tokens.Count - 1].Position;

    #pragma warning restore IDE0056

    static WhitespaceInstruction? FindLabelOffender(List<WhitespaceInstruction> instructions, string message)
    {
        // Single return at the end: the caller only runs this after
        // label resolution failed, so an offender always exists and
        // a separate "return null" fallback would be unreachable.
        WhitespaceInstruction? offender = null;
        var seen = new HashSet<string>();
        foreach (var instruction in instructions)
        {
            if (instruction.Kind != WhitespaceInstructionKind.Mark) continue;
            if (!seen.Add(instruction.Label!.Bits) && message.StartsWith("Duplicate label", StringComparison.Ordinal))
            {
                offender = instruction;
                break;
            }
        }
        if (offender is null)
        {
            foreach (var instruction in instructions)
            {
                if (instruction.Label is not null
                    && instruction.Kind != WhitespaceInstructionKind.Mark
                    && !seen.Contains(instruction.Label.Bits))
                {
                    offender = instruction;
                    break;
                }
            }
        }
        return offender;
    }

    sealed class Cursor
    {
        readonly List<TokenAt> tokens;
        readonly int sourceLength;
        int index;

        public Cursor(List<TokenAt> tokens, int sourceLength)
        {
            this.tokens = tokens;
            this.sourceLength = sourceLength;
        }

        public bool AtEnd => index >= tokens.Count;

        public WhitespaceSourcePosition Position
            => AtEnd ? EndPosition(tokens, sourceLength) : tokens[index].Position;

        public WhitespaceToken Next(string what)
        {
            if (AtEnd)
                throw new WhitespaceParseException($"Unexpected end of source while reading {what}.", Position);
            return tokens[index++].Token;
        }

        public BigInteger ReadNumber()
        {
            var sign = Next("a number sign");
            if (sign == WhitespaceToken.Linefeed)
                throw new WhitespaceParseException("A number must start with Space (positive) or Tab (negative).", tokens[index - 1].Position);
            var value = BigInteger.Zero;
            while (true)
            {
                var token = Next("a number");
                if (token == WhitespaceToken.Linefeed) break;
                value = (value << 1) + (token == WhitespaceToken.Tab ? BigInteger.One : BigInteger.Zero);
            }
            return sign == WhitespaceToken.Tab ? -value : value;
        }

        public WhitespaceLabel ReadLabel()
        {
            var bits = new StringBuilder();
            while (true)
            {
                var token = Next("a label");
                if (token == WhitespaceToken.Linefeed) break;
                bits.Append(token == WhitespaceToken.Tab ? '1' : '0');
            }
            return new WhitespaceLabel(bits.ToString());
        }
    }

    // The discard/default arms below merge with the last real
    // token: the tokenizer only ever produces Space, Tab, and
    // Linefeed, so a separate invalid-token arm would be
    // unreachable. Invalid instruction *combinations* still throw
    // from the specific parsers (StackTabNext, Arithmetic, ...).
    static WhitespaceInstruction ParseInstruction(Cursor cursor)
    {
        var position = cursor.Position;
        var imp = cursor.Next("an instruction");
        switch (imp)
        {
            case WhitespaceToken.Space:
            {
                var next = cursor.Next("a stack instruction");
                return next switch
                {
                    WhitespaceToken.Space => new(WhitespaceInstructionKind.Push, cursor.ReadNumber(), position: position),
                    WhitespaceToken.Linefeed => StackNext(cursor, position),
                    _ => StackTabNext(cursor, position),
                };
            }
            case WhitespaceToken.Tab:
            {
                var next = cursor.Next("an instruction modifier");
                return next switch
                {
                    WhitespaceToken.Space => Arithmetic(cursor, position),
                    WhitespaceToken.Tab => Heap(cursor, position),
                    _ => Io(cursor, position),
                };
            }
            default:
                return Flow(cursor, position);
        }
    }

    static WhitespaceInstruction StackNext(Cursor cursor, WhitespaceSourcePosition position)
    {
        var next = cursor.Next("a stack instruction");
        return next switch
        {
            WhitespaceToken.Space => new(WhitespaceInstructionKind.Duplicate, position: position),
            WhitespaceToken.Tab => new(WhitespaceInstructionKind.Swap, position: position),
            _ => new(WhitespaceInstructionKind.Discard, position: position),
        };
    }

    static WhitespaceInstruction StackTabNext(Cursor cursor, WhitespaceSourcePosition position)
    {
        var next = cursor.Next("a stack instruction");
        return next switch
        {
            WhitespaceToken.Space => new(WhitespaceInstructionKind.Copy, cursor.ReadNumber(), position: position),
            WhitespaceToken.Linefeed => new(WhitespaceInstructionKind.Slide, cursor.ReadNumber(), position: position),
            _ => throw new WhitespaceParseException("Invalid stack instruction: [Tab][Tab] is not a stack operation.", position),
        };
    }

    static WhitespaceInstruction Arithmetic(Cursor cursor, WhitespaceSourcePosition position)
    {
        var a = cursor.Next("an arithmetic instruction");
        var b = cursor.Next("an arithmetic instruction");
        var kind = (a, b) switch
        {
            (WhitespaceToken.Space, WhitespaceToken.Space) => WhitespaceInstructionKind.Add,
            (WhitespaceToken.Space, WhitespaceToken.Tab) => WhitespaceInstructionKind.Subtract,
            (WhitespaceToken.Space, WhitespaceToken.Linefeed) => WhitespaceInstructionKind.Multiply,
            (WhitespaceToken.Tab, WhitespaceToken.Space) => WhitespaceInstructionKind.Divide,
            (WhitespaceToken.Tab, WhitespaceToken.Tab) => WhitespaceInstructionKind.Modulo,
            _ => throw new WhitespaceParseException("Invalid arithmetic instruction.", position),
        };
        return new(kind, position: position);
    }

    static WhitespaceInstruction Heap(Cursor cursor, WhitespaceSourcePosition position)
    {
        var next = cursor.Next("a heap instruction");
        return next switch
        {
            WhitespaceToken.Space => new(WhitespaceInstructionKind.Store, position: position),
            WhitespaceToken.Tab => new(WhitespaceInstructionKind.Retrieve, position: position),
            _ => throw new WhitespaceParseException("Invalid heap instruction.", position),
        };
    }

    static WhitespaceInstruction Io(Cursor cursor, WhitespaceSourcePosition position)
    {
        var a = cursor.Next("an I/O instruction");
        var b = cursor.Next("an I/O instruction");
        var kind = (a, b) switch
        {
            (WhitespaceToken.Space, WhitespaceToken.Space) => WhitespaceInstructionKind.OutputChar,
            (WhitespaceToken.Space, WhitespaceToken.Tab) => WhitespaceInstructionKind.OutputNumber,
            (WhitespaceToken.Tab, WhitespaceToken.Space) => WhitespaceInstructionKind.ReadChar,
            (WhitespaceToken.Tab, WhitespaceToken.Tab) => WhitespaceInstructionKind.ReadNumber,
            _ => throw new WhitespaceParseException("Invalid I/O instruction.", position),
        };
        return new(kind, position: position);
    }

    static WhitespaceInstruction Flow(Cursor cursor, WhitespaceSourcePosition position)
    {
        var a = cursor.Next("a flow-control instruction");
        var b = cursor.Next("a flow-control instruction");
        return (a, b) switch
        {
            (WhitespaceToken.Space, WhitespaceToken.Space) =>
                new(WhitespaceInstructionKind.Mark, label: cursor.ReadLabel(), position: position),
            (WhitespaceToken.Space, WhitespaceToken.Tab) =>
                new(WhitespaceInstructionKind.Call, label: cursor.ReadLabel(), position: position),
            (WhitespaceToken.Space, WhitespaceToken.Linefeed) =>
                new(WhitespaceInstructionKind.Jump, label: cursor.ReadLabel(), position: position),
            (WhitespaceToken.Tab, WhitespaceToken.Space) =>
                new(WhitespaceInstructionKind.JumpIfZero, label: cursor.ReadLabel(), position: position),
            (WhitespaceToken.Tab, WhitespaceToken.Tab) =>
                new(WhitespaceInstructionKind.JumpIfNegative, label: cursor.ReadLabel(), position: position),
            (WhitespaceToken.Tab, WhitespaceToken.Linefeed) =>
                new(WhitespaceInstructionKind.Return, position: position),
            (WhitespaceToken.Linefeed, WhitespaceToken.Linefeed) =>
                new(WhitespaceInstructionKind.End, position: position),
            _ => throw new WhitespaceParseException("Invalid flow-control instruction.", position),
        };
    }

    internal static IEnumerable<WhitespaceToken> EncodeInstruction(WhitespaceInstruction instruction)
    {
        // The instruction constructor already rejects undefined
        // kinds; this guard keeps the throw for a kind that somehow
        // bypassed it, without an unreachable switch default.
        if ((uint)instruction.Kind > (uint)WhitespaceInstructionKind.ReadNumber) throw new InvalidOperationException("Unknown instruction kind.");
        const WhitespaceToken S = WhitespaceToken.Space;
        const WhitespaceToken T = WhitespaceToken.Tab;
        const WhitespaceToken L = WhitespaceToken.Linefeed;
        switch (instruction.Kind)
        {
            case WhitespaceInstructionKind.Push:
                yield return S; yield return S;
                foreach (var token in EncodeNumber(instruction.Number!.Value)) yield return token;
                break;
            case WhitespaceInstructionKind.Duplicate:
                yield return S; yield return L; yield return S; break;
            case WhitespaceInstructionKind.Copy:
                yield return S; yield return T; yield return S;
                foreach (var token in EncodeNumber(instruction.Number!.Value)) yield return token;
                break;
            case WhitespaceInstructionKind.Swap:
                yield return S; yield return L; yield return T; break;
            case WhitespaceInstructionKind.Discard:
                yield return S; yield return L; yield return L; break;
            case WhitespaceInstructionKind.Slide:
                yield return S; yield return T; yield return L;
                foreach (var token in EncodeNumber(instruction.Number!.Value)) yield return token;
                break;
            case WhitespaceInstructionKind.Add:
                yield return T; yield return S; yield return S; yield return S; break;
            case WhitespaceInstructionKind.Subtract:
                yield return T; yield return S; yield return S; yield return T; break;
            case WhitespaceInstructionKind.Multiply:
                yield return T; yield return S; yield return S; yield return L; break;
            case WhitespaceInstructionKind.Divide:
                yield return T; yield return S; yield return T; yield return S; break;
            case WhitespaceInstructionKind.Modulo:
                yield return T; yield return S; yield return T; yield return T; break;
            case WhitespaceInstructionKind.Store:
                yield return T; yield return T; yield return S; break;
            case WhitespaceInstructionKind.Retrieve:
                yield return T; yield return T; yield return T; break;
            case WhitespaceInstructionKind.Mark:
                yield return L; yield return S; yield return S;
                foreach (var token in EncodeLabel(instruction.Label!)) yield return token;
                break;
            case WhitespaceInstructionKind.Call:
                yield return L; yield return S; yield return T;
                foreach (var token in EncodeLabel(instruction.Label!)) yield return token;
                break;
            case WhitespaceInstructionKind.Jump:
                yield return L; yield return S; yield return L;
                foreach (var token in EncodeLabel(instruction.Label!)) yield return token;
                break;
            case WhitespaceInstructionKind.JumpIfZero:
                yield return L; yield return T; yield return S;
                foreach (var token in EncodeLabel(instruction.Label!)) yield return token;
                break;
            case WhitespaceInstructionKind.JumpIfNegative:
                yield return L; yield return T; yield return T;
                foreach (var token in EncodeLabel(instruction.Label!)) yield return token;
                break;
            case WhitespaceInstructionKind.Return:
                yield return L; yield return T; yield return L; break;
            case WhitespaceInstructionKind.End:
                yield return L; yield return L; yield return L; break;
            case WhitespaceInstructionKind.OutputChar:
                yield return T; yield return L; yield return S; yield return S; break;
            case WhitespaceInstructionKind.OutputNumber:
                yield return T; yield return L; yield return S; yield return T; break;
            case WhitespaceInstructionKind.ReadChar:
                yield return T; yield return L; yield return T; yield return S; break;
            case WhitespaceInstructionKind.ReadNumber:
                yield return T; yield return L; yield return T; yield return T; break;
        }
    }

    static IEnumerable<WhitespaceToken> EncodeNumber(BigInteger value)
    {
        yield return value.Sign < 0 ? WhitespaceToken.Tab : WhitespaceToken.Space;
        var magnitude = BigInteger.Abs(value);
        if (magnitude.IsZero)
        {
            yield return WhitespaceToken.Linefeed;
            yield break;
        }
        var bits = new List<WhitespaceToken>();
        while (!magnitude.IsZero)
        {
            bits.Add(magnitude.IsEven ? WhitespaceToken.Space : WhitespaceToken.Tab);
            magnitude >>= 1;
        }
        bits.Reverse();
        foreach (var bit in bits) yield return bit;
        yield return WhitespaceToken.Linefeed;
    }

    static IEnumerable<WhitespaceToken> EncodeLabel(WhitespaceLabel label)
    {
        foreach (var bit in label.Bits)
            yield return bit == '1' ? WhitespaceToken.Tab : WhitespaceToken.Space;
        yield return WhitespaceToken.Linefeed;
    }
}
