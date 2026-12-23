# Esolang.Whitespace

Whitespace (esolang) implementation for .NET: parser, processor,
Roslyn source generator, command-line interpreter, and MCP server
for the [Whitespace esoteric programming language](https://esolangs.org/wiki/Whitespace),
whose programs consist only of space, tab, and linefeed characters.

> This is **not** a whitespace formatting, trimming, or linting tool.
> It runs programs written in the Whitespace programming language.

> **Version note:** This README describes **4.2.0**.

Part of [Esolang-NET](https://github.com/Esolang-NET), alongside
Brainfuck, Piet, and Funge implementations sharing the same
architecture: Parser / Processor / Generator / CLI / MCP, step
execution, and resumable state tokens.

## Packages

| Package | Contents |
| --- | --- |
| `Esolang.Whitespace.Parser` | Whitespace 0.3 parser/formatter with visible-notation alphabets |
| `Esolang.Whitespace.Processor` | Execution engine with step events and state tokens |
| `Esolang.Whitespace.Generator` | Roslyn source generator (goto-flat C# methods) |
| `dotnet-whitespace` | Command-line interpreter (dotnet tool) |
| `dotnet-whitespace-mcp` | MCP server: `whitespace_run`, `whitespace_step`, `whitespace_state` |

## MCP bundles (.mcpb)

Each GitHub Release also ships MCP bundles
(`dotnet-whitespace-mcp-v<version>-<rid>.mcpb`) for win-x64,
linux-x64, osx-x64, and osx-arm64, for MCP clients that install
servers from `.mcpb` bundles. A bundle wraps the same standalone
Native AOT executable as the release assets. On a platform without a
bundle, run the same server with `dnx dotnet-whitespace-mcp`
(requires the .NET SDK) or install the `dotnet-whitespace-mcp`
dotnet tool instead. The MCP Registry entry lists both the NuGet
package and the bundles. The bundles (and the executables inside
them) are unsigned; each release asset carries a GitHub
build-provenance attestation instead.

## Alphabets

A program's identity is its token sequence, not its spelling.
Source can be written in any alphabet — three tokens standing for
Space, Tab, and Linefeed — and is normalized at the parse boundary:

- **Raw**: `" "`, `"\t"`, `"\n"` — the language itself. This is the
  default for `.ws` files in the generator and for the Parser, CLI,
  and MCP surfaces when no alphabet is selected.
- **Stl**: `"S"`, `"T"`, `"L"` — visible notation. This is the
  generator default for inline source only (not for `.ws` files),
  and the canonical form embedded in state tokens.
- **Symbols**: `␣`, `⇥`, `⏎` (U+2423, U+21E5, U+23CE).
- **Custom**: any three distinct non-empty strings, including
  multi-character tokens such as `[S]` / `[T]` / `[L]`;
  tokenization uses longest match. Characters that do not start a
  token are comments.

Because state tokens embed the canonical STL form, tokens are
interchangeable between the CLI and the MCP server and between
alphabets.

## Semantics

Whitespace 0.3 (24 instructions, including `copy` and `slide`).
Numbers and heap addresses/values are arbitrary precision
(`BigInteger`). Division and modulo round toward negative infinity
(floor), matching the
[reference implementation](https://jbanana.codeberg.page/whitespace/original/docs/tutorial.html)
(the Haskell `VM.hs` the official tutorial points to as the
closest thing to a formal specification). Reading an
uninitialized heap address yields 0. Reading a character at end of
input stores NUL (Brainfuck-style EOF); reading a number at end of
input stores 0. Outputting a character outside the Unicode range is
a runtime error. One step is one instruction, including `mark` and
`end`; reaching `end` exactly completes, an empty program completes
in zero steps, and falling off the end without `end` is normal
completion. Stack underflow, invalid `copy`/`slide`, division or
modulo by zero, and `return` with an empty call stack are runtime
errors. The call stack lives on the heap, so recursion depth is not
limited by the C# stack.

## State token JSON

A state token can be decoded without executing anything: the CLI
`state` subcommand (`dotnet-whitespace state <stateToken>`) writes the
token's contents as compact JSON, and the MCP `whitespace_state` tool
returns the same document in its result's `state` field. Keys are short
and defaults are omitted to keep the document small:

| Key | Meaning |
| --- | --- |
| `v` | format version (1) |
| `lg` | language tag (4 = Whitespace) |
| `sr` | embedded source, always canonical visible S/T/L |
| `sh` | hex source hash (hash-only token, instead of `sr`) |
| `st` | cumulative completed steps |
| `ic` | cumulative input characters consumed |
| `cl` | input declared complete (`true` only) |
| `x` | machine state (below) |
| `x.pc` | next instruction index |
| `x.s` | data stack, decimal strings, bottom first |
| `x.h` | heap `[address, value]` decimal-string pairs, address ascending |
| `x.cs` | call stack return addresses, bottom first |
| `x.li` | last completed instruction index |

Null, `false`, zero, and empty collections are omitted, so an absent key
reads as that default (`x.li` absent means none is recorded; `x.li: 0`
is written when present). Stack and heap integers are decimal strings
(arbitrary precision). There is no syntax/alphabet field: the embedded
source is always canonical S/T/L whatever alphabet the program was written
in, so decoding never needs an alphabet. An optional source supplied for
verification (CLI path/`--source` with `--syntax`/`--alphabet-*`, MCP
`source` with `format`/`alphabet`) is checked by canonical form in any
alphabet and is not echoed — a hash-only token still reports `sh`, not
`sr`. A hash-only token also decodes without any supplied source.

The reverse direction exists on the CLI and in the Processor library
(`WhitespaceStateJson.TrySetState`, counterpart of `TryGetState`):
`dotnet-whitespace state --from-json <file>` (`-` reads stdin) turns a
state JSON document — as written by `state`, possibly edited — back into
a state token on stdout. The document is validated structurally (format
version and language tag, canonical S/T/L `sr`, canonical decimal
strings, unique heap addresses, program-bound `pc`/`cs`/`li`, no
unknown or duplicate keys), issued, and decoded again to confirm the
token carries exactly the validated state. Two forms are refused, with
the reason on stderr: a hash-only document (`sh` without `sr`, since the
source itself is not in the document) and a completed state (`x.pc` at
the end of the program, since there is nothing left to resume). There
is no `--force` flag: Whitespace has no fingerprint state that a
reverse conversion would have to drop or restore, so nothing needs
forcing. The MCP server has no reverse tool; `whitespace_state` stays
read-only inspection.

## See also

- [The official Whitespace tutorial](https://jbanana.codeberg.page/whitespace/original/docs/tutorial.html)
  (mirror of the original Durham page, which no longer exists;
  the tutorial itself names the Haskell reference implementation,
  `VM.hs`, as the closest thing to a formal specification)
- [Whitespace on Esolangs wiki](https://esolangs.org/wiki/Whitespace)

## License

MIT. See [LICENSE](LICENSE).
