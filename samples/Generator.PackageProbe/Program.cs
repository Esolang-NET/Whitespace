using Esolang.Whitespace;

Console.Write(WhitespaceProbe.HelloWorld());

partial class WhitespaceProbe
{
    [GenerateWhitespaceMethod(SourcePath = "samples/hello-world.ws")]
    public static partial string HelloWorld();
}
