# Esolang.Whitespace.Processor

Whitespace (esolang) execution engine for the Whitespace esoteric
programming language — not a whitespace formatting tool.

Executes parsed programs as an `IAsyncEnumerable<IOEvent>` stream
with optional per-instruction step events, resource limits
(stack/heap/call-stack depth, integer size), bounded state
snapshots, complete resumable state, and opaque state tokens
(`WhitespaceStateToken`) whose embedded source is always canonical
STL notation. `WhitespaceStateJson.TryGetState` decodes a token into
its compact JSON document form and `TrySetState` turns a document
(JSON text or record) back into a token, validating it structurally
and confirming the issued token by decoding it again; both are
synchronous and report problems as a warning list (stable code plus
message) in the second `out` parameter — empty on success, since
Whitespace has no fingerprint state a conversion would drop.
Hash-only documents (`sh` without `sr`) and completed states are
refused. Floor division/modulo, uninitialized heap reads as 0,
read-char EOF stores NUL, and the call stack is heap-backed.
