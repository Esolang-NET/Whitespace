using Esolang.Whitespace.Interpreter;
using System.CommandLine;
using System.Diagnostics.CodeAnalysis;

return await RunWithCancelRegisterAsync(args);

/// <summary>
/// Entry point for the dotnet-whitespace command-line tool.
/// </summary>
static partial class Program
{
    /// <summary>
    /// Runs the dotnet-whitespace command-line tool with the specified arguments, input reader, and output writer.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="reader">Optional standard-input replacement, restored after the run.</param>
    /// <param name="writer">Optional standard-output replacement, restored after the run.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The process exit code.</returns>
    [ExcludeFromCodeCoverage]
    public static async Task<int> RunAsync(string[] args, TextReader? reader = null, TextWriter? writer = null, CancellationToken cancellationToken = default)
    {
        TextReader? originalReader = null;
        TextWriter? originalWriter = null;
        if (reader is not null)
        {
            originalReader = Console.In;
            Console.SetIn(reader);
        }
        if (writer is not null)
        {
            originalWriter = Console.Out;
            Console.SetOut(writer);
        }
        try
        {
            return await RunAsync(args, cancellationToken);
        }
        finally
        {
            if (originalReader is not null)
                Console.SetIn(originalReader);
            if (originalWriter is not null)
                Console.SetOut(originalWriter);
        }
    }

    /// <summary>
    /// Runs the dotnet-whitespace command-line tool with the specified arguments and cancellation token.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The process exit code.</returns>
    public static async Task<int> RunAsync(string[] args, CancellationToken cancellationToken = default)
        => await new RootCommand()
            .AddWhitespaceCommands()
            .Parse(args)
            .InvokeAsync(
                new InvocationConfiguration
                {
                    Output = Console.Out,
                    Error = Console.Error,
                },
                cancellationToken);

    /// <summary>
    /// Runs the dotnet-whitespace command-line tool with the specified arguments and registers a cancellation handler for Ctrl+C.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The process exit code.</returns>
    [ExcludeFromCodeCoverage]
    static async Task<int> RunWithCancelRegisterAsync(string[] args)
    {
        try
        {
            Console.CancelKeyPress += CancelKeyPress;
            return await RunAsync(args, cancellationTokenSource.Token);
        }
        finally
        {
            Console.CancelKeyPress -= CancelKeyPress;
        }
    }

    /// <summary>
    /// Cancellation token source used to signal cancellation when Ctrl+C is pressed.
    /// </summary>
    static readonly CancellationTokenSource cancellationTokenSource = new();

    /// <summary>
    /// Handles the Console.CancelKeyPress event to allow graceful cancellation of the interpreter when the user presses Ctrl+C. This method sets the Cancel property of the event arguments to true, preventing the application from terminating immediately, and signals the cancellation token source to cancel any ongoing operations.
    /// </summary>
    /// <param name="_">The sender of the event.</param>
    /// <param name="e">The event arguments containing information about the cancel key press.</param>
    [ExcludeFromCodeCoverage]
    static void CancelKeyPress(object? _, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        cancellationTokenSource.Cancel();
    }
}
