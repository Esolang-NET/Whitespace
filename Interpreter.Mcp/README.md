# dotnet-whitespace-mcp

Model Context Protocol (MCP) server for Whitespace programs, served over
stdio. It runs and steps Whitespace (raw space/tab/linefeed, visible S/T/L
or symbol notation, or a custom alphabet) with bounded execution and
resumable state tokens shared with the `dotnet-whitespace` CLI.

<!-- mcp-name: io.github.Esolang-NET/whitespace-mcp -->

## Install

```bash
dotnet tool install -g dotnet-whitespace-mcp
```

MCP clients that install servers from `.mcpb` bundles can use the
per-platform bundles (`dotnet-whitespace-mcp-v<version>-<rid>.mcpb`
for win-x64, linux-x64, osx-x64, and osx-arm64) attached to each
GitHub Release. The bundles (and the executables inside them) are
unsigned; each release asset carries a GitHub build-provenance
attestation instead. On a platform without a bundle, use `dnx`
below.

Or run it without installing, via `dnx`:

```bash
dnx dotnet-whitespace-mcp --yes
```

## Usage

The executable is an MCP server: it speaks JSON-RPC on stdin/stdout and
takes no arguments. Point your MCP client at it, for example:

```json
{
  "servers": {
    "whitespace": {
      "type": "stdio",
      "command": "dnx",
      "args": ["dotnet-whitespace-mcp", "--yes"]
    }
  }
}
```

## Tools

| Tool | Description |
| --- | --- |
| `whitespace_run` | Run a Whitespace program (from source or a state token) and return its output. |
| `whitespace_step` | Execute a Whitespace program up to a step count (re-execution or state-token resume) and return the machine state. |
| `whitespace_state` | Decode a state token into its compact JSON contents without executing. |

The tools take `source` plus an alphabet selection: `format` is `"raw"`
(default, space/tab/linefeed), `"stl"` (visible S/T/L), `"symbols"` (visible
␣/⇥/⏎), or `"custom"` together with an `alphabet` object
`{space, tab, linefeed}` of custom token strings (the object may also be
passed with `format` omitted). Tokens must be non-empty and pairwise
distinct; multi-character tokens are allowed (longest match wins), and
characters that do not start a token are comments.

An alphabet is only an encoding, not program identity: state tokens embed
canonical S/T/L source, so a token issued from any alphabet resumes with no
format/alphabet argument, and a source supplied when resuming may use any
alphabet whose canonical form matches the token. Tokens are interchangeable
with the `dotnet-whitespace` CLI (`step` subcommand and root `--state`).

`whitespace_run` executes to completion or to a limit: input is supplied up
front and always declared complete (read-char past the end stores NUL,
read-number past the end stores zero), there is no interactive I/O, and the
server keeps no session — resumption state travels in the opaque state
token. Character input consumes one character (one UTF-16 code unit);
number input consumes one newline-terminated decimal line (arbitrary
precision). Character output is the Unicode character for the popped value;
number output is decimal digits followed by a newline.

`whitespace_step` either re-executes statelessly from the start up to a
total `steps` count (pass the full input each time), or resumes
incrementally from a `state` token for `advanceSteps` more steps (pass only
the input beyond the previous `inputConsumed`). Exhausting the input stops
with `waiting_input` unless `inputClosed` declares it complete. The result
state carries the program counter, next/last instruction, and the stack,
heap, and call stack (decimal strings, truncated to 256 entries each).

`whitespace_state` decodes a `state` token without executing and returns
the token's contents as a compact JSON document in the result's `state`
field (the same document the CLI `state` subcommand writes). Keys are
short and null/`false`/zero/empty collections are omitted, so an absent key
reads as that default: `v` format version, `lg` language tag (4 =
Whitespace), `sr` embedded source or `sh` hex source hash (hash-only
token), `st` cumulative steps, `ic` input consumed, `cl` input closed, and
`x` machine state (`pc` next instruction index, `s` data stack as decimal
strings bottom first, `h` heap `[address, value]` decimal-string pairs,
`cs` call stack return addresses, `li` last completed instruction index;
`li` absent means none is recorded, and `li: 0` is written when present).
The embedded source is always canonical S/T/L whatever alphabet the
program was written in, so the document carries no syntax/alphabet field
and decoding needs no `format` argument; `format`/`alphabet` only describe
the optional `source` argument, which is verified against the token by
canonical form and never echoed (a hash-only token still reports `sh`).
A hash-only token decodes without `source`. This tool is read-only
inspection: the MCP server has no reverse tool. (The CLI
`state --from-json` and the Processor library's
`WhitespaceStateJson.TrySetState` can turn a document that embeds `sr`
and is not a completed state back into a token; hash-only documents
and completed states are refused there.) Statuses: `completed`,
`invalid_request`, `parse_error` (unparsable supplied `source`).

One step is one instruction, including mark and end. `steps` and
`inputConsumed` are cumulative across resumes; output is the full output
from the start, or only the current call's increment when resuming.
Continuable results carry a fresh `stateToken`; check the `status` field
for the outcome — outcomes including `invalid_request` do not set the MCP
`isError` flag.

## Limits

| Argument | Default | Cap |
| --- | --- | --- |
| `source` | — | 1,000,000 characters |
| `input` | — | 65,536 characters |
| `maxSteps` | 10,000,000 | 100,000,000 |
| `steps` / `advanceSteps` | 1,000 | 100,000,000 |
| `timeoutMs` | 5,000 | 30,000 |
| `maxOutputBytes` | 65,536 | 1,048,576 |
| `state` | — | 1,000,000 characters |
| alphabet tokens | — | 1,024 characters each |

Execution additionally enforces resource limits of 1,000,000 stack values,
heap entries, and call-stack depth, and 65,536-byte integers; exceeding one
is a `runtime_error` at the offending instruction.

## See also

- [Esolang.Whitespace](https://github.com/Esolang-NET/Whitespace) — parser, processor, source generator, and the `dotnet-whitespace` CLI.
