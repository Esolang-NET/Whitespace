using Esolang.Whitespace.Parser;
using System.Numerics;

namespace Esolang.Whitespace.Processor;

/// <summary>
/// Execution context for a Whitespace program: the program, limits,
/// optional resume state, and the state at the most recently
/// completed step boundary. One context must not be shared by
/// concurrent runs.
/// </summary>
public sealed class WhitespaceContext
{
    int running;
    long? maxSteps;
    int boundaryPc;
    List<BigInteger> boundaryStack = [];
    Dictionary<BigInteger, BigInteger> boundaryHeap = [];
    List<int> boundaryCallStack = [];

    /// <summary>Initializes a context.</summary>
    /// <param name="program">Parsed program.</param>
    /// <param name="options">Resource limits; defaults to unlimited.</param>
    /// <param name="initialState">State to resume from, or null for the initial state.</param>
    /// <exception cref="ArgumentNullException"><paramref name="program"/> is null.</exception>
    /// <exception cref="ArgumentException">The resume state is outside the program.</exception>
    public WhitespaceContext(
        WhitespaceProgram program,
        WhitespaceProcessorOptions? options = null,
        WhitespaceResumeState? initialState = null)
    {
        ArgumentNullException.ThrowIfNull(program);
        if (initialState is not null)
        {
            if (initialState.ProgramCounter > program.Instructions.Count)
                throw new ArgumentException("The initial state's program counter is outside the program.", nameof(initialState));
            if (initialState.CallStack.Any(address => address > program.Instructions.Count))
                throw new ArgumentException("The initial state contains a return address outside the program.", nameof(initialState));
        }
        Program = program;
        Options = options ?? new WhitespaceProcessorOptions();
        InitialState = initialState;
        SeedBoundary();
    }

    /// <summary>Parsed program.</summary>
    public WhitespaceProgram Program { get; }

    /// <summary>Resource limits.</summary>
    public WhitespaceProcessorOptions Options { get; }

    /// <summary>Resume state this context starts from, or null.</summary>
    public WhitespaceResumeState? InitialState { get; }

    /// <summary>
    /// Maximum cumulative completed steps. Null is unlimited.
    /// Attempting a step beyond the limit throws
    /// <see cref="WhitespaceStepLimitException"/> before it runs.
    /// One step is one instruction, including mark and end.
    /// </summary>
    public long? MaxSteps
    {
        get => maxSteps;
        init
        {
            if (value is <= 0)
                throw new ArgumentOutOfRangeException(nameof(MaxSteps), value, "Step limit must be positive when specified.");
            maxSteps = value;
        }
    }

    /// <summary>Cumulative completed steps at the current boundary.</summary>
    public long Steps { get; internal set; }

    /// <summary>Most recently completed step, or null.</summary>
    public WhitespaceStepInfo? LastStep { get; internal set; }

    /// <summary>Whether execution has reached the end.</summary>
    public bool IsCompleted => boundaryPc >= Program.Instructions.Count;

    /// <summary>Input needed by the next instruction.</summary>
    public WhitespaceWaitingForInput WaitingForInput
    {
        get
        {
            if (IsCompleted) return WhitespaceWaitingForInput.None;
            return Program.Instructions[boundaryPc].Kind switch
            {
                WhitespaceInstructionKind.ReadChar => WhitespaceWaitingForInput.Char,
                WhitespaceInstructionKind.ReadNumber => WhitespaceWaitingForInput.Number,
                _ => WhitespaceWaitingForInput.None,
            };
        }
    }

    /// <summary>Captures a bounded state snapshot.</summary>
    /// <param name="maxStackElements">Maximum stack values to copy, keeping the top.</param>
    /// <param name="maxHeapEntries">Maximum heap entries to copy, address ascending.</param>
    /// <param name="maxCallStackElements">Maximum return addresses to copy, keeping the top.</param>
    /// <returns>The snapshot.</returns>
    public WhitespaceStateSnapshot CaptureState(
        int maxStackElements = int.MaxValue,
        int maxHeapEntries = int.MaxValue,
        int maxCallStackElements = int.MaxValue)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxStackElements);
        ArgumentOutOfRangeException.ThrowIfNegative(maxHeapEntries);
        ArgumentOutOfRangeException.ThrowIfNegative(maxCallStackElements);
        var stack = TakeTop(boundaryStack, maxStackElements);
        var heap = boundaryHeap
            .OrderBy(static entry => entry.Key)
            .Take(maxHeapEntries)
            .Select(static entry => new WhitespaceHeapEntry(entry.Key, entry.Value))
            .ToArray();
        var callStack = TakeTop(boundaryCallStack, maxCallStackElements);
        return new WhitespaceStateSnapshot(
            boundaryPc,
            IsCompleted ? null : Program.Instructions[boundaryPc].CommandName,
            LastStep,
            stack,
            boundaryStack.Count,
            stack.Length < boundaryStack.Count,
            heap,
            boundaryHeap.Count,
            heap.Length < boundaryHeap.Count,
            callStack,
            boundaryCallStack.Count,
            callStack.Length < boundaryCallStack.Count,
            WaitingForInput);
    }

    /// <summary>Captures the complete resumable state.</summary>
    /// <returns>The resumable state.</returns>
    public WhitespaceResumeState CaptureResumeState()
        => new(boundaryPc, Steps, boundaryStack, boundaryHeap, boundaryCallStack);

    static T[] TakeTop<T>(List<T> values, int max)
        => [.. values.Skip(Math.Max(0, values.Count - max))];

    internal bool TryBeginRun() => Interlocked.Exchange(ref running, 1) == 0;
    internal void EndRun() => Volatile.Write(ref running, 0);

    internal void ResetRunState()
    {
        SeedBoundary();
        LastStep = null;
    }

    void SeedBoundary()
    {
        if (InitialState is null)
        {
            boundaryPc = 0;
            Steps = 0;
            boundaryStack = [];
            boundaryHeap = [];
            boundaryCallStack = [];
        }
        else
        {
            boundaryPc = InitialState.ProgramCounter;
            Steps = InitialState.Steps;
            boundaryStack = [.. InitialState.Stack];
            boundaryHeap = InitialState.Heap.ToDictionary(static e => e.Key, static e => e.Value);
            boundaryCallStack = [.. InitialState.CallStack];
        }
    }

    internal (int Pc, List<BigInteger> Stack, Dictionary<BigInteger, BigInteger> Heap, List<int> CallStack) Seed()
        => (boundaryPc, boundaryStack, boundaryHeap, boundaryCallStack);

    internal void UpdateBoundary(
        int pc,
        List<BigInteger> stack,
        Dictionary<BigInteger, BigInteger> heap,
        List<int> callStack,
        WhitespaceStepInfo step)
    {
        boundaryPc = pc;
        boundaryStack = stack;
        boundaryHeap = heap;
        boundaryCallStack = callStack;
        Steps++;
        LastStep = step;
    }
}
