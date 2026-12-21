using Esolang.Whitespace.Parser;
using System.Numerics;

namespace Esolang.Whitespace.Processor;

/// <summary>Resource limits for Whitespace execution. Null means unlimited.</summary>
public sealed record WhitespaceProcessorOptions
{
    int? maxStackDepth;
    int? maxHeapEntries;
    int? maxCallStackDepth;
    int? maxIntegerBytes;

    /// <summary>Maximum data-stack depth.</summary>
    public int? MaxStackDepth
    {
        get => maxStackDepth;
        init => maxStackDepth = Validate(value, nameof(MaxStackDepth));
    }
    /// <summary>Maximum number of heap entries.</summary>
    public int? MaxHeapEntries
    {
        get => maxHeapEntries;
        init => maxHeapEntries = Validate(value, nameof(MaxHeapEntries));
    }
    /// <summary>Maximum call-stack depth.</summary>
    public int? MaxCallStackDepth
    {
        get => maxCallStackDepth;
        init => maxCallStackDepth = Validate(value, nameof(MaxCallStackDepth));
    }
    /// <summary>
    /// Maximum byte length of a stack/heap integer's two's-complement
    /// representation. This bounds BigInteger growth from repeated
    /// multiplication in untrusted programs.
    /// </summary>
    public int? MaxIntegerBytes
    {
        get => maxIntegerBytes;
        init => maxIntegerBytes = Validate(value, nameof(MaxIntegerBytes));
    }

    static int? Validate(int? value, string name)
        => value is <= 0
            ? throw new ArgumentOutOfRangeException(name, value, "Resource limits must be positive when specified.")
            : value;
}

/// <summary>What input the next Whitespace instruction needs.</summary>
public enum WhitespaceWaitingForInput
{
    /// <summary>No input is needed by the next instruction.</summary>
    None,
    /// <summary>A character is needed.</summary>
    Char,
    /// <summary>A decimal integer line is needed.</summary>
    Number,
}

/// <summary>Description of one completed Whitespace step.</summary>
/// <param name="Command">Kebab-case command name.</param>
/// <param name="InstructionIndex">Index of the executed instruction.</param>
/// <param name="NextInstructionIndex">Program counter after the step.</param>
/// <param name="StackDepth">Data-stack depth after the step.</param>
public sealed record WhitespaceStepInfo(
    string Command,
    int InstructionIndex,
    int NextInstructionIndex,
    int StackDepth);

/// <summary>A heap entry in a state snapshot.</summary>
/// <param name="Address">Heap address.</param>
/// <param name="Value">Stored value.</param>
public sealed record WhitespaceHeapEntry(BigInteger Address, BigInteger Value);

/// <summary>Bounded snapshot of Whitespace state at a step boundary.</summary>
/// <param name="ProgramCounter">Next instruction index; equals the instruction count when finished.</param>
/// <param name="NextCommand">Next command name, or null when finished.</param>
/// <param name="LastStep">Most recently completed step, or null.</param>
/// <param name="Stack">Top stack values kept by the capture limits, bottom first.</param>
/// <param name="StackDepth">Full stack depth.</param>
/// <param name="StackTruncated">Whether stack values were omitted.</param>
/// <param name="Heap">Heap entries kept by the capture limits, address ascending.</param>
/// <param name="HeapCount">Full heap entry count.</param>
/// <param name="HeapTruncated">Whether heap entries were omitted.</param>
/// <param name="CallStack">Return addresses kept by the capture limits, bottom first.</param>
/// <param name="CallStackDepth">Full call-stack depth.</param>
/// <param name="CallStackTruncated">Whether return addresses were omitted.</param>
/// <param name="WaitingForInput">Input needed by the next instruction.</param>
public sealed record WhitespaceStateSnapshot(
    int ProgramCounter,
    string? NextCommand,
    WhitespaceStepInfo? LastStep,
    IReadOnlyList<BigInteger> Stack,
    int StackDepth,
    bool StackTruncated,
    IReadOnlyList<WhitespaceHeapEntry> Heap,
    int HeapCount,
    bool HeapTruncated,
    IReadOnlyList<int> CallStack,
    int CallStackDepth,
    bool CallStackTruncated,
    WhitespaceWaitingForInput WaitingForInput);

/// <summary>
/// Complete resumable Whitespace state at a step boundary. Nothing
/// is truncated; pass it to a new context to continue execution.
/// </summary>
public sealed class WhitespaceResumeState
{
    /// <summary>Initializes a resumable state.</summary>
    /// <param name="programCounter">Next instruction index.</param>
    /// <param name="steps">Completed-step count.</param>
    /// <param name="stack">Data stack, bottom first.</param>
    /// <param name="heap">Heap entries.</param>
    /// <param name="callStack">Return addresses, bottom first.</param>
    public WhitespaceResumeState(
        int programCounter,
        long steps,
        IReadOnlyList<BigInteger> stack,
        IReadOnlyDictionary<BigInteger, BigInteger> heap,
        IReadOnlyList<int> callStack)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(programCounter);
        ArgumentOutOfRangeException.ThrowIfNegative(steps);
        ArgumentNullException.ThrowIfNull(stack);
        ArgumentNullException.ThrowIfNull(heap);
        ArgumentNullException.ThrowIfNull(callStack);
        if (callStack.Any(static address => address < 0))
            throw new ArgumentException("Return addresses must not be negative.", nameof(callStack));
        ProgramCounter = programCounter;
        Steps = steps;
        Stack = Array.AsReadOnly(stack.ToArray());
        Heap = new Dictionary<BigInteger, BigInteger>(heap);
        CallStack = Array.AsReadOnly(callStack.ToArray());
    }

    /// <summary>Next instruction index.</summary>
    public int ProgramCounter { get; }
    /// <summary>Completed-step count.</summary>
    public long Steps { get; }
    /// <summary>Data stack, bottom first.</summary>
    public IReadOnlyList<BigInteger> Stack { get; }
    /// <summary>Heap entries (a copy).</summary>
    public IReadOnlyDictionary<BigInteger, BigInteger> Heap { get; }
    /// <summary>Return addresses, bottom first.</summary>
    public IReadOnlyList<int> CallStack { get; }
}

/// <summary>A Whitespace runtime error at a specific instruction.</summary>
public sealed class WhitespaceRuntimeException : InvalidOperationException
{
    /// <summary>Initializes a runtime exception.</summary>
    /// <param name="message">Error message.</param>
    /// <param name="instruction">Instruction that failed, when known.</param>
    public WhitespaceRuntimeException(string message, WhitespaceInstruction? instruction = null)
        : base(instruction is null ? message : $"{message} (instruction {instruction.CommandName} at {instruction.Position})")
        => Instruction = instruction;

    /// <summary>Instruction that failed, when known.</summary>
    public WhitespaceInstruction? Instruction { get; }
}

/// <summary>Thrown before executing a step beyond the step limit.</summary>
public sealed class WhitespaceStepLimitException : InvalidOperationException
{
    /// <summary>Initializes a step-limit exception.</summary>
    /// <param name="limit">The step limit.</param>
    public WhitespaceStepLimitException(long limit)
        : base($"Step limit of {limit} reached.") => Limit = limit;

    /// <summary>The step limit.</summary>
    public long Limit { get; }
}
