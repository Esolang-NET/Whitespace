# Changelog

All notable changes to this repository are documented in this file.

The format is based on Keep a Changelog.

## [Unreleased]

## [4.3.0] - 2026-12-25

### Added

- State JSON back to token: the CLI `state` subcommand gains
  `--from-json <file>` (`-` reads stdin), turning a state JSON
  document (as written by `state`, possibly edited) back into a
  state token on stdout, and `Esolang.Whitespace.Processor` gains
  the synchronous pair `WhitespaceStateJson.TryGetState` /
  `TrySetState` (JSON text or document record), reporting problems
  as a warning list (stable `WhitespaceStateJsonWarningCode` plus
  message) in the second `out` parameter — empty on success.
  Documents are validated structurally (format version and
  language tag, canonical S/T/L `sr`, canonical decimal strings,
  unique heap addresses, program-bound `pc`/`cs`/`li`, no unknown
  or duplicate keys), issued as embedded-source tokens, and
  confirmed by decoding the issued token again. A hash-only
  document (`sh` without `sr`) and a completed state (`x.pc` at
  the end of the program) are refused. There is no `--force`
  flag: Whitespace has no fingerprint state that a reverse
  conversion would have to drop or restore. The MCP server gains
  no reverse tool; `whitespace_state` stays read-only inspection.

## [4.2.0] - 2026-12-23

### Changed

- Version set to `4.2.0`, aligned with the shared Abstractions
  4.2.0 release. The `Esolang.Generator.Abstractions`,
  `Esolang.Interpreter.Abstractions`, and
  `Esolang.Processor.Abstractions` dependencies are updated to
  `4.2.0` (a version-alignment release with no functional
  changes since 4.1.2).

### Added

- `Esolang.Whitespace.Parser`: `ReadOnlySpan<char>` overloads of
  `WhitespaceParser.Parse`, `TryParse`, and `Convert`, so a slice of
  a larger buffer parses or converts without first copying it into a
  new string; positions are relative to the slice. The
  netstandard2.0 build now references `System.Memory` 4.6.3 for the
  span types (in-box on netstandard2.1 and later, so only the
  netstandard2.0 dependency group gains it). One source-level
  caveat: a bare `null` literal (or an untyped `default`) is now
  ambiguous between the `string` and `ReadOnlySpan<char>`
  overloads and no longer compiles; cast it, as in
  `Parse((string)null)`; a method-group conversion such as
  `var f = WhitespaceParser.Parse;` likewise no longer infers a
  delegate type. Passing a `string` variable is unaffected, and
  `char[]` / `Span<char>` arguments are newly accepted (a null
  `char[]` binds to the span overload and reads as empty source,
  unlike a null `string`, which throws).

- `Esolang.Whitespace.Generator`: the `WhitespaceProgram` item's
  standard `Link` metadata is now honored as the logical path
  `SourcePath` is matched against when `WhitespaceLogicalPath` is
  not set. The build targets also register the `.ws` items as IDE
  up-to-date-check inputs, register the intermediate copies for
  `Clean`, overwrite read-only intermediate copies, and create each
  destination directory explicitly.

- Read-only state token JSON: the CLI gains a `state` subcommand
  (`dotnet-whitespace state <stateToken>`) and the MCP server a
  `whitespace_state` tool, both decoding a state token into a
  compact JSON document without executing anything. Keys are short
  (`v`/`lg`/`sr`/`sh`/`st`/`ic`/`cl`/`x`, with `pc`/`s`/`h`/`cs`/`li`
  inside `x`; `lg` is 4 for Whitespace) and null, false, zero, and
  empty collections are omitted, so an absent key reads as that
  default. Stack and heap integers are decimal strings. The
  embedded source (`sr`) is always canonical visible S/T/L whatever
  alphabet the program was written in, so no syntax/alphabet field
  is carried and decoding needs no alphabet selection; the CLI
  `--syntax`/`--alphabet-*` options and the MCP `format`/`alphabet`
  arguments only describe an optional source supplied for
  verification, which is checked by canonical form and not echoed.
  A hash-only token decodes without a supplied source, reporting
  the hex source hash (`sh`). The JSON form is inspection output
  only and cannot be turned back into a token. The MCP result's
  `status` is `completed` on success (`invalid_request` for a
  malformed token, `parse_error` for an unparsable verification
  source), matching the other Esolang-NET languages.

- `Esolang.Whitespace.Generator`: a `string?` input parameter is
  now accepted, matching the Piet generator. A `null` argument
  reads as empty input. A `string?` combined with a `string` input
  or with another `string?` reports WS0004, and combined with a
  `TextReader`/`PipeReader` input reports WS0005, as for the other
  duplicate-input shapes.

### Fixed

- `Esolang.Whitespace.Generator`: the error stub for a
  `ref readonly` parameter now repeats the `ref readonly` modifier
  in the generated declaration, so the stub matches the defining
  partial declaration instead of adding signature-mismatch errors
  next to the WS0005 diagnostic.

## [4.1.2] - 2026-12-22

### Changed

- Version set to `4.1.2`, aligned with the shared Abstractions
  4.1.2 release. The `Esolang.Generator.Abstractions`,
  `Esolang.Interpreter.Abstractions`, and
  `Esolang.Processor.Abstractions` dependencies are updated to
  `4.1.2`, which escapes keyword names in binder expressions and
  fixes logger auto-detection accessibility.

### Added

- `.mcpb` MCP bundles: each GitHub Release now also ships
  `dotnet-whitespace-mcp-v<version>-<rid>.mcpb` for win-x64,
  linux-x64, osx-x64, and osx-arm64, wrapping the standalone Native
  AOT MCP executable for MCP clients that install servers from
  bundles. The MCP Registry entry published after NuGet promotion
  lists the bundles (`registryType: "mcpb"`, with the release asset
  URL and SHA-256) alongside the NuGet package; platforms without a
  bundle keep using `dnx dotnet-whitespace-mcp`. The bundles are
  unsigned and carry GitHub build-provenance attestations like the
  other release assets.

### Fixed

- `Esolang.Whitespace.Generator`: keyword-named methods, parameters, and containing types (for example `partial class @class` with `partial string @event(string @class)`) now compile in both the success path and the throwing error stub; the generated declaration escapes keyword and contextual-keyword identifiers instead of emitting the bare keyword. Generated local and label names no longer collide with user names in scope: when a parameter, a method type parameter, or a containing-type member already uses a generated name (for example a `string __wsStack` input parameter or a `<__wsHeap>` type parameter), every generated local and label is prefixed until it is unique, instead of failing with CS0136/CS0412 or shadowing the member. The `[EnumeratorCancellation]` placement for `IAsyncEnumerable<byte>` methods now matches the shared binder's cancellation-token name in both its raw and escaped (`@event`) forms, so a keyword-named token keeps the attribute when Abstractions starts returning escaped names; token references in the generated body are likewise escaped at emission, which is idempotent for the escaped form.

## [4.1.1] - 2026-12-21

### Fixed

- `dotnet-whitespace` / `dotnet-whitespace-mcp`: symbol packages
  (`.snupkg`) are now produced for the portable `any` tool packages,
  matching the other Esolang-NET languages. The projects previously
  set `IncludeSymbols` to `false` unconditionally, so no symbols
  were published for either tool; only the RID-less pointer package
  (which has no implementation files) still packs without symbols.

- CI: the coverage job now adds the GitHub Packages NuGet
  source like the other jobs, so it can restore a
  just-released Abstractions version before NuGet.org
  promotion.

### Changed

- Version set to `4.1.1`. The `Esolang.Generator.Abstractions`,
  `Esolang.Interpreter.Abstractions`, and
  `Esolang.Processor.Abstractions` dependencies are updated to
  `4.1.1` (which includes the binder logger auto-detection fix).
- Package icon updated.

## [4.1.0] - 2026-12-21

### Added

Initial Whitespace implementation, aligned with the Esolang-NET
4.1.0 line (requires Esolang Abstractions 4.1.0):

- `Esolang.Whitespace.Parser`: Whitespace 0.3 parser/formatter,
  Raw/Stl/Symbols alphabets plus custom multi-character alphabets
  (longest-match tokenization), `BigInteger` operands, resolved
  labels, source positions.
- `Esolang.Whitespace.Processor`: execution engine with step
  events, resource limits, resumable state, and state tokens
  (`StateTokenLanguage.Whitespace`, canonical STL source embedded;
  issued and decoded through the Abstractions span codec forms).
- `Esolang.Whitespace.Generator`: goto-flat source generation,
  `WhitespaceDefaultsAttribute` common configuration
  (method > type > assembly > Stl), AdditionalFiles `.ws` support.
- `dotnet-whitespace`: CLI with file/source execution, alphabet
  selection, `step` subcommand, and alphabet conversion.
- `dotnet-whitespace-mcp`: MCP server with `whitespace_run` and
  `whitespace_step`, custom-alphabet arguments, and the same
  limits as the other Esolang-NET MCP servers.

### Changed

- README: added a "See also" section linking the official
  Whitespace tutorial (mirror) and the Esolangs wiki page, and
  linked the reference implementation from the Semantics section,
  matching the sibling language repositories.

[Unreleased]: https://github.com/Esolang-NET/Whitespace/compare/v4.2.0...HEAD
[4.2.0]: https://github.com/Esolang-NET/Whitespace/compare/v4.1.2...v4.2.0
[4.1.2]: https://github.com/Esolang-NET/Whitespace/compare/v4.1.1...v4.1.2
[4.1.1]: https://github.com/Esolang-NET/Whitespace/compare/v4.1.0...v4.1.1
[4.1.0]: https://github.com/Esolang-NET/Whitespace/tree/v4.1.0
