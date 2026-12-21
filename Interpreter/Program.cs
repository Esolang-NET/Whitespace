using Esolang.Whitespace.Interpreter;
using System.CommandLine;
using System.Diagnostics.CodeAnalysis;

/// <summary>
/// Entry point for the dotnet-whitespace command-line tool.
/// </summary>
static partial class Program
{
    // Process entry point: only wires Ctrl+C to the CLI run below,
    // which is covered through RunAsync. An explicit Main (instead
    // of top-level statements) carries the exclusion on the entry
    // point alone, without excluding the rest of Program.
    [ExcludeFromCodeCoverage]
    static async Task<int> Main(string[] args)
        => await RunWithCancelRegisterAsync(args);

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
        // Created here, in the excluded entry-point path, rather
        // than in a field initializer: the initializer would be a
        // .cctor line no in-process test can cover, because only
        // this path (and the Ctrl+C handler) ever touches it.
        cancellationTokenSource = new CancellationTokenSource();
        try
        {
            Console.CancelKeyPress += CancelKeyPress;
            return await RunAsync(args, cancellationTokenSource.Token);
        }
        finally
        {
            Console.CancelKeyPress -= CancelKeyPress;
            // Not disposed, like the other Esolang-NET entry
            // points: a Ctrl+C callback already dispatched on
            // another thread could still call Cancel() here.
        }
    }

    /// <summary>
    /// Cancellation token source used to signal cancellation when Ctrl+C is pressed.
    /// </summary>
    static CancellationTokenSource? cancellationTokenSource;

    /// <summary>
    /// Handles the Console.CancelKeyPress event to allow graceful cancellation of the interpreter when the user presses Ctrl+C. This method sets the Cancel property of the event arguments to true, preventing the application from terminating immediately, and signals the cancellation token source to cancel any ongoing operations.
    /// </summary>
    /// <param name="_">The sender of the event.</param>
    /// <param name="e">The event arguments containing information about the cancel key press.</param>
    [ExcludeFromCodeCoverage]
    static void CancelKeyPress(object? _, ConsoleCancelEventArgs e)
    {
        e.Cancel = true;
        cancellationTokenSource?.Cancel();
    }
}
