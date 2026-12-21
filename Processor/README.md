# Esolang.Whitespace.Processor

Whitespace (esolang) execution engine for the Whitespace esoteric
programming language — not a whitespace formatting tool.

Executes parsed programs as an `IAsyncEnumerable<IOEvent>` stream
with optional per-instruction step events, resource limits
(stack/heap/call-stack depth, integer size), bounded state
snapshots, complete resumable state, and opaque state tokens
(`WhitespaceStateToken`) whose embedded source is always canonical
STL notation. Floor division/modulo, uninitialized heap reads as 0,
read-char EOF stores NUL, and the call stack is heap-backed.
