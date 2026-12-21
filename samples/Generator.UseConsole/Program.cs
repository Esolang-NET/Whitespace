using Esolang.Whitespace;

Console.Write(WhitespaceProbe.HelloWorld());
Console.WriteLine();
Console.WriteLine(WhitespaceProbe.PrintA());

partial class WhitespaceProbe
{
    [GenerateWhitespaceMethod(SourcePath = "samples/hello-world.ws")]
    public static partial string HelloWorld();

    // Inline source defaults to visible S/T/L notation:
    // push 65, output-char, end.
    [GenerateWhitespaceMethod("SSSTSSSSSTLTLSSLLL")]
    public static partial string PrintA();
}
