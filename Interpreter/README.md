# dotnet-whitespace

Command-line interpreter for the Whitespace esoteric programming language
(space, tab, and linefeed only), with visible-notation and custom alphabets,
step execution, and resumable state tokens shared with the
`dotnet-whitespace-mcp` MCP server.

## Install

```bash
dotnet tool install -g dotnet-whitespace
```

Or run it without installing, via `dnx`:

```bash
dnx dotnet-whitespace --yes -- program.ws
```

## Usage

Run a raw `.ws` file (space/tab/linefeed), connected to the terminal:

```bash
dotnet-whitespace program.ws
```

Inline source, in visible S/T/L notation (`--syntax stl`), visible symbols
(`--syntax symbols`, ␣/⇥/⏎), or a custom alphabet of three token strings:

```bash
dotnet-whitespace --syntax stl --source SSSTSSSSSTLTLSSLLL
dotnet-whitespace --alphabet-space a --alphabet-tab b --alphabet-linefeed c --source aaabaaaaabcbcaaccc
```

Characters that do not start an alphabet token are comments. An alphabet is
only an encoding at the parse boundary, not part of a program's identity:
state tokens embed canonical S/T/L source, so they resume in any form
without repeating the alphabet, and a source supplied alongside `--state`
may use any alphabet whose canonical form matches.

### Bounded form and resuming

Specifying `--state`, `--max-steps`, `--input`, `--json`, `--timeout-ms`, or
`--max-output-bytes` switches the root command to the bounded form: input is
supplied up front and declared complete (read-char past the end stores NUL,
read-number past the end stores zero), program output goes to stdout, and
the status and state token are reported on stderr — or as the MCP
`whitespace_run` JSON shape on stdout with `--json`.

```bash
dotnet-whitespace program.ws --max-steps 1000 --json
dotnet-whitespace --state <stateToken> --max-steps 100000
```

`--input TEXT` supplies input text (`--input -` reads stdin in full). When
resuming, pass only the input beyond the previous result's `inputConsumed`,
re-supplying any unconsumed remainder; appending input to a token issued
with the input closed is an error. Exit codes: 0 completed/step_limit/
output_limit, 124 timeout, 1 error.

### step

Execute up to a step count and show the machine state (program counter,
stack, heap, call stack), or resume incrementally from a state token:

```bash
dotnet-whitespace step program.ws --steps 100
dotnet-whitespace step --state <stateToken> --advance-steps 100 --json
```

One step is one instruction, including mark and end. Input is supplied in
full with `--input`; exhausting it stops with `waiting_input` (exit code 3)
unless `--input-closed` declares it complete. `--json` prints the MCP
`whitespace_step` result shape, including the `stateToken` to resume from.
Exit codes: 0 completed/paused/output_limit, 3 waiting_input, 124 timeout,
1 error.

### state

Decode a state token and write its contents as compact JSON (read-only
inspection; the JSON cannot be turned back into a token):

```bash
dotnet-whitespace state <stateToken>
dotnet-whitespace state <stateToken> program.ws
dotnet-whitespace --syntax stl state <stateToken> --source SSSTLLLL
```

Keys are short and null/`false`/zero/empty collections are omitted, so an absent
key reads as that default: `v` format version, `lg` language tag (4 =
Whitespace), `sr` embedded source or `sh` hex source hash (hash-only
token), `st` cumulative steps, `ic` input consumed, `cl` input closed, and
`x` machine state (`pc` next instruction index, `s` data stack as decimal
strings bottom first, `h` heap `[address, value]` decimal-string pairs,
`cs` call stack return addresses, `li` last completed instruction index;
`li` absent means none is recorded, and `li: 0` is written when present).
The embedded source is always canonical S/T/L whatever alphabet the
program was written in, so no syntax/alphabet field is carried and decoding
needs no alphabet; `--syntax`/`--alphabet-*` only describe an optional
verification source (path or `--source`), which must match the token by
canonical form and is not echoed. A hash-only token decodes without a
source, showing `sh`. Exit codes: 0 decoded, 1 error.

### convert

Convert between alphabets at the token level (comments are dropped; the
program is not required to be valid). The destination defaults to visible
S/T/L from raw, and to raw from anything else:

```bash
dotnet-whitespace convert program.ws                 # raw -> S/T/L on stdout
dotnet-whitespace convert --syntax stl visible.txt --output program.ws
dotnet-whitespace convert program.ws --to-syntax symbols
dotnet-whitespace convert program.ws --to-alphabet-space a --to-alphabet-tab b --to-alphabet-linefeed c
```

The converted text is written exactly, without a trailing newline.

## See also

- `dotnet-whitespace-mcp`: the MCP server exposing `whitespace_run`,
  `whitespace_step`, and `whitespace_state` with the same semantics and
  interchangeable state tokens.
