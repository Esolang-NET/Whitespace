using System.Text;
using System.Text.Json;

namespace Esolang.Whitespace.Interpreter.Tests;

public sealed class ProgramTests
{
    // push 65; output-char; end, in STL notation.
    const string PrintA = "SSSTSSSSSTLTLSSLLL";
    // push 0; read-char; push 0; retrieve; output-char; end.
    const string EchoChar = "SSSLTLTSSSSLTTTTLSSLLL";

    static async Task<(int ExitCode, string Output)> RunAsync(
        string[] args, string input = "")
    {
        using var reader = new StringReader(input);
        using var writer = new StringWriter(new StringBuilder());
        var exitCode = await Program.RunAsync(args, reader, writer);
        return (exitCode, writer.ToString());
    }

    static string TempFile(string contents, string extension = ".ws")
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + extension);
        File.WriteAllText(path, contents);
        return path;
    }

    [Test]
    [NotInParallel]
    public async Task Help_ReturnsZero()
    {
        var (exitCode, output) = await RunAsync(["--help"]);
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output).Contains("dotnet-whitespace");
    }

    [Test]
    [NotInParallel]
    public async Task Source_Stl_PrintsA()
    {
        var (exitCode, output) = await RunAsync(["--syntax", "stl", "--source", PrintA]);
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output).IsEqualTo("A");
    }

    [Test]
    [NotInParallel]
    public async Task Source_CustomAlphabet_PrintsA()
    {
        var source = PrintA.Replace("S", "[S]").Replace("T", "[T]").Replace("L", "[L]");
        var (exitCode, output) = await RunAsync(
        [
            "--alphabet-space", "[S]", "--alphabet-tab", "[T]",
            "--alphabet-linefeed", "[L]", "--source", source,
        ]);
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output).IsEqualTo("A");
    }

    [Test]
    [NotInParallel]
    public async Task File_Raw_PrintsHelloWorld()
    {
        var path = TempFile(File.ReadAllText(FindSample()));
        try
        {
            var (exitCode, output) = await RunAsync([path]);
            await Assert.That(exitCode).IsEqualTo(0);
            await Assert.That(output).IsEqualTo("Hello, world!");
        }
        finally
        {
            File.Delete(path);
        }
    }

    static string FindSample()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(
                directory.FullName, "samples", "Generator.UseConsole",
                "samples", "hello-world.ws");
            if (File.Exists(candidate)) return candidate;
            directory = directory.Parent;
        }
        throw new FileNotFoundException("hello-world.ws sample not found.");
    }

    [Test]
    [NotInParallel]
    public async Task ConsoleInput_EchoesChar()
    {
        var (exitCode, output) = await RunAsync(
            ["--syntax", "stl", "--source", EchoChar], input: "z");
        await Assert.That(exitCode).IsEqualTo(0);
        await Assert.That(output).IsEqualTo("z");
    }

    [Test]
    [NotInParallel]
    public async Task Step_Json_PausedThenResumeToCompleted()
    {
        var (exitCode, output) = await RunAsync(
            ["step", "--syntax", "stl", "--source", PrintA, "--steps", "1", "--json"]);
        await Assert.That(exitCode).IsEqualTo(0);
        using var document = JsonDocument.Parse(output);
        var root = document.RootElement;
        await Assert.That(root.GetProperty("status").GetString()).IsEqualTo("paused");
        await Assert.That(root.GetProperty("steps").GetInt64()).IsEqualTo(1);
        await Assert.That(root.GetProperty("state").GetProperty("stack")[0].GetString())
            .IsEqualTo("65");
        var token = root.GetProperty("stateToken").GetString();
        await Assert.That(token).IsNotNull();

        var (resumeExit, resumeOutput) = await RunAsync(
            ["step", "--state", token!, "--advance-steps", "10", "--json"]);
        await Assert.That(resumeExit).IsEqualTo(0);
        using var resumed = JsonDocument.Parse(resumeOutput);
        await Assert.That(resumed.RootElement.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(resumed.RootElement.GetProperty("outputText").GetString())
            .IsEqualTo("A");
        await Assert.That(resumed.RootElement.GetProperty("steps").GetInt64()).IsEqualTo(3);
    }

    [Test]
    [NotInParallel]
    public async Task Step_WaitingInput_ExitCode3()
    {
        var (exitCode, output) = await RunAsync(
            ["step", "--syntax", "stl", "--source", EchoChar, "--steps", "10", "--json"]);
        await Assert.That(exitCode).IsEqualTo(3);
        using var document = JsonDocument.Parse(output);
        await Assert.That(document.RootElement.GetProperty("status").GetString())
            .IsEqualTo("waiting_input");
        await Assert.That(document.RootElement.GetProperty("waitingForInput")
            .GetProperty("kind").GetString()).IsEqualTo("char");
    }

    [Test]
    [NotInParallel]
    public async Task Root_StateAndMaxSteps_Resume()
    {
        var (_, stepOutput) = await RunAsync(
            ["step", "--syntax", "stl", "--source", PrintA, "--steps", "1", "--json"]);
        using var document = JsonDocument.Parse(stepOutput);
        var token = document.RootElement.GetProperty("stateToken").GetString()!;

        var (exitCode, output) = await RunAsync(
            ["--state", token, "--max-steps", "10", "--json"]);
        await Assert.That(exitCode).IsEqualTo(0);
        using var resumed = JsonDocument.Parse(output);
        await Assert.That(resumed.RootElement.GetProperty("status").GetString())
            .IsEqualTo("completed");
        await Assert.That(resumed.RootElement.GetProperty("outputText").GetString())
            .IsEqualTo("A");
    }

    [Test]
    [NotInParallel]
    public async Task Convert_RawToStlAndBack()
    {
        var raw = PrintA.Replace('S', ' ').Replace('T', '\t').Replace('L', '\n');
        var path = TempFile(raw);
        try
        {
            var (exitCode, output) = await RunAsync(["convert", path]);
            await Assert.That(exitCode).IsEqualTo(0);
            await Assert.That(output).IsEqualTo(PrintA);

            var (backExit, backOutput) = await RunAsync(
                ["convert", "--syntax", "stl", "--source", PrintA]);
            await Assert.That(backExit).IsEqualTo(0);
            await Assert.That(backOutput).IsEqualTo(raw);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    [NotInParallel]
    public async Task Errors_ReturnOne()
    {
        await Assert.That((await RunAsync([])).ExitCode).IsEqualTo(1);
        await Assert.That((await RunAsync(
            ["--syntax", "stl", "--source", "STT"])).ExitCode).IsEqualTo(1);
        await Assert.That((await RunAsync(
            ["--syntax", "bogus", "--source", PrintA])).ExitCode).IsEqualTo(1);
        await Assert.That((await RunAsync(
            [Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".ws")]))
            .ExitCode).IsEqualTo(1);
        await Assert.That((await RunAsync(
            ["step", "--syntax", "stl", "--source", PrintA, "--state", "x", "--steps", "1"]))
            .ExitCode).IsEqualTo(1);
    }
}
