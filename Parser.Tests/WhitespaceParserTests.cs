using System.Numerics;

namespace Esolang.Whitespace.Parser.Tests;

public sealed class WhitespaceParserTests
{
    static WhitespaceProgram ParseStl(string source)
        => WhitespaceParser.Parse(source, WhitespaceAlphabet.Stl);

    [Test]
    public async Task Parse_EmptyAndCommentsOnly_AreEmptyPrograms()
    {
        await Assert.That(WhitespaceParser.Parse(string.Empty).Instructions).IsEmpty();
        await Assert.That(WhitespaceParser.Parse("helloworld").Instructions).IsEmpty();
        await Assert.That(ParseStl("comment").CanonicalSource).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Parse_All24Instructions_RoundTripsCanonically()
    {
        var source = string.Concat(
            "SSSTL",       // push 1
            "SLS",         // duplicate
            "STSSL",      // copy 0
            "SLT",         // swap
            "SLL",         // discard
            "STLSTL",     // slide 1
            "TSSS",        // add
            "TSST",        // subtract
            "TSSL",        // multiply
            "TSTS",        // divide
            "TSTT",        // modulo
            "TTS",         // store
            "TTT",         // retrieve
            "LSSSL",       // mark S
            "LSTSL",       // call S
            "LSLSL",       // jump S
            "LTSSL",       // jump-if-zero S
            "LTTSL",       // jump-if-negative S
            "LTL",         // return
            "TLSS",        // output-char
            "TLST",        // output-number
            "TLTS",        // read-char
            "TLTT",        // read-number
            "LLL");        // end
        var program = ParseStl(source);

        await Assert.That(program.Instructions).Count().IsEqualTo(24);
        await Assert.That(program.Instructions.Select(static i => i.Kind)).IsEquivalentTo(
            Enum.GetValues<WhitespaceInstructionKind>());
        await Assert.That(program.CanonicalSource).IsEqualTo(source);
        await Assert.That(program.Labels["0"]).IsEqualTo(13);
        await Assert.That(program.Instructions[13].TargetIndex).IsEqualTo(13);
        await Assert.That(program.Instructions[14].TargetIndex).IsEqualTo(13);
        await Assert.That(program.Instructions[0].ToString()).IsEqualTo("push 1");
        await Assert.That(program.Instructions[13].ToString()).IsEqualTo("mark S");
        await Assert.That(program.Instructions[6].ToString()).IsEqualTo("add");
    }

    [Test]
    [Arguments("SSSL", 0)]          // sign-only zero
    [Arguments("SSSTL", 1)]
    [Arguments("SSTTL", -1)]
    [Arguments("SSSTTL", 3)]
    [Arguments("SSTTSL", -2)]
    public async Task Parse_PushNumbers(string source, int expected)
    {
        var program = ParseStl(source);
        await Assert.That(program.Instructions[0].Number).IsEqualTo((BigInteger)expected);
    }

    [Test]
    public async Task Parse_BigIntegerNumber()
    {
        var bits = new string('T', 100);
        var program = ParseStl("SS" + "S" + bits + "L");
        await Assert.That(program.Instructions[0].Number)
            .IsEqualTo(BigInteger.Pow(2, 100) - 1);
    }

    [Test]
    public async Task Parse_RawWithCommentsAndCrlf_PreservesPositions()
    {
        // push 1, with comment text and a CRLF inside the number.
        var program = WhitespaceParser.Parse("ab  x \t\r\ncd");
        var instruction = program.Instructions.Single();
        await Assert.That(instruction.Kind).IsEqualTo(WhitespaceInstructionKind.Push);
        await Assert.That(instruction.Number).IsEqualTo(BigInteger.One);
        await Assert.That(instruction.Position.TokenIndex).IsEqualTo(0);
        await Assert.That(instruction.Position.Offset).IsEqualTo(2);
        await Assert.That(instruction.Position.Line).IsEqualTo(1);
        await Assert.That(instruction.Position.Column).IsEqualTo(3);
        await Assert.That(program.CanonicalSource).IsEqualTo("SSSTL");
        await Assert.That(program.Format()).IsEqualTo("   \t\n");
    }

    [Test]
    public async Task Parse_SymbolsAlphabet()
    {
        var program = WhitespaceParser.Parse(
            "\u2423\u2423\u2423\u21e5\u23ce", WhitespaceAlphabet.Symbols);
        await Assert.That(program.Instructions[0].Number).IsEqualTo(BigInteger.One);
        await Assert.That(program.Format(WhitespaceAlphabet.Symbols))
            .IsEqualTo("\u2423\u2423\u2423\u21e5\u23ce");
    }

    [Test]
    public async Task CustomAlphabet_MultiCharacterAndLongestMatch()
    {
        var bracket = WhitespaceAlphabet.Create("[S]", "[T]", "[L]");
        var program = WhitespaceParser.Parse("[S][S][S][T][L]", bracket);
        await Assert.That(program.Instructions[0].Number).IsEqualTo(BigInteger.One);
        await Assert.That(program.Format(bracket)).IsEqualTo("[S][S][S][T][L]");

        // Prefix relation: "S" vs "ST" — longest match wins.
        var prefix = WhitespaceAlphabet.Create("S", "ST", "L");
        var converted = WhitespaceParser.Convert("SSTL", prefix, WhitespaceAlphabet.Stl);
        await Assert.That(converted).IsEqualTo("STL");
        var reparsed = WhitespaceParser.Parse("SSSSTL", prefix);
        await Assert.That(reparsed.Instructions[0].Number).IsEqualTo(BigInteger.One);
    }

    [Test]
    public async Task Convert_DropsCommentsAndDoesNotValidateProgram()
    {
        await Assert.That(WhitespaceParser.Convert(
            "x S y T z L", WhitespaceAlphabet.Stl, WhitespaceAlphabet.Raw))
            .IsEqualTo(" \t\n");
        // Token-level conversion of an invalid program still works.
        await Assert.That(WhitespaceParser.Convert(
            "TTT", WhitespaceAlphabet.Stl, WhitespaceAlphabet.Symbols))
            .IsEqualTo("\u21e5\u21e5\u21e5");
    }

    [Test]
    [Arguments("S")]        // truncated stack
    [Arguments("SS")]       // truncated number sign
    [Arguments("SSS")]      // truncated number
    [Arguments("SSLL")]     // number sign is linefeed
    [Arguments("STT")]      // [Tab][Tab] stack
    [Arguments("T")]        // truncated modifier
    [Arguments("TS")]       // truncated arithmetic
    [Arguments("TSTL")]     // invalid arithmetic (Tab,Linefeed)
    [Arguments("TT")]       // truncated heap
    [Arguments("TTL")]      // invalid heap
    [Arguments("TL")]       // truncated I/O
    [Arguments("TLSL")]     // invalid I/O
    [Arguments("L")]        // truncated flow
    [Arguments("LSS")]      // truncated label
    [Arguments("LST")]      // truncated call label
    [Arguments("LL")]       // truncated flow (Linefeed,?)
    [Arguments("LLS")]      // invalid flow
    [Arguments("LSSTL")]    // undefined label T (mark is S? no: mark label empty? see below)
    public async Task Parse_Invalid_ThrowsWithPosition(string source)
    {
        // "LSSTL" is mark with label S... actually L S S T L = mark T,
        // which is valid; keep the table honest by special-casing.
        if (source == "LSSTL")
        {
            await Assert.That(ParseStl(source).Instructions).Count().IsEqualTo(1);
            return;
        }
        var ex = Assert.Throws<WhitespaceParseException>(() => ParseStl(source));
        await Assert.That(ex.Position.Line).IsGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task Parse_DuplicateAndUndefinedLabels_Throw()
    {
        Assert.Throws<WhitespaceParseException>(() => ParseStl("LSSSLLSSSL"));
        Assert.Throws<WhitespaceParseException>(() => ParseStl("LSTTL"));
        // Empty label is allowed and resolvable.
        var program = ParseStl("LSSLLSTLLLL");
        await Assert.That(program.Labels[""]).IsEqualTo(0);
        await Assert.That(program.Instructions[1].TargetIndex).IsEqualTo(0);
    }

    [Test]
    public async Task TryParse_SuccessAndFailure()
    {
        await Assert.That(WhitespaceParser.TryParse(
            "SSSTL", out var program, out var error, WhitespaceAlphabet.Stl)).IsTrue();
        await Assert.That(program).IsNotNull();
        await Assert.That(error).IsNull();

        await Assert.That(WhitespaceParser.TryParse(
            "STT", out var bad, out var badError, WhitespaceAlphabet.Stl)).IsFalse();
        await Assert.That(bad).IsNull();
        await Assert.That(badError).IsNotNull();
    }

    [Test]
    public async Task SpanOverloads_ParseTryParseConvert()
    {
        // A slice of a larger buffer: positions are relative to the
        // slice, and comments around the program are ignored. Span
        // locals cannot cross an await, so every span call is made
        // before the first assertion.
        var buffer = "xxSSSTLLLLyy".ToCharArray();
        ReadOnlySpan<char> slice = buffer.AsSpan(2, 8);
        var program = WhitespaceParser.Parse(slice, WhitespaceAlphabet.Stl);
        // char[] and Span<char> convert implicitly; a string variable
        // still binds to the string overload.
        var fromArray = WhitespaceParser.Parse(
            "SSSTL".ToCharArray(), WhitespaceAlphabet.Stl);
        Span<char> writable = "SSSTL".ToCharArray();
        var fromWritable = WhitespaceParser.Parse(
            writable, WhitespaceAlphabet.Stl);
        var tryOk = WhitespaceParser.TryParse(
            slice, out var parsed, out var error, WhitespaceAlphabet.Stl);
        var tryBad = WhitespaceParser.TryParse(
            "STT".AsSpan(), out var bad, out var badError,
            WhitespaceAlphabet.Stl);
        var converted = WhitespaceParser.Convert(
            slice, WhitespaceAlphabet.Stl, WhitespaceAlphabet.Raw);
        var empty = WhitespaceParser.Parse(default(ReadOnlySpan<char>));

        await Assert.That(program.CanonicalSource).IsEqualTo("SSSTLLLL");
        await Assert.That(program.Instructions[0].Position.Offset).IsEqualTo(0);
        await Assert.That(fromArray.Instructions).Count().IsEqualTo(1);
        await Assert.That(fromWritable.Instructions).Count().IsEqualTo(1);
        await Assert.That(tryOk).IsTrue();
        await Assert.That(parsed).IsNotNull();
        await Assert.That(error).IsNull();
        await Assert.That(tryBad).IsFalse();
        await Assert.That(bad).IsNull();
        await Assert.That(badError).IsNotNull();
        await Assert.That(converted).IsEqualTo("   \t\n\n\n\n");
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceParser.Convert(
                buffer.AsSpan(2, 8), null!, WhitespaceAlphabet.Raw));
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceParser.Convert(
                buffer.AsSpan(2, 8), WhitespaceAlphabet.Raw, null!));

        // Empty span is an empty program, like the empty string.
        await Assert.That(empty.Instructions).IsEmpty();

        // Comments inside the slice are ignored, and positions
        // (including line/column) are relative to the slice start,
        // not to the backing buffer.
        var padded = "zzzzcomment\nSSSTLLLL".ToCharArray();
        var fromPadded = WhitespaceParser.Parse(
            padded.AsSpan(4), WhitespaceAlphabet.Stl);
        await Assert.That(fromPadded.CanonicalSource).IsEqualTo("SSSTLLLL");
        await Assert.That(fromPadded.Instructions[0].Position.Offset)
            .IsEqualTo(8);
        await Assert.That(fromPadded.Instructions[0].Position.Line)
            .IsEqualTo(2);
        await Assert.That(fromPadded.Instructions[0].Position.Column)
            .IsEqualTo(1);

        // A parse error inside a slice reports slice-relative
        // positions in both forms.
        var badSliceOk = WhitespaceParser.TryParse(
            "zzSTT".AsSpan(2), out var badSlice, out var badSliceError,
            WhitespaceAlphabet.Stl);
        await Assert.That(badSliceOk).IsFalse();
        await Assert.That(badSlice).IsNull();
        await Assert.That(badSliceError!.Position.Offset).IsEqualTo(0);
        var thrown = Assert.Throws<WhitespaceParseException>(() =>
            WhitespaceParser.Parse(
                "zzSTT".AsSpan(2), WhitespaceAlphabet.Stl));
        await Assert.That(thrown.Position.Offset).IsEqualTo(0);

        // A multi-character custom token straddling the slice end
        // does not match, even though the backing buffer continues:
        // the slice is the whole source.
        var bracketed = WhitespaceAlphabet.Create("[S]", "[T]", "[L]");
        var straddled = WhitespaceParser.Convert(
            "[S][S][T".AsSpan(), bracketed, WhitespaceAlphabet.Stl);
        await Assert.That(straddled).IsEqualTo("SS");
        var whole = WhitespaceParser.Convert(
            "[S][S][T]".AsSpan(), bracketed, WhitespaceAlphabet.Stl);
        await Assert.That(whole).IsEqualTo("SST");

        // Empty span in the other two forms.
        var emptyTryOk = WhitespaceParser.TryParse(
            default(ReadOnlySpan<char>), out var emptyProgram,
            out var emptyError);
        await Assert.That(emptyTryOk).IsTrue();
        await Assert.That(emptyProgram!.Instructions).IsEmpty();
        await Assert.That(emptyError).IsNull();
        var emptyConverted = WhitespaceParser.Convert(
            default(ReadOnlySpan<char>),
            WhitespaceAlphabet.Stl, WhitespaceAlphabet.Raw);
        await Assert.That(emptyConverted).IsEqualTo(string.Empty);
    }

    [Test]
    public void Parse_NullArguments_Throw()
    {
        // The (string) casts are load-bearing: a bare null literal is
        // ambiguous between the string and ReadOnlySpan<char>
        // overloads and no longer compiles.
        Assert.Throws<ArgumentNullException>(() => WhitespaceParser.Parse((string)null!));
        Assert.Throws<ArgumentNullException>(() => WhitespaceParser.Format(null!));
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceParser.Convert((string)null!, WhitespaceAlphabet.Raw, WhitespaceAlphabet.Stl));
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceParser.Convert("S", null!, WhitespaceAlphabet.Stl));
        Assert.Throws<ArgumentNullException>(() =>
            WhitespaceParser.Convert("S", WhitespaceAlphabet.Raw, null!));
    }

    [Test]
    public async Task Alphabet_ValidationAndEquality()
    {
        Assert.Throws<ArgumentNullException>(() => WhitespaceAlphabet.Create(null!, "T", "L"));
        Assert.Throws<ArgumentNullException>(() => WhitespaceAlphabet.Create("S", null!, "L"));
        Assert.Throws<ArgumentNullException>(() => WhitespaceAlphabet.Create("S", "T", null!));
        Assert.Throws<ArgumentException>(() => WhitespaceAlphabet.Create("", "T", "L"));
        Assert.Throws<ArgumentException>(() => WhitespaceAlphabet.Create("S", "", "L"));
        Assert.Throws<ArgumentException>(() => WhitespaceAlphabet.Create("S", "T", ""));
        Assert.Throws<ArgumentException>(() => WhitespaceAlphabet.Create("S", "S", "L"));
        Assert.Throws<ArgumentException>(() => WhitespaceAlphabet.Create("S", "T", "S"));
        Assert.Throws<ArgumentException>(() => WhitespaceAlphabet.Create("S", "T", "T"));

        var custom = WhitespaceAlphabet.Create("S", "T", "L");
        await Assert.That(custom == WhitespaceAlphabet.Stl).IsTrue();
        await Assert.That(custom != WhitespaceAlphabet.Raw).IsTrue();
        await Assert.That(custom.Equals((object)WhitespaceAlphabet.Stl)).IsTrue();
        await Assert.That(custom!.Equals((WhitespaceAlphabet?)null)).IsFalse();
        await Assert.That(custom!.Equals((object?)null)).IsFalse();
        await Assert.That(custom!.GetHashCode()).IsEqualTo(WhitespaceAlphabet.Stl.GetHashCode());
        WhitespaceAlphabet? none = null;
        await Assert.That(none == null).IsTrue();
        await Assert.That(custom.ToString()).IsEqualTo("Space=S, Tab=T, Linefeed=L");
        await Assert.That(custom[WhitespaceToken.Space]).IsEqualTo("S");
        await Assert.That(custom[WhitespaceToken.Tab]).IsEqualTo("T");
        await Assert.That(custom[WhitespaceToken.Linefeed]).IsEqualTo("L");
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = custom[(WhitespaceToken)99]);

        await Assert.That(WhitespaceAlphabet.FromSyntax(WhitespaceSyntax.Raw))
            .IsSameReferenceAs(WhitespaceAlphabet.Raw);
        await Assert.That(WhitespaceAlphabet.FromSyntax(WhitespaceSyntax.Stl))
            .IsSameReferenceAs(WhitespaceAlphabet.Stl);
        await Assert.That(WhitespaceAlphabet.FromSyntax(WhitespaceSyntax.Symbols))
            .IsSameReferenceAs(WhitespaceAlphabet.Symbols);
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            WhitespaceAlphabet.FromSyntax((WhitespaceSyntax)99));
    }

    [Test]
    public async Task Label_Position_Instruction_Validation()
    {
        Assert.Throws<ArgumentNullException>(() => new WhitespaceLabel(null!));
        Assert.Throws<ArgumentException>(() => new WhitespaceLabel("02"));
        var label = new WhitespaceLabel("010");
        await Assert.That(label.Visible).IsEqualTo("STS");
        await Assert.That(label.ToString()).IsEqualTo("STS");
        await Assert.That(label == new WhitespaceLabel("010")).IsTrue();
        await Assert.That(label != new WhitespaceLabel("011")).IsTrue();
        await Assert.That(label.Equals((object)new WhitespaceLabel("010"))).IsTrue();
        await Assert.That(label!.Equals((WhitespaceLabel?)null)).IsFalse();
        await Assert.That(label!.GetHashCode()).IsEqualTo(new WhitespaceLabel("010").GetHashCode());
        WhitespaceLabel? none = null;
        await Assert.That(none == null).IsTrue();

        var position = new WhitespaceSourcePosition(3, 10, 2, 5);
        await Assert.That(position == new WhitespaceSourcePosition(3, 10, 2, 5)).IsTrue();
        await Assert.That(position != new WhitespaceSourcePosition(3, 10, 2, 6)).IsTrue();
        await Assert.That(position.Equals((object)new WhitespaceSourcePosition(3, 10, 2, 5))).IsTrue();
        await Assert.That(position.Equals("x")).IsFalse();
        await Assert.That(position.GetHashCode())
            .IsEqualTo(new WhitespaceSourcePosition(3, 10, 2, 5).GetHashCode());
        await Assert.That(position.ToString()).IsEqualTo("line 2, column 5 (offset 10, token 3)");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceInstruction((WhitespaceInstructionKind)99));
        Assert.Throws<ArgumentException>(() =>
            new WhitespaceInstruction(WhitespaceInstructionKind.Push));
        Assert.Throws<ArgumentException>(() =>
            new WhitespaceInstruction(WhitespaceInstructionKind.Add, 1));
        Assert.Throws<ArgumentException>(() =>
            new WhitespaceInstruction(WhitespaceInstructionKind.Mark));
        Assert.Throws<ArgumentException>(() =>
            new WhitespaceInstruction(WhitespaceInstructionKind.End, label: label));

        Assert.Throws<ArgumentNullException>(() => new WhitespaceProgram(null!));
        Assert.Throws<ArgumentException>(() =>
            new WhitespaceProgram([null!]));
        Assert.Throws<ArgumentException>(() => new WhitespaceProgram(
        [
            new(WhitespaceInstructionKind.Mark, label: label),
            new(WhitespaceInstructionKind.Mark, label: label),
        ]));
        Assert.Throws<ArgumentException>(() => new WhitespaceProgram(
        [
            new(WhitespaceInstructionKind.Jump, label: label),
        ]));
    }

    [Test]
    public async Task CommandNames_AreStableKebabCase()
    {
        var names = Enum.GetValues<WhitespaceInstructionKind>()
            .Select(kind => new WhitespaceInstruction(
                kind,
                kind is WhitespaceInstructionKind.Push or WhitespaceInstructionKind.Copy
                    or WhitespaceInstructionKind.Slide ? 0 : null,
                kind is WhitespaceInstructionKind.Mark or WhitespaceInstructionKind.Call
                    or WhitespaceInstructionKind.Jump or WhitespaceInstructionKind.JumpIfZero
                    or WhitespaceInstructionKind.JumpIfNegative
                    ? new WhitespaceLabel("") : null).CommandName)
            .ToArray();
        await Assert.That(names).IsEquivalentTo(
        [
            "push", "duplicate", "copy", "swap", "discard", "slide",
            "add", "subtract", "multiply", "divide", "modulo",
            "store", "retrieve", "mark", "call", "jump",
            "jump-if-zero", "jump-if-negative", "return", "end",
            "output-char", "output-number", "read-char", "read-number",
        ]);
    }

    [Test]
    public async Task Format_DefaultAlphabet_NegativeZeroAndEvenBitNumbers()
    {
        // Format without an alphabet uses the raw space/tab/linefeed
        // alphabet; negative, zero, and numbers with zero bits must
        // all encode canonically.
        var negative = ParseStl("SSTTL");
        await Assert.That(WhitespaceParser.Format(negative)).IsEqualTo("  \t\t\n");
        await Assert.That(negative.CanonicalSource).IsEqualTo("SSTTL");
        await Assert.That(ParseStl("SSSL").CanonicalSource).IsEqualTo("SSSL");
        await Assert.That(ParseStl("SSSTSL").Instructions[0].Number)
            .IsEqualTo((BigInteger)2);
        await Assert.That(ParseStl("SSSTSL").CanonicalSource).IsEqualTo("SSSTSL");
        await Assert.That(ParseStl("SSSTSTSL").Instructions[0].Number)
            .IsEqualTo((BigInteger)10);
        await Assert.That(ParseStl("SSSTSTSL").CanonicalSource).IsEqualTo("SSSTSTSL");
        await Assert.That(ParseStl("SSTTSTSL").Instructions[0].Number)
            .IsEqualTo((BigInteger)(-10));
        await Assert.That(ParseStl("SSTTSTSL").CanonicalSource).IsEqualTo("SSTTSTSL");
    }

    [Test]
    public async Task Format_LabelWithTabBits_RoundTrips()
    {
        // Label bits "01" (S then T) exercise both label bit values.
        var program = ParseStl("LSSSTLLSTSTLLLL");
        await Assert.That(program.Labels["01"]).IsEqualTo(0);
        await Assert.That(program.Instructions[1].TargetIndex).IsEqualTo(0);
        await Assert.That(program.Instructions[0].Label!.Visible).IsEqualTo("ST");
        await Assert.That(program.CanonicalSource).IsEqualTo("LSSSTLLSTSTLLLL");
    }

    [Test]
    public async Task Parse_DuplicateLabel_ReportsSecondMarkPosition()
    {
        // mark S, push 1, mark S again: the error points at the
        // second mark (offset/token 10), not the first.
        var ex = Assert.Throws<WhitespaceParseException>(() =>
            ParseStl("LSSSL" + "SSSTL" + "LSSSL"));
        await Assert.That(ex.Message).Contains("Duplicate label 'S'");
        await Assert.That(ex.Position.Offset).IsEqualTo(10);
        await Assert.That(ex.Position.TokenIndex).IsEqualTo(10);
        await Assert.That(ex.Position.Line).IsEqualTo(1);
        await Assert.That(ex.Position.Column).IsEqualTo(11);
    }

    [Test]
    public async Task Parse_UndefinedLabel_ReportsReferencingInstructionPosition()
    {
        // A defined reference and a non-label instruction come first;
        // the error must point at the jump to the undefined label T.
        var ex = Assert.Throws<WhitespaceParseException>(() =>
            ParseStl("LSSSL" + "LSLSL" + "SSSTL" + "LSLTL"));
        await Assert.That(ex.Message).Contains("Undefined label 'T'");
        await Assert.That(ex.Position.Offset).IsEqualTo(15);
        await Assert.That(ex.Position.TokenIndex).IsEqualTo(15);
        await Assert.That(ex.Position.Column).IsEqualTo(16);
    }

    [Test]
    public async Task Parse_DuplicateLabel_TakesPrecedenceOverUndefinedReference()
    {
        // Label collection runs before reference resolution, so a
        // duplicated mark is reported even when an earlier jump
        // references an undefined label.
        var ex = Assert.Throws<WhitespaceParseException>(() =>
            ParseStl("LSSSL" + "LSLTL" + "LSSSL"));
        await Assert.That(ex.Message).Contains("Duplicate label 'S'");
        await Assert.That(ex.Position.Offset).IsEqualTo(10);
    }

    [Test]
    [Arguments("TSLS", "Invalid arithmetic instruction.")]
    [Arguments("TSLT", "Invalid arithmetic instruction.")]
    [Arguments("TSLL", "Invalid arithmetic instruction.")]
    [Arguments("TLTL", "Invalid I/O instruction.")]
    [Arguments("TLLS", "Invalid I/O instruction.")]
    [Arguments("TLLT", "Invalid I/O instruction.")]
    [Arguments("TLLL", "Invalid I/O instruction.")]
    [Arguments("LLT", "Invalid flow-control instruction.")]
    public async Task Parse_InvalidInstructionCombinations(string source, string message)
    {
        var ex = Assert.Throws<WhitespaceParseException>(() => ParseStl(source));
        await Assert.That(ex.Message).Contains(message);
        await Assert.That(ex.Position.Offset).IsEqualTo(0);
    }

    [Test]
    public async Task Parse_ErrorPositions_AreExact()
    {
        // Truncation reports the last significant token.
        var truncated = Assert.Throws<WhitespaceParseException>(() =>
            WhitespaceParser.Parse("  "));
        await Assert.That(truncated.Message)
            .Contains("Unexpected end of source while reading a number sign.");
        await Assert.That(truncated.Position.Offset).IsEqualTo(1);
        await Assert.That(truncated.Position.Column).IsEqualTo(2);

        // A linefeed number sign reports the sign token itself.
        var sign = Assert.Throws<WhitespaceParseException>(() => ParseStl("SSLL"));
        await Assert.That(sign.Message).Contains("A number must start with Space");
        await Assert.That(sign.Position.Offset).IsEqualTo(2);
        await Assert.That(sign.Position.TokenIndex).IsEqualTo(2);
    }

    [Test]
    public async Task Parse_PositionsAfterCommentsAndNewlines()
    {
        // push 1 on line 1, then comment text and push 2 on line 2.
        var program = WhitespaceParser.Parse("   \t\nab   \t \n");
        var instruction = program.Instructions[1];
        await Assert.That(instruction.Number).IsEqualTo((BigInteger)2);
        await Assert.That(instruction.Position.Offset).IsEqualTo(7);
        await Assert.That(instruction.Position.Line).IsEqualTo(2);
        await Assert.That(instruction.Position.Column).IsEqualTo(3);
        await Assert.That(instruction.Position.TokenIndex).IsEqualTo(5);
    }

    [Test]
    public async Task Parse_CustomAlphabetTokenContainingNewline_AdvancesLine()
    {
        // The Space token itself contains a linefeed; positions of
        // later instructions must account for the embedded newline.
        var alphabet = WhitespaceAlphabet.Create(" \n", "\t", "\n");
        var program = WhitespaceParser.Parse(" \n \n \n\t\n\n\n\n", alphabet);
        await Assert.That(program.Instructions).Count().IsEqualTo(2);
        await Assert.That(program.Instructions[0].Number).IsEqualTo(BigInteger.One);
        await Assert.That(program.Instructions[1].Kind)
            .IsEqualTo(WhitespaceInstructionKind.End);
        await Assert.That(program.Instructions[1].Position.Line).IsEqualTo(5);
        await Assert.That(program.Instructions[1].Position.Column).IsEqualTo(1);
    }

    [Test]
    public void TryParse_NullSource_ThrowsInsteadOfReturningFalse()
        => Assert.Throws<ArgumentNullException>(() =>
            WhitespaceParser.TryParse((string)null!, out _, out _));

    [Test]
    public async Task EqualityOperators_NullAndFieldDifferences()
    {
        var position = new WhitespaceSourcePosition(3, 10, 2, 5);
        await Assert.That(position == new WhitespaceSourcePosition(4, 10, 2, 5)).IsFalse();
        await Assert.That(position == new WhitespaceSourcePosition(3, 11, 2, 5)).IsFalse();
        await Assert.That(position == new WhitespaceSourcePosition(3, 10, 3, 5)).IsFalse();
        await Assert.That(position == new WhitespaceSourcePosition(3, 10, 2, 6)).IsFalse();

        var label = new WhitespaceLabel("01");
        WhitespaceLabel? noLabel = null;
        await Assert.That(label == noLabel).IsFalse();
        await Assert.That(noLabel == label).IsFalse();
        await Assert.That(label != noLabel).IsTrue();
        await Assert.That(label.Equals((object)"01")).IsFalse();

        WhitespaceAlphabet? noAlphabet = null;
        await Assert.That(WhitespaceAlphabet.Stl == noAlphabet).IsFalse();
        await Assert.That(noAlphabet == WhitespaceAlphabet.Stl).IsFalse();
        await Assert.That(WhitespaceAlphabet.Stl != noAlphabet).IsTrue();
        await Assert.That(WhitespaceAlphabet.Stl.Equals((object)"STL")).IsFalse();
    }
}
