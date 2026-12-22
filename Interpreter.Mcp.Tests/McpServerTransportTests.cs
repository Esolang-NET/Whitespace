using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Server;

namespace Esolang.Whitespace.Interpreter.Mcp.Tests;

/// <summary>
/// The MCP server loop over pipe transports: initialize, tools/list,
/// and tools/call for all tools, exactly as a client drives the
/// stdio server (whose entry point itself cannot run in-process).
/// </summary>
public sealed class McpServerTransportTests
{
    [Test]
    public async Task CreateOptions_RegistersAllTools()
    {
        var options = WhitespaceMcpServer.CreateOptions();
        await Assert.That(options.ServerInfo!.Name)
            .IsEqualTo("dotnet-whitespace-mcp");
        await Assert.That(options.ServerInfo.Version).IsNotNull();
        await Assert.That(options.ServerInfo.Version).IsNotEmpty();
        await Assert.That(options.ServerInstructions)
            .Contains("whitespace_run");
        var names = options.ToolCollection!
            .Select(static tool => tool.ProtocolTool.Name).ToArray();
        await Assert.That(names).IsEquivalentTo(
            ["whitespace_run", "whitespace_step", "whitespace_state"]);
    }

    [Test]
    [NotInParallel]
    public async Task ServerOverPipes_InitializeListAndCallTools()
    {
        using var clientToServer = new AnonymousPipeServerStream(
            PipeDirection.Out, HandleInheritability.None);
        using var serverToClient = new AnonymousPipeServerStream(
            PipeDirection.In, HandleInheritability.None);
        using var serverInput = new AnonymousPipeClientStream(
            PipeDirection.In, clientToServer.GetClientHandleAsString());
        using var serverOutput = new AnonymousPipeClientStream(
            PipeDirection.Out, serverToClient.GetClientHandleAsString());

        var options = WhitespaceMcpServer.CreateOptions();
        var transport = new StreamServerTransport(
            serverInput, serverOutput, "dotnet-whitespace-mcp", null);
        using var cts = new CancellationTokenSource(
            TimeSpan.FromSeconds(30));
        var serverTask = WhitespaceMcpServer.RunAsync(
            transport, options, cts.Token);

        using var writer = new StreamWriter(
            clientToServer, new UTF8Encoding(false)) { AutoFlush = true };
        using var reader = new StreamReader(serverToClient, Encoding.UTF8);

        async Task<JsonElement> RequestAsync(int id, string method, string parameters)
        {
            await writer.WriteLineAsync(
                $$"""{"jsonrpc":"2.0","id":{{id}},"method":"{{method}}","params":{{parameters}}}""");
            while (true)
            {
                var line = await reader.ReadLineAsync(cts.Token);
                await Assert.That(line).IsNotNull();
                using var document = JsonDocument.Parse(line!);
                var root = document.RootElement;
                if (root.TryGetProperty("id", out var responseId)
                    && responseId.ValueKind == JsonValueKind.Number
                    && responseId.GetInt32() == id)
                {
                    return root.Clone();
                }
                // Notifications and other messages are skipped.
            }
        }

        var initialize = await RequestAsync(1, "initialize",
            """{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"coverage-tests","version":"1.0"}}""");
        var initializeResult = initialize.GetProperty("result");
        await Assert.That(initializeResult.GetProperty("serverInfo")
            .GetProperty("name").GetString())
            .IsEqualTo("dotnet-whitespace-mcp");
        await Assert.That(initializeResult.GetProperty("protocolVersion")
            .GetString()).IsNotNull();

        await writer.WriteLineAsync(
            """{"jsonrpc":"2.0","method":"notifications/initialized"}""");

        var list = await RequestAsync(2, "tools/list", "{}");
        var tools = list.GetProperty("result").GetProperty("tools");
        var toolNames = tools.EnumerateArray()
            .Select(static tool => tool.GetProperty("name").GetString()!)
            .ToArray();
        await Assert.That(toolNames).IsEquivalentTo(
            ["whitespace_run", "whitespace_step", "whitespace_state"]);

        // whitespace_state omits default-valued keys, so its output
        // schema must require only the always-written keys; a
        // required omittable key would make structuredContent
        // violate its own schema for strict clients.
        var stateTool = tools.EnumerateArray().Single(
            static tool => tool.GetProperty("name").GetString()
                == "whitespace_state");
        var annotations = stateTool.GetProperty("annotations");
        await Assert.That(annotations.GetProperty("readOnlyHint")
            .GetBoolean()).IsTrue();
        await Assert.That(annotations.GetProperty("destructiveHint")
            .GetBoolean()).IsFalse();
        await Assert.That(stateTool.GetProperty("inputSchema")
            .GetProperty("required").EnumerateArray()
            .Select(static e => e.GetString()!).ToArray())
            .IsEquivalentTo(["state"]);
        var stateSchema = stateTool.GetProperty("outputSchema")
            .GetProperty("properties").GetProperty("state");
        await Assert.That(stateSchema.GetProperty("required")
            .EnumerateArray().Select(static e => e.GetString()!).ToArray())
            .IsEquivalentTo(["v", "lg", "x"]);
        var xSchema = stateSchema.GetProperty("properties")
            .GetProperty("x");
        await Assert.That(
            !xSchema.TryGetProperty("required", out var xRequired)
            || xRequired.GetArrayLength() == 0).IsTrue();

        var run = await RequestAsync(3, "tools/call",
            $$$"""{"name":"whitespace_run","arguments":{"source":"{{{Ws.PrintA}}}","format":"stl"}}""");
        var runResult = run.GetProperty("result");
        // isError is omitted (not false) on success.
        await Assert.That(
            !runResult.TryGetProperty("isError", out var isError)
            || !isError.GetBoolean()).IsTrue();
        var runStructured = runResult.GetProperty("structuredContent");
        await Assert.That(runStructured.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(runStructured.GetProperty("outputText").GetString())
            .IsEqualTo("A");

        var step = await RequestAsync(4, "tools/call",
            $$$"""{"name":"whitespace_step","arguments":{"source":"{{{Ws.PrintA}}}","format":"stl","steps":1}}""");
        var stepStructured = step.GetProperty("result")
            .GetProperty("structuredContent");
        await Assert.That(stepStructured.GetProperty("status").GetString())
            .IsEqualTo("paused");
        await Assert.That(stepStructured.GetProperty("stateToken").GetString())
            .IsNotNull();

        // whitespace_state decodes the step token without executing:
        // short keys, omitted defaults, canonical S/T/L source.
        var stepToken = stepStructured.GetProperty("stateToken").GetString()!;
        var state = await RequestAsync(6, "tools/call",
            $$$"""{"name":"whitespace_state","arguments":{"state":"{{{stepToken}}}"}}""");
        var stateStructured = state.GetProperty("result")
            .GetProperty("structuredContent");
        await Assert.That(stateStructured.GetProperty("status").GetString())
            .IsEqualTo("completed");
        var document = stateStructured.GetProperty("state");
        await Assert.That(document.GetProperty("v").GetInt32()).IsEqualTo(1);
        await Assert.That(document.GetProperty("lg").GetInt32()).IsEqualTo(4);
        await Assert.That(document.GetProperty("sr").GetString())
            .IsEqualTo(Ws.PrintA);
        await Assert.That(document.GetProperty("st").GetInt64()).IsEqualTo(1);
        await Assert.That(document.TryGetProperty("ic", out _)).IsFalse();
        await Assert.That(document.TryGetProperty("cl", out _)).IsFalse();
        var x = document.GetProperty("x");
        await Assert.That(x.GetProperty("pc").GetInt32()).IsEqualTo(1);
        await Assert.That(x.GetProperty("s")[0].GetString()).IsEqualTo("65");
        await Assert.That(x.GetProperty("li").GetInt32()).IsEqualTo(0);

        // Custom alphabet arguments deserialize through the tool schema.
        var customSource = Ws.PrintA
            .Replace("S", "[S]").Replace("T", "[T]").Replace("L", "[L]");
        var custom = await RequestAsync(5, "tools/call",
            $$$$"""{"name":"whitespace_run","arguments":{"source":"{{{{customSource}}}}","alphabet":{"space":"[S]","tab":"[T]","linefeed":"[L]"}}}""");
        await Assert.That(custom.GetProperty("result")
            .GetProperty("structuredContent")
            .GetProperty("outputText").GetString()).IsEqualTo("A");

        // Closing the client side ends the server loop quietly.
        writer.Dispose();
        clientToServer.Dispose();
        var exitCode = await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
        await Assert.That(exitCode).IsEqualTo(0);
    }

    [Test]
    public async Task Server_PreCancelledTokenExitsQuietly()
    {
        using var input = new MemoryStream();
        using var output = new MemoryStream();
        var options = WhitespaceMcpServer.CreateOptions();
        var transport = new StreamServerTransport(
            input, output, "dotnet-whitespace-mcp", null);
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var exitCode = await WhitespaceMcpServer.RunAsync(
            transport, options, cts.Token)
            .WaitAsync(TimeSpan.FromSeconds(10));
        await Assert.That(exitCode).IsEqualTo(0);
    }
}
