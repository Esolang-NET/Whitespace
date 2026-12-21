using Esolang.Whitespace.Interpreter.Mcp;
using System.Diagnostics.CodeAnalysis;

// Process entry point: only wires Ctrl+C to the stdio MCP server, which
// cannot run in-process without hijacking the test runner's stdin/stdout.
// The server loop itself is covered through WhitespaceMcpServer's internal
// RunAsync(ITransport, ...) overload over pipe transports (mirrors the
// Interpreter entry-point exclusion).
using var cancellationTokenSource = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellationTokenSource.Cancel();
};
return await WhitespaceMcpServer.RunAsync(cancellationTokenSource.Token);

// Carries [ExcludeFromCodeCoverage] onto the compiler-generated Program
// class that holds the top-level statements above; do not remove.
[ExcludeFromCodeCoverage]
static partial class Program
{
}
