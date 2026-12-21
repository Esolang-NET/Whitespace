using System.Numerics;
using System.Text;
using Esolang.Processor;
using Esolang.Whitespace.Parser;

namespace Esolang.Whitespace.Processor.Tests;

static class Ws
{
    public static string Num(BigInteger value)
    {
        var sign = value.Sign < 0 ? "T" : "S";
        var magnitude = BigInteger.Abs(value);
        if (magnitude.IsZero) return sign + "L";
        var bits = new StringBuilder();
        while (!magnitude.IsZero)
        {
            bits.Insert(0, magnitude.IsEven ? 'S' : 'T');
            magnitude >>= 1;
        }
        return sign + bits + "L";
    }

    public static string Push(BigInteger value) => "SS" + Num(value);
    public static string Copy(BigInteger n) => "STS" + Num(n);
    public static string Slide(BigInteger n) => "STL" + Num(n);
    public const string Dup = "SLS";
    public const string Swap = "SLT";
    public const string Discard = "SLL";
    public const string Add = "TSSS";
    public const string Sub = "TSST";
    public const string Mul = "TSSL";
    public const string Div = "TSTS";
    public const string Mod = "TSTT";
    public const string Store = "TTS";
    public const string Retrieve = "TTT";
    public static string Mark(string label) => "LSS" + label + "L";
    public static string Call(string label) => "LST" + label + "L";
    public static string Jump(string label) => "LSL" + label + "L";
    public static string JumpZero(string label) => "LTS" + label + "L";
    public static string JumpNegative(string label) => "LTT" + label + "L";
    public const string Return = "LTL";
    public const string End = "LLL";
    public const string OutChar = "TLSS";
    public const string OutNum = "TLST";
    public const string ReadChar = "TLTS";
    public const string ReadNum = "TLTT";

    public static WhitespaceProgram Program(string stl)
        => WhitespaceParser.Parse(stl, WhitespaceAlphabet.Stl);

    public static async Task<(string Output, WhitespaceContext Context, List<long> Steps)> RunAsync(
        string stl,
        string input = "",
        WhitespaceProcessorOptions? options = null,
        long? maxSteps = null,
        bool emitStepEvents = false,
        CancellationToken cancellationToken = default)
    {
        var context = new WhitespaceContext(Program(stl), options) { MaxSteps = maxSteps };
        return await RunContextAsync(context, input, emitStepEvents, cancellationToken);
    }

    public static async Task<(string Output, WhitespaceContext Context, List<long> Steps)> RunContextAsync(
        WhitespaceContext context,
        string input = "",
        bool emitStepEvents = false,
        CancellationToken cancellationToken = default)
    {
        var output = new StringBuilder();
        var steps = new List<long>();
        var inputIndex = 0;
        await foreach (var ioEvent in new WhitespaceProcessor(context)
            .RunAsyncEnumerable(emitStepEvents, cancellationToken))
        {
            switch (ioEvent)
            {
                case IOEvent.OutputCharEvent e: output.Append(e.Output); break;
                case IOEvent.OutputStringEvent e: output.Append(e.Output); break;
                case IOEvent.OutputLineEvent e: output.Append(e.Output).Append('\n'); break;
                case IOEvent.InputCharEvent e:
                    if (inputIndex < input.Length) e.Write(input[inputIndex++]);
                    break;
                case IOEvent.InputLineEvent e:
                {
                    var newline = input.IndexOf('\n', inputIndex);
                    if (newline >= 0)
                    {
                        e.Write(input[inputIndex..newline]);
                        inputIndex = newline + 1;
                    }
                    else if (inputIndex < input.Length)
                    {
                        e.Write(input[inputIndex..]);
                        inputIndex = input.Length;
                    }
                    break;
                }
                case IOEvent.StepEvent e: steps.Add(e.Steps); break;
                case IOEvent.EndEvent: break;
            }
        }
        return (output.ToString(), context, steps);
    }

    public static async Task<Exception> RunErrorAsync(
        string stl, string input = "", WhitespaceProcessorOptions? options = null)
    {
        try
        {
            await RunAsync(stl, input, options);
        }
        catch (Exception ex)
        {
            return ex;
        }
        throw new InvalidOperationException("Expected an exception.");
    }
}

public sealed class WhitespaceProcessorTests
{
    [Test]
    public async Task EmptyProgram_CompletesWithZeroSteps()
    {
        var (output, context, _) = await Ws.RunAsync("");
        await Assert.That(output).IsEqualTo(string.Empty);
        await Assert.That(context.Steps).IsEqualTo(0);
        await Assert.That(context.IsCompleted).IsTrue();
        await Assert.That(context.WaitingForInput).IsEqualTo(WhitespaceWaitingForInput.None);
        await Assert.That(context.LastStep).IsNull();
    }

    [Test]
    public async Task HelloWorld()
    {
        var program = string.Concat(
            "Hello, World!\n".Select(c => Ws.Push(c) + Ws.OutChar)) + Ws.End;
        var (output, context, _) = await Ws.RunAsync(program);
        await Assert.That(output).IsEqualTo("Hello, World!\n");
        await Assert.That(context.Steps).IsEqualTo(29);
    }

    [Test]
    public async Task StackOperations()
    {
        // 1 2 dup swap discard copy1 slide1 -> stack [2,2]? trace:
        // push1 push2 dup => 1,2,2; swap => 1,2,2; discard => 1,2;
        // copy1 => 1,2,1; slide1 => 1,1; add => 2; outnum
        var program = Ws.Push(1) + Ws.Push(2) + Ws.Dup + Ws.Swap + Ws.Discard
            + Ws.Copy(1) + Ws.Slide(1) + Ws.Add + Ws.OutNum + Ws.End;
        var (output, _, _) = await Ws.RunAsync(program);
        await Assert.That(output).IsEqualTo("2\n");
    }

    [Test]
    [Arguments(7, 2, "add", 9)]
    [Arguments(7, 2, "sub", 5)]
    [Arguments(7, 2, "mul", 14)]
    [Arguments(7, 2, "div", 3)]
    [Arguments(7, 2, "mod", 1)]
    [Arguments(-7, 2, "div", -4)]   // floor
    [Arguments(-7, 2, "mod", 1)]    // floor
    [Arguments(7, -2, "div", -4)]
    [Arguments(7, -2, "mod", -1)]
    [Arguments(-7, -2, "div", 3)]
    [Arguments(-7, -2, "mod", -1)]
    [Arguments(6, 3, "div", 2)]     // exact division, zero remainder
    [Arguments(6, 3, "mod", 0)]
    [Arguments(-6, 3, "div", -2)]
    [Arguments(-6, -3, "mod", 0)]
    public async Task Arithmetic(int a, int b, string op, int expected)
    {
        var opcode = op switch
        {
            "add" => Ws.Add, "sub" => Ws.Sub, "mul" => Ws.Mul,
            "div" => Ws.Div, _ => Ws.Mod,
        };
        var (output, _, _) = await Ws.RunAsync(
            Ws.Push(a) + Ws.Push(b) + opcode + Ws.OutNum + Ws.End);
        await Assert.That(output).IsEqualTo(expected + "\n");
    }

    [Test]
    public async Task HeapStoreRetrieveAndUninitialized()
    {
        var program = Ws.Push(10) + Ws.Push(42) + Ws.Store
            + Ws.Push(10) + Ws.Retrieve + Ws.OutNum
            + Ws.Push(99) + Ws.Retrieve + Ws.OutNum
            + Ws.Push(-5) + Ws.Push(-7) + Ws.Store
            + Ws.Push(-5) + Ws.Retrieve + Ws.OutNum + Ws.End;
        var (output, _, _) = await Ws.RunAsync(program);
        await Assert.That(output).IsEqualTo("42\n0\n-7\n");
    }

    [Test]
    public async Task FlowControl_CallJumpConditionalReturn()
    {
        // call sub (prints A), jump over B, zero-jump taken, negative-jump taken
        var program =
            Ws.Call("S") +
            Ws.Jump("T") +
            Ws.Push('B') + Ws.OutChar +
            Ws.Mark("T") +
            Ws.Push(0) + Ws.JumpZero("SS") +
            Ws.Push('C') + Ws.OutChar +
            Ws.Mark("SS") +
            Ws.Push(-1) + Ws.JumpNegative("ST") +
            Ws.Push('D') + Ws.OutChar +
            Ws.Mark("ST") +
            Ws.Push(1) + Ws.JumpZero("TS") +       // not taken
            Ws.Push(-1) + Ws.JumpNegative("TS") +  // taken... wait pops -1
            Ws.Mark("TS") +
            Ws.End +
            Ws.Mark("S") + Ws.Push('A') + Ws.OutChar + Ws.Return;
        var (output, _, _) = await Ws.RunAsync(program);
        await Assert.That(output).IsEqualTo("A");
    }

    [Test]
    public async Task FactorialRecursion()
    {
        // fact(n): if n==0 push1 return; else dup push1 sub call fact mul return
        // Heap 0 holds input n via read-number for good measure.
        var program =
            Ws.Push(0) + Ws.ReadNum +
            Ws.Push(0) + Ws.Retrieve +
            Ws.Call("S") +
            Ws.OutNum + Ws.End +
            Ws.Mark("S") +
            Ws.Dup + Ws.JumpZero("T") +
            Ws.Dup + Ws.Push(1) + Ws.Sub + Ws.Call("S") + Ws.Mul + Ws.Return +
            Ws.Mark("T") + Ws.Discard + Ws.Push(1) + Ws.Return;
        var (output, _, _) = await Ws.RunAsync(program, "10\n");
        await Assert.That(output).IsEqualTo("3628800\n");
    }

    [Test]
    public async Task DeepRecursion_HeapCallStack()
    {
        // countdown from 100000 via recursion, no C# stack growth.
        var program =
            Ws.Push(100000) + Ws.Call("S") + Ws.OutNum + Ws.End +
            Ws.Mark("S") +
            Ws.Dup + Ws.JumpZero("T") +
            Ws.Push(1) + Ws.Sub + Ws.Call("S") + Ws.Return +
            Ws.Mark("T") + Ws.Return;
        var (output, context, _) = await Ws.RunAsync(program);
        await Assert.That(output).IsEqualTo("0\n");
        await Assert.That(context.CaptureState().CallStackDepth).IsEqualTo(0);
    }

    [Test]
    public async Task InputCharNumberAndEof()
    {
        var program =
            Ws.Push(0) + Ws.ReadChar +
            Ws.Push(1) + Ws.ReadNum +
            Ws.Push(2) + Ws.ReadChar +   // EOF -> NUL
            Ws.Push(3) + Ws.ReadNum +    // EOF -> 0
            Ws.Push(0) + Ws.Retrieve + Ws.OutChar +
            Ws.Push(1) + Ws.Retrieve + Ws.OutNum +
            Ws.Push(2) + Ws.Retrieve + Ws.OutNum +
            Ws.Push(3) + Ws.Retrieve + Ws.OutNum + Ws.End;
        var (output, _, _) = await Ws.RunAsync(program, "x-123\n");
        await Assert.That(output).IsEqualTo("x-123\n0\n0\n");
    }

    [Test]
    public async Task OutputChar_AstralAndInvalid()
    {
        var (output, _, _) = await Ws.RunAsync(Ws.Push(0x1F600) + Ws.OutChar + Ws.End);
        await Assert.That(output).IsEqualTo("\U0001F600");
        var ex = await Ws.RunErrorAsync(Ws.Push(-1) + Ws.OutChar);
        await Assert.That(ex).IsTypeOf<WhitespaceRuntimeException>();
        ex = await Ws.RunErrorAsync(Ws.Push(0x110000) + Ws.OutChar);
        await Assert.That(ex.Message).Contains("outside the Unicode range");
    }

    [Test]
    public async Task RuntimeErrors()
    {
        string[] programs =
        [
            Ws.Dup, Ws.Swap, Ws.Discard, Ws.Add, Ws.Store, Ws.Retrieve,
            Ws.OutChar, Ws.OutNum, Ws.ReadChar, Ws.ReadNum,
            Ws.JumpZero("S") + Ws.Mark("S"),
            Ws.Push(1) + Ws.Copy(1),
            Ws.Push(1) + Ws.Copy(-1),
            Ws.Push(1) + Ws.Slide(1),
            Ws.Push(1) + Ws.Slide(-1),
            Ws.Slide(0),
            Ws.Push(1) + Ws.Push(0) + Ws.Div,
            Ws.Push(1) + Ws.Push(0) + Ws.Mod,
            Ws.Return,
        ];
        foreach (var program in programs)
        {
            var ex = await Ws.RunErrorAsync(program);
            await Assert.That(ex).IsTypeOf<WhitespaceRuntimeException>();
        }
        var badNumber = await Ws.RunErrorAsync(Ws.Push(0) + Ws.ReadNum, "abc\n");
        await Assert.That(badNumber.Message).Contains("not a decimal integer");
    }

    [Test]
    public async Task StepEventsAndLimit_ExactlyEndCompletes()
    {
        var program = Ws.Push(65) + Ws.OutChar + Ws.End;
        var (output, context, steps) = await Ws.RunAsync(
            program, emitStepEvents: true);
        await Assert.That(output).IsEqualTo("A");
        await Assert.That(steps).IsEquivalentTo([1L, 2L, 3L]);
        await Assert.That(context.LastStep!.Command).IsEqualTo("end");

        // Limit exactly at end completes; one less throws.
        var (limited, _, _) = await Ws.RunAsync(program, maxSteps: 3);
        await Assert.That(limited).IsEqualTo("A");
        try
        {
            await Ws.RunAsync(program, maxSteps: 2);
            throw new InvalidOperationException("expected step limit");
        }
        catch (WhitespaceStepLimitException ex)
        {
            await Assert.That(ex.Limit).IsEqualTo(2);
        }
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceContext(Ws.Program(program)) { MaxSteps = 0 });
    }

    [Test]
    public async Task FallOffEnd_IsNormalCompletion()
    {
        var (output, context, _) = await Ws.RunAsync(Ws.Push(65) + Ws.OutChar);
        await Assert.That(output).IsEqualTo("A");
        await Assert.That(context.IsCompleted).IsTrue();
    }

    [Test]
    public async Task ResourceLimits()
    {
        var ex = await Ws.RunErrorAsync(
            Ws.Push(1) + Ws.Push(2),
            options: new WhitespaceProcessorOptions { MaxStackDepth = 1 });
        await Assert.That(ex.Message).Contains("Stack depth limit");

        ex = await Ws.RunErrorAsync(
            Ws.Push(0) + Ws.Push(1) + Ws.Store + Ws.Push(1) + Ws.Push(2) + Ws.Store,
            options: new WhitespaceProcessorOptions { MaxHeapEntries = 1 });
        await Assert.That(ex.Message).Contains("Heap entry limit");

        ex = await Ws.RunErrorAsync(
            Ws.Call("S") + Ws.Mark("S") + Ws.Call("S"),
            options: new WhitespaceProcessorOptions { MaxCallStackDepth = 1 });
        await Assert.That(ex.Message).Contains("Call stack depth limit");

        ex = await Ws.RunErrorAsync(
            Ws.Push(1000) + Ws.Push(1000) + Ws.Mul,
            options: new WhitespaceProcessorOptions { MaxIntegerBytes = 2 });
        await Assert.That(ex.Message).Contains("Integer size limit");

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceProcessorOptions { MaxStackDepth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceProcessorOptions { MaxHeapEntries = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceProcessorOptions { MaxCallStackDepth = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceProcessorOptions { MaxIntegerBytes = 0 });
    }

    [Test]
    public async Task ContextValidationAndSnapshotTruncation()
    {
        Assert.Throws<ArgumentNullException>(() => new WhitespaceContext(null!));
        Assert.Throws<ArgumentNullException>(() => new WhitespaceProcessor((WhitespaceContext)null!));
        Assert.Throws<ArgumentNullException>(() => new WhitespaceProcessor((WhitespaceProgram)null!));

        var program = Ws.Program(Ws.Push(1) + Ws.Push(2) + Ws.Push(3) + Ws.End);
        Assert.Throws<ArgumentException>(() => new WhitespaceContext(
            program, initialState: new WhitespaceResumeState(99, 0, [], new Dictionary<BigInteger, BigInteger>(), [])));
        Assert.Throws<ArgumentException>(() => new WhitespaceContext(
            program, initialState: new WhitespaceResumeState(0, 0, [], new Dictionary<BigInteger, BigInteger>(), [99])));

        var context = new WhitespaceContext(program) { MaxSteps = 3 };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }
        var snapshot = context.CaptureState(2, 0, 0);
        await Assert.That(snapshot.Stack).IsEquivalentTo([(BigInteger)2, (BigInteger)3]);
        await Assert.That(snapshot.StackDepth).IsEqualTo(3);
        await Assert.That(snapshot.StackTruncated).IsTrue();
        await Assert.That(snapshot.NextCommand).IsEqualTo("end");
        await Assert.That(snapshot.LastStep!.Command).IsEqualTo("push");
        Assert.Throws<ArgumentOutOfRangeException>(() => context.CaptureState(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.CaptureState(0, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.CaptureState(0, 0, -1));

        // Resume from captured state in a fresh context.
        var resumed = new WhitespaceContext(program, initialState: context.CaptureResumeState());
        await Ws.RunContextAsync(resumed);
        await Assert.That(resumed.Steps).IsEqualTo(4);
        await Assert.That(resumed.IsCompleted).IsTrue();
    }

    [Test]
    public async Task ResumeStateValidation()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceResumeState(-1, 0, [], new Dictionary<BigInteger, BigInteger>(), []));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new WhitespaceResumeState(0, -1, [], new Dictionary<BigInteger, BigInteger>(), []));
        Assert.Throws<ArgumentNullException>(() =>
            new WhitespaceResumeState(0, 0, null!, new Dictionary<BigInteger, BigInteger>(), []));
        Assert.Throws<ArgumentNullException>(() =>
            new WhitespaceResumeState(0, 0, [], null!, []));
        Assert.Throws<ArgumentNullException>(() =>
            new WhitespaceResumeState(0, 0, [], new Dictionary<BigInteger, BigInteger>(), null!));
        Assert.Throws<ArgumentException>(() =>
            new WhitespaceResumeState(0, 0, [], new Dictionary<BigInteger, BigInteger>(), [-1]));
    }

    [Test]
    public async Task WaitingForInputKinds()
    {
        var charContext = new WhitespaceContext(Ws.Program(Ws.Push(0) + Ws.ReadChar)) { MaxSteps = 1 };
        try { await Ws.RunContextAsync(charContext); } catch (WhitespaceStepLimitException) { }
        await Assert.That(charContext.WaitingForInput).IsEqualTo(WhitespaceWaitingForInput.Char);

        var numContext = new WhitespaceContext(Ws.Program(Ws.Push(0) + Ws.ReadNum)) { MaxSteps = 1 };
        try { await Ws.RunContextAsync(numContext); } catch (WhitespaceStepLimitException) { }
        await Assert.That(numContext.WaitingForInput).IsEqualTo(WhitespaceWaitingForInput.Number);
    }

    [Test]
    public async Task Cancellation_StopsBeforeNextStep()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        try
        {
            await Ws.RunAsync(Ws.Push(1) + Ws.End, cancellationToken: cts.Token);
            throw new InvalidOperationException("expected cancellation");
        }
        catch (OperationCanceledException)
        {
        }
    }

    [Test]
    public async Task Processor_FromProgram_ExposesProgramAndRuns()
    {
        var program = Ws.Program(Ws.Push(65) + Ws.OutChar + Ws.End);
        var processor = new WhitespaceProcessor(program);
        await Assert.That(processor.Program).IsSameReferenceAs(program);
        await Assert.That(processor.Context.Program).IsSameReferenceAs(program);
        await Assert.That(processor.Context.Options.MaxStackDepth).IsNull();
        await Assert.That(processor.Context.MaxSteps).IsNull();

        var output = new StringBuilder();
        await foreach (var ioEvent in processor.RunAsyncEnumerable())
        {
            if (ioEvent is IOEvent.OutputCharEvent e) output.Append(e.Output);
        }
        await Assert.That(output.ToString()).IsEqualTo("A");
        await Assert.That(processor.Context.Steps).IsEqualTo(3);
        await Assert.That(processor.Context.IsCompleted).IsTrue();
    }

    [Test]
    public async Task ConcurrentRun_OnSameContext_Throws_AndContextReusableAfterDispose()
    {
        var context = new WhitespaceContext(
            Ws.Program(Ws.Push(65) + Ws.OutChar + Ws.End));
        var first = new WhitespaceProcessor(context)
            .RunAsyncEnumerable().GetAsyncEnumerator();
        try
        {
            await Assert.That(await first.MoveNextAsync()).IsTrue();
            await Assert.That(first.Current).IsTypeOf<IOEvent.OutputCharEvent>();

            // A second run sharing the context is rejected while the
            // first enumeration is still in progress.
            var second = new WhitespaceProcessor(context)
                .RunAsyncEnumerable().GetAsyncEnumerator();
            try
            {
                await second.MoveNextAsync();
                throw new InvalidOperationException("expected concurrent-run rejection");
            }
            catch (InvalidOperationException ex)
            {
                await Assert.That(ex.Message).Contains("already running");
            }
            finally
            {
                await second.DisposeAsync();
            }
        }
        finally
        {
            await first.DisposeAsync();
        }

        // Disposing the first enumeration releases the context.
        var (output, _, _) = await Ws.RunContextAsync(context);
        await Assert.That(output).IsEqualTo("A");
        await Assert.That(context.Steps).IsEqualTo(3);
    }

    [Test]
    public async Task RerunSameContext_ResetsStackHeapAndSteps()
    {
        var context = new WhitespaceContext(Ws.Program(
            Ws.Push(0) + Ws.Push(42) + Ws.Store
            + Ws.Push(0) + Ws.Retrieve + Ws.OutNum + Ws.End));
        var (first, _, _) = await Ws.RunContextAsync(context);
        var (second, _, _) = await Ws.RunContextAsync(context);
        await Assert.That(first).IsEqualTo("42\n");
        await Assert.That(second).IsEqualTo("42\n");
        // Steps restart from zero on each run instead of accumulating.
        await Assert.That(context.Steps).IsEqualTo(7);
    }

    [Test]
    public async Task PausedAtOutput_BoundaryIsBeforeOutputInstruction()
    {
        var context = new WhitespaceContext(
            Ws.Program(Ws.Push(65) + Ws.OutChar + Ws.End));
        var enumerator = new WhitespaceProcessor(context)
            .RunAsyncEnumerable().GetAsyncEnumerator();
        try
        {
            await Assert.That(await enumerator.MoveNextAsync()).IsTrue();
            await Assert.That(enumerator.Current).IsTypeOf<IOEvent.OutputCharEvent>();

            // The output instruction has not completed yet, so the
            // step boundary still points at it with the value on the
            // stack; a token issued here resumes by re-outputting.
            var snapshot = context.CaptureState();
            await Assert.That(snapshot.ProgramCounter).IsEqualTo(1);
            await Assert.That(snapshot.NextCommand).IsEqualTo("output-char");
            await Assert.That(snapshot.Stack).IsEquivalentTo([(BigInteger)65]);
            await Assert.That(context.Steps).IsEqualTo(1);
            await Assert.That(context.LastStep!.Command).IsEqualTo("push");
        }
        finally
        {
            await enumerator.DisposeAsync();
        }
    }

    [Test]
    public async Task PausedAtInput_BoundaryWaitsForInput_ThenStores()
    {
        var context = new WhitespaceContext(Ws.Program(
            Ws.Push(0) + Ws.ReadChar + Ws.Push(0) + Ws.Retrieve
            + Ws.OutNum + Ws.End));
        var output = new StringBuilder();
        await foreach (var ioEvent in new WhitespaceProcessor(context).RunAsyncEnumerable())
        {
            switch (ioEvent)
            {
                case IOEvent.InputCharEvent e:
                    var snapshot = context.CaptureState();
                    await Assert.That(snapshot.ProgramCounter).IsEqualTo(1);
                    await Assert.That(snapshot.NextCommand).IsEqualTo("read-char");
                    await Assert.That(snapshot.WaitingForInput)
                        .IsEqualTo(WhitespaceWaitingForInput.Char);
                    await Assert.That(snapshot.Stack).IsEquivalentTo([BigInteger.Zero]);
                    e.Write('x');
                    break;
                case IOEvent.OutputLineEvent e:
                    output.Append(e.Output);
                    break;
            }
        }
        await Assert.That(output.ToString()).IsEqualTo("120");
    }

    [Test]
    public async Task HeapLimit_ExistingAddressOverwriteIsAllowed()
    {
        var options = new WhitespaceProcessorOptions { MaxHeapEntries = 1 };

        // Store over the only existing entry: no new entry is added.
        var (stored, _, _) = await Ws.RunAsync(
            Ws.Push(0) + Ws.Push(1) + Ws.Store
            + Ws.Push(0) + Ws.Push(2) + Ws.Store
            + Ws.Push(0) + Ws.Retrieve + Ws.OutNum + Ws.End,
            options: options);
        await Assert.That(stored).IsEqualTo("2\n");

        // Read-char into the existing entry is allowed at the limit.
        var (readChar, _, _) = await Ws.RunAsync(
            Ws.Push(0) + Ws.Push(1) + Ws.Store
            + Ws.Push(0) + Ws.ReadChar
            + Ws.Push(0) + Ws.Retrieve + Ws.OutNum + Ws.End,
            input: "x", options: options);
        await Assert.That(readChar).IsEqualTo("120\n");

        // Read-number into the existing entry is allowed at the limit.
        var (readNumber, _, _) = await Ws.RunAsync(
            Ws.Push(0) + Ws.Push(1) + Ws.Store
            + Ws.Push(0) + Ws.ReadNum
            + Ws.Push(0) + Ws.Retrieve + Ws.OutNum + Ws.End,
            input: "42\n", options: options);
        await Assert.That(readNumber).IsEqualTo("42\n");
    }

    [Test]
    public async Task HeapLimit_ReadIntoNewAddressAtLimit_Throws()
    {
        var options = new WhitespaceProcessorOptions { MaxHeapEntries = 1 };

        var ex = await Ws.RunErrorAsync(
            Ws.Push(0) + Ws.Push(1) + Ws.Store + Ws.Push(1) + Ws.ReadChar,
            input: "x", options: options);
        await Assert.That(ex).IsTypeOf<WhitespaceRuntimeException>();
        await Assert.That(ex.Message).Contains("Heap entry limit of 1 reached.");

        ex = await Ws.RunErrorAsync(
            Ws.Push(0) + Ws.Push(1) + Ws.Store + Ws.Push(1) + Ws.ReadNum,
            input: "42\n", options: options);
        await Assert.That(ex).IsTypeOf<WhitespaceRuntimeException>();
        await Assert.That(ex.Message).Contains("Heap entry limit of 1 reached.");
    }

    [Test]
    public async Task RuntimeException_WithoutInstruction()
    {
        var ex = new WhitespaceRuntimeException("boom");
        await Assert.That(ex.Message).IsEqualTo("boom");
        await Assert.That(ex.Instruction).IsNull();

        var instruction = new WhitespaceInstruction(
            WhitespaceInstructionKind.Push, 1,
            position: new WhitespaceSourcePosition(0, 0, 1, 1));
        var located = new WhitespaceRuntimeException("boom", instruction);
        await Assert.That(located.Message).Contains("instruction push");
        await Assert.That(located.Instruction).IsSameReferenceAs(instruction);
    }

    [Test]
    public async Task StepLimit_IsCumulativeAcrossResume()
    {
        var program = Ws.Program(Ws.Push(65) + Ws.OutChar + Ws.End);
        var initial = new WhitespaceResumeState(
            0, 5, [], new Dictionary<BigInteger, BigInteger>(), []);

        // Already at the cumulative limit: no further step may run.
        var atLimit = new WhitespaceContext(program, initialState: initial)
        {
            MaxSteps = 5,
        };
        try
        {
            await Ws.RunContextAsync(atLimit);
            throw new InvalidOperationException("expected step limit");
        }
        catch (WhitespaceStepLimitException ex)
        {
            await Assert.That(ex.Limit).IsEqualTo(5);
        }
        await Assert.That(atLimit.Steps).IsEqualTo(5);
        await Assert.That(atLimit.CaptureState().Stack).IsEmpty();

        // One step of headroom runs exactly the push.
        var oneStep = new WhitespaceContext(program, initialState: initial)
        {
            MaxSteps = 6,
        };
        try
        {
            await Ws.RunContextAsync(oneStep);
            throw new InvalidOperationException("expected step limit");
        }
        catch (WhitespaceStepLimitException)
        {
        }
        await Assert.That(oneStep.Steps).IsEqualTo(6);
        await Assert.That(oneStep.CaptureState().Stack)
            .IsEquivalentTo([(BigInteger)65]);
    }

    [Test]
    public async Task CaptureState_TruncatesHeapAndCallStack()
    {
        var program = Ws.Push(0) + Ws.Push(42) + Ws.Store
            + Ws.Push(1) + Ws.Push(43) + Ws.Store
            + Ws.Call("S") + Ws.End
            + Ws.Mark("S") + Ws.Push(7) + Ws.Return;
        var context = new WhitespaceContext(Ws.Program(program)) { MaxSteps = 7 };
        try { await Ws.RunContextAsync(context); }
        catch (WhitespaceStepLimitException) { }

        var truncated = context.CaptureState(maxHeapEntries: 1, maxCallStackElements: 0);
        await Assert.That(truncated.NextCommand).IsEqualTo("mark");
        await Assert.That(truncated.Heap).Count().IsEqualTo(1);
        await Assert.That(truncated.Heap[0].Address).IsEqualTo(BigInteger.Zero);
        await Assert.That(truncated.Heap[0].Value).IsEqualTo((BigInteger)42);
        await Assert.That(truncated.HeapCount).IsEqualTo(2);
        await Assert.That(truncated.HeapTruncated).IsTrue();
        await Assert.That(truncated.CallStack).IsEmpty();
        await Assert.That(truncated.CallStackDepth).IsEqualTo(1);
        await Assert.That(truncated.CallStackTruncated).IsTrue();

        var full = context.CaptureState();
        await Assert.That(full.Heap).Count().IsEqualTo(2);
        await Assert.That(full.HeapTruncated).IsFalse();
        await Assert.That(full.CallStack).IsEquivalentTo([7]);
        await Assert.That(full.CallStackTruncated).IsFalse();
    }

    [Test]
    [Arguments(0xFFFF, "\uFFFF")]
    [Arguments(0x10000, "\U00010000")]
    [Arguments(0x10FFFF, "\U0010FFFF")]
    public async Task OutputChar_UnicodeBoundaries(int code, string expected)
    {
        var (output, _, _) = await Ws.RunAsync(Ws.Push(code) + Ws.OutChar + Ws.End);
        await Assert.That(output).IsEqualTo(expected);
    }

    [Test]
    public async Task ReadNumber_FormatsAndIntegerLimit()
    {
        var program = Ws.Push(0) + Ws.ReadNum
            + Ws.Push(0) + Ws.Retrieve + Ws.OutNum + Ws.End;
        var (output, _, _) = await Ws.RunAsync(program, "  +42  \n");
        await Assert.That(output).IsEqualTo("42\n");

        // A parsed input integer is subject to the integer size limit.
        var ex = await Ws.RunErrorAsync(
            program, "100000\n",
            new WhitespaceProcessorOptions { MaxIntegerBytes = 2 });
        await Assert.That(ex.Message).Contains("Integer size limit");

        // So is a read-char heap address, checked before input is
        // read. Seed the address through the resume state so the
        // push itself does not trip the limit first.
        var context = new WhitespaceContext(
            Ws.Program(Ws.ReadChar),
            new WhitespaceProcessorOptions { MaxIntegerBytes = 2 },
            new WhitespaceResumeState(
                0, 0, [100000], new Dictionary<BigInteger, BigInteger>(), []));
        try
        {
            await Ws.RunContextAsync(context, "x");
            throw new InvalidOperationException("expected integer size limit");
        }
        catch (WhitespaceRuntimeException runtimeEx)
        {
            await Assert.That(runtimeEx.Message).Contains("Integer size limit");
        }
    }
}
