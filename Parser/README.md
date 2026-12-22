# Esolang.Whitespace.Parser

Whitespace (esolang) parser for the Whitespace esoteric programming
language (space, tab, and linefeed only) — not a whitespace
formatting tool.

Parses Whitespace 0.3 programs into an immutable instruction list
with resolved labels, `BigInteger` operands, and source positions.
Source may use the Raw, Stl (`S`/`T`/`L`), or Symbols
(`␣`/`⇥`/`⏎`) alphabets, or a custom `WhitespaceAlphabet` of three
distinct non-empty strings (multi-character tokens allowed,
longest-match tokenization). Non-token characters are comments.
`WhitespaceParser.Format` and `Convert` write programs back in any
alphabet; the canonical form is STL. `Parse`, `TryParse`, and
`Convert` also accept `ReadOnlySpan<char>` source, so a slice of a
larger buffer parses without copying it into a new string first
(positions are relative to the slice). Note that a bare `null`
literal (or an untyped `default`) is ambiguous between the
`string` and `ReadOnlySpan<char>` overloads; cast it, as in
`(string)null`. A method-group conversion such as
`var f = WhitespaceParser.Parse;` likewise no longer infers a
delegate type.
