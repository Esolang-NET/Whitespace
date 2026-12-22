# Esolang.Whitespace.Generator

Whitespace (esolang) Roslyn source generator for the Whitespace
esoteric programming language — not a whitespace formatting tool.

Generates goto-flat C# methods with an explicit heap call stack
from Whitespace source supplied by attribute (Stl by default, Raw /
Symbols by enum, or a custom three-string alphabet) or from
AdditionalFiles `.ws` programs (Raw by default). Common settings
come from `WhitespaceDefaultsAttribute` on the assembly, type, or
method (method > type > assembly > Stl). Generated code has no
step/state-token support; `ILogger` tracing matches the other
Esolang-NET generators.

## Install

```bash
dotnet add package Esolang.Whitespace.Generator
```

## Usage

Use `GenerateWhitespaceMethodAttribute` on a `partial` method. Inline
source is visible S/T/L notation by default (push 65, output-char, end
prints `A`):

```cs
using Esolang.Whitespace;

Console.WriteLine(Program.PrintA());

static partial class Program
{
    [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
    public static partial string PrintA();
}
```

Or generate from a `.ws` file (raw space/tab/linefeed by default).
Add the file as a `WhitespaceProgram` item and name it with
`SourcePath`:

```xml
<ItemGroup>
  <WhitespaceProgram Include="samples\hello-world.ws" />
</ItemGroup>
```

```cs
[GenerateWhitespaceMethod(SourcePath = "samples/hello-world.ws")]
public static partial string HelloWorld();
```

`SourcePath` is matched against the item's logical path: the
`WhitespaceLogicalPath` metadata when set, otherwise the standard
`Link` metadata, otherwise the project-relative path.

## Alphabets

The three tokens standing for Space/Tab/Linefeed are configurable per
method, per containing type, or per assembly. Resolution order is
method, then containing type (innermost to outermost), then assembly,
then the built-in default (Stl for inline source, Raw for `.ws`
files). Each scope is self-contained; custom tokens are never composed
across scopes, and specifying both forms in one scope is an error
(WS0017) rather than a silent choice.

```cs
using Esolang.Whitespace;

// Predefined alphabets: Raw (space/tab/linefeed), Stl (S/T/L),
// Symbols (U+2423/U+21E5/U+23CE).
[GenerateWhitespaceMethod("␣␣␣⇥␣␣␣␣␣⇥⏎⇥⏎␣␣⏎⏎⏎", Syntax = WhitespaceSyntax.Symbols)]
public static partial string PrintA();

// Custom alphabet: three string tokens, multi-character allowed,
// longest match wins; tokens must be non-empty and pairwise distinct.
[GenerateWhitespaceMethod("[S][S][S][T][S][S][S][S][S][T][L][T][L][S][S][L][L][L]",
    Space = "[S]", Tab = "[T]", Linefeed = "[L]")]
public static partial string PrintACustom();

// Shared defaults for a type (or the whole assembly):
[WhitespaceDefaults(Space = "0", Tab = "1", Linefeed = "/")]
partial class Programs
{
    [GenerateWhitespaceMethod("0001000001/1/00///")]
    public static partial string PrintA();
}
```

## Supported method signatures

The same shapes as the other Esolang-NET generators:

- Returns: `void`, `int` (exit code 0), `string`/`string?`,
  `Task`/`Task<int>`/`Task<string>`/`Task<string?>`, the `ValueTask`
  forms, `IEnumerable<byte>` and `IAsyncEnumerable<byte>` (UTF-8
  output bytes). String-like returns collect the output text; an
  empty output is `""`, including for nullable returns.
- Input parameter (at most one): `string`, `string?`,
  `System.IO.TextReader`, or `System.IO.Pipelines.PipeReader`
  (UTF-8). Read-char at end of input stores NUL; read-number at
  end of input stores 0.
- Output parameter (at most one, not combined with an
  output-collecting return): `System.IO.TextWriter` or
  `System.IO.Pipelines.PipeWriter` (UTF-8). Output is flushed after
  every output instruction; the writer/pipe itself is not completed
  or disposed.
- `System.Threading.CancellationToken`: checked before every
  instruction.
- `Microsoft.Extensions.Logging.ILogger`/`ILogger<T>` parameter (or a
  logger field / primary-constructor parameter on the containing
  type): every instruction is logged at Trace level before it
  executes.

Nullable reader/writer parameters are treated as
`TextReader.Null`/`TextWriter.Null` (input reads as EOF, output is
discarded), and a `null` `string?` input reads as empty input.

## Generated code

Each method body is goto-flat: one label per instruction, an explicit
`Dictionary<BigInteger, BigInteger>` heap, and an explicit call stack
of return instruction indices dispatched with if/goto at each return
instruction. Subroutines are not generated as local methods and calls
are not tail-call optimized. Semantics match the Processor: 24
instructions, `BigInteger` stack/heap, floor division/modulo,
uninitialized heap reads as 0, output-char outside the Unicode range
is an error, falling off the end completes normally, and return with
an empty call stack, stack underflow, invalid copy/slide, and
division/modulo by zero throw `InvalidOperationException`. There is
no step/state-token support in generated code. Generated code
requires C# 9.0 or later (WS0010 warns below that).

Diagnostics use the `WS` prefix; see `Rules/WS*.md` in the package
for each rule.
