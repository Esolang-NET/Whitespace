# Changelog

## 4.1.0-alpha.1 (unreleased)

Initial Whitespace implementation, aligned with the Esolang-NET
4.1.0 line (requires Esolang Abstractions 4.1.0-alpha.2):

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
