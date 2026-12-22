using System.Text.Json;

namespace Esolang.Whitespace.Interpreter.Tests;

// The read-only `state` subcommand: token -> compact JSON on
// stdout, errors on stderr with exit code 1. The token embeds
// canonical S/T/L source, so --syntax/--alphabet-* only describe an
// optional verification source.
public sealed class StateCommandTests
{
    static async Task<string> PausedTokenAsync()
    {
        // heap[10] = 42; call S; ... paused inside the call.
        var result = await Ws.RunCliJsonAsync(
            ["step", "--syntax", "stl", "--source", Ws.HeapAndCall,
             "--steps", "4", "--json"]);
        await Assert.That(result.ExitCode).IsEqualTo(0);
        return result.Root.GetProperty("stateToken").GetString()!;
    }

    [Test]
    [NotInParallel]
    public async Task State_EmbeddedToken_PrintsCompactJson()
    {
        var token = await PausedTokenAsync();
        var result = await Ws.RunCliAsync(["state", token]);
        await Assert.That(result.ExitCode).IsEqualTo(0);
        await Assert.That(result.Error).IsEqualTo(string.Empty);
        using var document = JsonDocument.Parse(result.Output);
        var root = document.RootElement;
        await Assert.That(root.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["v", "lg", "sr", "st", "x"]);
        await Assert.That(root.GetProperty("lg").GetInt32()).IsEqualTo(4);
        await Assert.That(root.GetProperty("sr").GetString())
            .IsEqualTo(Ws.HeapAndCall);
        await Assert.That(root.GetProperty("st").GetInt64()).IsEqualTo(4);
        var x = root.GetProperty("x");
        await Assert.That(x.GetProperty("h")[0][0].GetString())
            .IsEqualTo("10");
        await Assert.That(x.GetProperty("h")[0][1].GetString())
            .IsEqualTo("42");
        await Assert.That(x.GetProperty("cs").GetArrayLength()).IsEqualTo(1);
        // Compact: one line, no insignificant whitespace.
        await Assert.That(result.Output.Trim()).DoesNotContain(" ");
        await Assert.That(result.Output.Trim()).DoesNotContain("\n");
    }

    [Test]
    [NotInParallel]
    public async Task State_VerificationSource_AnyAlphabet()
    {
        var token = await PausedTokenAsync();
        // Raw file, STL --source, symbols, and custom alphabet all
        // verify by canonical form.
        var path = Ws.TempFile(Ws.ToRaw(Ws.HeapAndCall));
        try
        {
            var byFile = await Ws.RunCliAsync(["state", token, path]);
            await Assert.That(byFile.ExitCode).IsEqualTo(0);
        }
        finally
        {
            File.Delete(path);
        }
        var byStl = await Ws.RunCliAsync(
            ["--syntax", "stl", "state", token, "--source", Ws.HeapAndCall]);
        await Assert.That(byStl.ExitCode).IsEqualTo(0);
        var bySymbols = await Ws.RunCliAsync(
            ["state", token, "--syntax", "symbols",
             "--source", Ws.ToSymbols(Ws.HeapAndCall)]);
        await Assert.That(bySymbols.ExitCode).IsEqualTo(0);
        var custom = Ws.HeapAndCall
            .Replace("S", "[S]").Replace("T", "[T]").Replace("L", "[L]");
        var byCustom = await Ws.RunCliAsync(
            ["state", token,
             "--alphabet-space", "[S]", "--alphabet-tab", "[T]",
             "--alphabet-linefeed", "[L]", "--source", custom]);
        await Assert.That(byCustom.ExitCode).IsEqualTo(0);
        // The verification source is not echoed differently: all
        // forms print the identical document.
        await Assert.That(byStl.Output).IsEqualTo(bySymbols.Output);
        await Assert.That(byStl.Output).IsEqualTo(byCustom.Output);
    }

    [Test]
    [NotInParallel]
    public async Task State_HashOnlyToken_WithoutAndWithSource()
    {
        // Issue a hash-only token through the processor: the CLI
        // always embeds, but tokens are interchangeable.
        var program = Esolang.Whitespace.Parser.WhitespaceParser.Parse(
            Ws.HeapAndCall, Esolang.Whitespace.Parser.WhitespaceAlphabet.Stl);
        var context = new Esolang.Whitespace.Processor.WhitespaceContext(program)
        {
            MaxSteps = 4,
        };
        try
        {
            await foreach (var _ in new Esolang.Whitespace.Processor
                .WhitespaceProcessor(context).RunAsyncEnumerable()) { }
        }
        catch (Esolang.Whitespace.Processor.WhitespaceStepLimitException) { }
        Esolang.Whitespace.Processor.WhitespaceStateToken.TryIssue(
            context, 0, false, includeSource: false, out var token, out _);

        var bare = await Ws.RunCliAsync(["state", token!]);
        await Assert.That(bare.ExitCode).IsEqualTo(0);
        using var document = JsonDocument.Parse(bare.Output);
        var root = document.RootElement;
        await Assert.That(root.EnumerateObject().Select(p => p.Name))
            .IsEquivalentTo(["v", "lg", "sh", "st", "x"]);
        await Assert.That(root.GetProperty("sh").GetString()!.Length)
            .IsEqualTo(32);

        // Verified source: still sh, never sr.
        var verified = await Ws.RunCliAsync(
            ["--syntax", "stl", "state", token!, "--source", Ws.HeapAndCall]);
        await Assert.That(verified.ExitCode).IsEqualTo(0);
        await Assert.That(verified.Output).IsEqualTo(bare.Output);

        var mismatch = await Ws.RunCliAsync(
            ["--syntax", "stl", "state", token!, "--source", Ws.PrintA]);
        await Assert.That(mismatch.ExitCode).IsEqualTo(1);
        await Assert.That(mismatch.Error).Contains("hash");
        await Assert.That(mismatch.Output).IsEqualTo(string.Empty);
    }

    [Test]
    [NotInParallel]
    public async Task State_Errors()
    {
        var token = await PausedTokenAsync();

        var garbage = await Ws.RunCliAsync(["state", "!!!"]);
        await Assert.That(garbage.ExitCode).IsEqualTo(1);
        await Assert.That(garbage.Error).Contains("error:");
        await Assert.That(garbage.Output).IsEqualTo(string.Empty);

        var mismatch = await Ws.RunCliAsync(
            ["--syntax", "stl", "state", token, "--source", Ws.PrintA]);
        await Assert.That(mismatch.ExitCode).IsEqualTo(1);
        await Assert.That(mismatch.Error).Contains("does not match");

        var unparsable = await Ws.RunCliAsync(
            ["--syntax", "stl", "state", token, "--source", "SS"]);
        await Assert.That(unparsable.ExitCode).IsEqualTo(1);
        await Assert.That(unparsable.Error).Contains("error:");

        var both = await Ws.RunCliAsync(
            ["state", token, "program.ws", "--source", Ws.PrintA]);
        await Assert.That(both.ExitCode).IsEqualTo(1);
        await Assert.That(both.Error).Contains("cannot be specified together");

        var badAlphabet = await Ws.RunCliAsync(
            ["state", token, "--syntax", "bogus"]);
        await Assert.That(badAlphabet.ExitCode).IsEqualTo(1);
        await Assert.That(badAlphabet.Error).Contains("--syntax");

        var missingFile = await Ws.RunCliAsync(
            ["state", token, Ws.MissingFile()]);
        await Assert.That(missingFile.ExitCode).IsEqualTo(1);
        await Assert.That(missingFile.Error).Contains("error:");
    }

    [Test]
    [NotInParallel]
    public async Task State_Cancelled_Exits130()
    {
        var token = await PausedTokenAsync();
        var path = Ws.TempFile(Ws.ToRaw(Ws.HeapAndCall));
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var result = await Ws.RunCliAsync(
                ["state", token, path], cancellationToken: cts.Token);
            await Assert.That(result.ExitCode).IsEqualTo(130);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [NotInParallel]
    public async Task State_Help_ListsKeysAndCanonicalSource()
    {
        var help = await Ws.RunCliAsync(["state", "--help"]);
        await Assert.That(help.ExitCode).IsEqualTo(0);
        await Assert.That(help.Output).Contains("canonical S/T/L");
        await Assert.That(help.Output).Contains("lg language tag");
        var rootHelp = await Ws.RunCliAsync(["--help"]);
        await Assert.That(rootHelp.Output).Contains("state");
    }
}
