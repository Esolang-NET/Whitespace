using System.Text.Json;

namespace Esolang.Whitespace.Interpreter.Tests;

// The `state` subcommand: token -> compact JSON on stdout, and
// --from-json JSON -> token, errors on stderr with exit code 1.
// The token embeds canonical S/T/L source, so --syntax/--alphabet-*
// only describe an optional verification source.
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
        await Assert.That(help.Output).Contains("--from-json");
        await Assert.That(help.Output).Contains("no --force");
        var rootHelp = await Ws.RunCliAsync(["--help"]);
        await Assert.That(rootHelp.Output).Contains("state");
    }

    [Test]
    [NotInParallel]
    public async Task State_FromJsonFile_RoundTrips()
    {
        var token = await PausedTokenAsync();
        var decoded = await Ws.RunCliAsync(["state", token]);
        await Assert.That(decoded.ExitCode).IsEqualTo(0);
        var path = Ws.TempFile(decoded.Output, ".json");
        try
        {
            var encoded = await Ws.RunCliAsync(["state", "--from-json", path]);
            await Assert.That(encoded.ExitCode).IsEqualTo(0);
            await Assert.That(encoded.Error).IsEqualTo(string.Empty);
            var reissued = encoded.Output.Trim();
            await Assert.That(reissued).IsNotEqualTo(string.Empty);
            // The reissued token decodes to the identical document
            // and resumes.
            var roundTripped = await Ws.RunCliAsync(["state", reissued]);
            await Assert.That(roundTripped.Output).IsEqualTo(decoded.Output);
            var resumed = await Ws.RunCliJsonAsync(
                ["step", "--state", reissued, "--advance-steps", "100", "--json"]);
            await Assert.That(resumed.ExitCode).IsEqualTo(0);
            await Assert.That(resumed.Root.GetProperty("status").GetString())
                .IsEqualTo("completed");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [NotInParallel]
    public async Task State_FromJsonStdin_EditedDocument()
    {
        // push 65; output-char; end, edited to sit at output-char
        // with 65 on the stack.
        var source = Ws.Push(65) + Ws.OutputChar + Ws.End;
        var json = $"{{\"v\":1,\"lg\":4,\"sr\":\"{source}\",\"st\":1,"
            + "\"x\":{\"pc\":1,\"s\":[\"65\"],\"li\":0}}";
        var encoded = await Ws.RunCliAsync(
            ["state", "--from-json", "-"], input: json);
        await Assert.That(encoded.ExitCode).IsEqualTo(0);
        await Assert.That(encoded.Error).IsEqualTo(string.Empty);
        var resumed = await Ws.RunCliJsonAsync(
            ["--state", encoded.Output.Trim(), "--json"]);
        await Assert.That(resumed.Root.GetProperty("outputText").GetString())
            .IsEqualTo("A");
    }

    [Test]
    [NotInParallel]
    public async Task State_FromJson_Refusals()
    {
        var hashOnly = Ws.TempFile(
            "{\"v\":1,\"lg\":4,\"sh\":\"0123456789abcdef0123456789abcdef\",\"x\":{}}",
            ".json");
        var completed = Ws.TempFile(
            $"{{\"v\":1,\"lg\":4,\"sr\":\"{Ws.PrintA}\",\"x\":{{\"pc\":3}}}}",
            ".json");
        var garbage = Ws.TempFile("not json", ".json");
        try
        {
            var hashResult = await Ws.RunCliAsync(
                ["state", "--from-json", hashOnly]);
            await Assert.That(hashResult.ExitCode).IsEqualTo(1);
            await Assert.That(hashResult.Output).IsEqualTo(string.Empty);
            await Assert.That(hashResult.Error).Contains("[HashOnlySource]");

            var completedResult = await Ws.RunCliAsync(
                ["state", "--from-json", completed]);
            await Assert.That(completedResult.ExitCode).IsEqualTo(1);
            await Assert.That(completedResult.Error).Contains("[CompletedState]");

            var garbageResult = await Ws.RunCliAsync(
                ["state", "--from-json", garbage]);
            await Assert.That(garbageResult.ExitCode).IsEqualTo(1);
            await Assert.That(garbageResult.Error).Contains("[InvalidJson]");

            var missing = await Ws.RunCliAsync(
                ["state", "--from-json", Ws.MissingFile()]);
            await Assert.That(missing.ExitCode).IsEqualTo(1);
            await Assert.That(missing.Error).Contains("error:");
            await Assert.That(missing.Output).IsEqualTo(string.Empty);
        }
        finally
        {
            File.Delete(hashOnly);
            File.Delete(completed);
            File.Delete(garbage);
        }
    }

    [Test]
    [NotInParallel]
    public async Task State_FromJson_CombinationErrors()
    {
        var token = await PausedTokenAsync();
        var withToken = await Ws.RunCliAsync(
            ["state", token, "--from-json", "-"], input: "{}");
        await Assert.That(withToken.ExitCode).IsEqualTo(1);
        await Assert.That(withToken.Error).Contains("--from-json cannot be combined");

        var withPath = await Ws.RunCliAsync(
            ["state", "program.ws", "--from-json", "-"], input: "{}");
        await Assert.That(withPath.ExitCode).IsEqualTo(1);
        await Assert.That(withPath.Error).Contains("--from-json cannot be combined");

        var withSource = await Ws.RunCliAsync(
            ["state", "--from-json", "-", "--source", Ws.PrintA], input: "{}");
        await Assert.That(withSource.ExitCode).IsEqualTo(1);
        await Assert.That(withSource.Error).Contains("--from-json cannot be combined");

        var withAlphabet = await Ws.RunCliAsync(
            ["--syntax", "stl", "state", "--from-json", "-"], input: "{}");
        await Assert.That(withAlphabet.ExitCode).IsEqualTo(1);
        await Assert.That(withAlphabet.Error)
            .Contains("--from-json cannot be combined with --syntax");

        var emptyPath = await Ws.RunCliAsync(["state", "--from-json", ""]);
        await Assert.That(emptyPath.ExitCode).IsEqualTo(1);
        await Assert.That(emptyPath.Error).Contains("--from-json requires");

        var withCustomAlphabet = await Ws.RunCliAsync(
            ["state", "--from-json", "-",
             "--alphabet-space", "a", "--alphabet-tab", "b",
             "--alphabet-linefeed", "c"],
            input: "{}");
        await Assert.That(withCustomAlphabet.ExitCode).IsEqualTo(1);
        await Assert.That(withCustomAlphabet.Error)
            .Contains("--from-json cannot be combined with --syntax");

        // There is deliberately no --force (Whitespace has no
        // fingerprint state to restore): the parser rejects it.
        var force = await Ws.RunCliAsync(
            ["state", "--from-json", "-", "--force"], input: "{}");
        await Assert.That(force.ExitCode).IsNotEqualTo(0);

        var neither = await Ws.RunCliAsync(["state"]);
        await Assert.That(neither.ExitCode).IsEqualTo(1);
        await Assert.That(neither.Error).Contains("Specify either a state token");
    }

    [Test]
    [NotInParallel]
    public async Task State_FromJson_Cancelled_Exits130()
    {
        var path = Ws.TempFile("{}", ".json");
        try
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();
            var result = await Ws.RunCliAsync(
                ["state", "--from-json", path], cancellationToken: cts.Token);
            await Assert.That(result.ExitCode).IsEqualTo(130);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [NotInParallel]
    public async Task State_FromJsonStdin_BomAndMultipleWarnings()
    {
        var source = Ws.Push(65) + Ws.OutputChar + Ws.End;
        var json = "\uFEFF" + $"{{\"v\":1,\"lg\":4,\"sr\":\"{source}\",\"x\":{{}}}}";
        var encoded = await Ws.RunCliAsync(
            ["state", "--from-json", "-"], input: json);
        await Assert.That(encoded.ExitCode).IsEqualTo(0);
        await Assert.That(encoded.Error).IsEqualTo(string.Empty);

        var refused = await Ws.RunCliAsync(
            ["state", "--from-json", "-"],
            input: "{\"v\":2,\"lg\":3,\"x\":{}}");
        await Assert.That(refused.ExitCode).IsEqualTo(1);
        await Assert.That(refused.Error).Contains("[UnsupportedVersion]");
        await Assert.That(refused.Error).Contains("[LanguageMismatch]");
        await Assert.That(refused.Error).Contains("[MissingKey]");
    }
}
