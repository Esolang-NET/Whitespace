# Esolang.Whitespace

Whitespace (esolang) implementation for .NET: parser, processor,
Roslyn source generator, command-line interpreter, and MCP server
for the [Whitespace esoteric programming language](https://esolangs.org/wiki/Whitespace),
whose programs consist only of space, tab, and linefeed characters.

> This is **not** a whitespace formatting, trimming, or linting tool.
> It runs programs written in the Whitespace programming language.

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
| `dotnet-whitespace-mcp` | MCP server: `whitespace_run`, `whitespace_step` |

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

- **Raw**: `" "`, `"\t"`, `"\n"` — the language itself (`.ws` files).
- **Stl**: `"S"`, `"T"`, `"L"` — visible notation (generator default,
  canonical form embedded in state tokens).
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

## See also

- [The official Whitespace tutorial](https://jbanana.codeberg.page/whitespace/original/docs/tutorial.html)
  (mirror of the original Durham page, which no longer exists;
  the tutorial itself names the Haskell reference implementation,
  `VM.hs`, as the closest thing to a formal specification)
- [Whitespace on Esolangs wiki](https://esolangs.org/wiki/Whitespace)

## License

MIT. See [LICENSE](LICENSE).
