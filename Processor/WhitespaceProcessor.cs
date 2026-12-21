using Esolang.Processor;
using Esolang.Whitespace.Parser;
using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using static Esolang.Processor.IOEvent;

namespace Esolang.Whitespace.Processor;

/// <summary>Executes parsed Whitespace programs.</summary>
public sealed class WhitespaceProcessor : IProcessor<WhitespaceProgram>, IEventProcessor
{
    /// <summary>Initializes a processor for a context.</summary>
    /// <param name="context">Execution context.</param>
    public WhitespaceProcessor(WhitespaceContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        Context = context;
    }

    /// <summary>Initializes a processor for a program with no limits.</summary>
    /// <param name="program">Parsed program.</param>
    public WhitespaceProcessor(WhitespaceProgram program)
        : this(new WhitespaceContext(program))
    {
    }

    /// <summary>Execution context.</summary>
    public WhitespaceContext Context { get; }

    /// <inheritdoc/>
    public WhitespaceProgram Program => Context.Program;

    /// <inheritdoc/>
    public async IAsyncEnumerable<IOEvent> RunAsyncEnumerable(
        bool emitStepEvents = false,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (!Context.TryBeginRun())
            throw new InvalidOperationException(
                "This WhitespaceContext is already running; one context must not be shared by concurrent runs.");
        try
        {
            await foreach (var ioEvent in RunCore(emitStepEvents, cancellationToken).ConfigureAwait(false))
                yield return ioEvent;
        }
        finally
        {
            Context.EndRun();
        }
    }

    async IAsyncEnumerable<IOEvent> RunCore(
        bool emitStepEvents,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        Context.ResetRunState();
        var (pc, stack, heap, callStack) = Context.Seed();
        var instructions = Context.Program.Instructions;

        while (pc < instructions.Count)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Context.MaxSteps is { } maxSteps && Context.Steps >= maxSteps)
                throw new WhitespaceStepLimitException(maxSteps);

            var instruction = instructions[pc];
            var nextPc = pc + 1;

            // The instruction constructor rejects undefined kinds;
            // the guard keeps the throw without an unreachable
            // switch default.
            if ((uint)instruction.Kind > (uint)WhitespaceInstructionKind.ReadNumber) throw Error(instruction, "Unknown instruction.");
            switch (instruction.Kind)
            {
                case WhitespaceInstructionKind.Push:
                    CheckPush(stack, instruction.Number!.Value, instruction);
                    stack.Add(instruction.Number.Value);
                    break;
                case WhitespaceInstructionKind.Duplicate:
                    Require(stack, 1, instruction);
                    CheckPush(stack, stack[^1], instruction);
                    stack.Add(stack[^1]);
                    break;
                case WhitespaceInstructionKind.Copy:
                    {
                        var n = instruction.Number!.Value;
                        if (n.Sign < 0 || n >= stack.Count)
                            throw Error(instruction, $"Copy index {n} is outside the stack depth {stack.Count}.");
                        var value = stack[stack.Count - 1 - (int)n];
                        CheckPush(stack, value, instruction);
                        stack.Add(value);
                        break;
                    }
                case WhitespaceInstructionKind.Swap:
                    Require(stack, 2, instruction);
                    (stack[^1], stack[^2]) = (stack[^2], stack[^1]);
                    break;
                case WhitespaceInstructionKind.Discard:
                    Require(stack, 1, instruction);
                    stack.RemoveAt(stack.Count - 1);
                    break;
                case WhitespaceInstructionKind.Slide:
                    {
                        var n = instruction.Number!.Value;
                        Require(stack, 1, instruction);
                        if (n.Sign < 0 || n > stack.Count - 1)
                            throw Error(instruction, $"Slide count {n} is outside the stack depth {stack.Count}.");
                        var top = stack[^1];
                        stack.RemoveRange(stack.Count - 1 - (int)n, (int)n);
                        stack[^1] = top;
                        break;
                    }
                case WhitespaceInstructionKind.Add:
                case WhitespaceInstructionKind.Subtract:
                case WhitespaceInstructionKind.Multiply:
                case WhitespaceInstructionKind.Divide:
                case WhitespaceInstructionKind.Modulo:
                    {
                        Require(stack, 2, instruction);
                        var b = stack[^1];
                        var a = stack[^2];
                        var result = Arithmetic(instruction, a, b);
                        CheckInteger(result, instruction);
                        stack.RemoveRange(stack.Count - 2, 2);
                        stack.Add(result);
                        break;
                    }
                case WhitespaceInstructionKind.Store:
                    {
                        Require(stack, 2, instruction);
                        var value = stack[^1];
                        var address = stack[^2];
                        CheckInteger(address, instruction);
                        CheckInteger(value, instruction);
                        if (!heap.ContainsKey(address)
                            && Context.Options.MaxHeapEntries is { } maxHeap
                            && heap.Count >= maxHeap)
                            throw Error(instruction, $"Heap entry limit of {maxHeap} reached.");
                        stack.RemoveRange(stack.Count - 2, 2);
                        heap[address] = value;
                        break;
                    }
                case WhitespaceInstructionKind.Retrieve:
                    {
                        Require(stack, 1, instruction);
                        var address = stack[^1];
                        var value = heap.TryGetValue(address, out var stored) ? stored : BigInteger.Zero;
                        CheckInteger(value, instruction);
                        stack[^1] = value;
                        break;
                    }
                case WhitespaceInstructionKind.Mark:
                    break;
                case WhitespaceInstructionKind.Call:
                    if (Context.Options.MaxCallStackDepth is { } maxCall && callStack.Count >= maxCall)
                        throw Error(instruction, $"Call stack depth limit of {maxCall} reached.");
                    callStack.Add(pc + 1);
                    nextPc = instruction.TargetIndex!.Value;
                    break;
                case WhitespaceInstructionKind.Jump:
                    nextPc = instruction.TargetIndex!.Value;
                    break;
                case WhitespaceInstructionKind.JumpIfZero:
                case WhitespaceInstructionKind.JumpIfNegative:
                    {
                        Require(stack, 1, instruction);
                        var value = stack[^1];
                        stack.RemoveAt(stack.Count - 1);
                        var take = instruction.Kind == WhitespaceInstructionKind.JumpIfZero
                            ? value.IsZero
                            : value.Sign < 0;
                        if (take) nextPc = instruction.TargetIndex!.Value;
                        break;
                    }
                case WhitespaceInstructionKind.Return:
                    if (callStack.Count == 0)
                        throw Error(instruction, "Return with an empty call stack.");
                    nextPc = callStack[^1];
                    callStack.RemoveAt(callStack.Count - 1);
                    break;
                case WhitespaceInstructionKind.End:
                    nextPc = instructions.Count;
                    break;
                case WhitespaceInstructionKind.OutputChar:
                    {
                        Require(stack, 1, instruction);
                        var value = stack[^1];
                        if (value.Sign < 0 || value > 0x10FFFF)
                            throw Error(instruction, $"Output character {value} is outside the Unicode range.");
                        var code = (int)value;
                        yield return code <= 0xFFFF
                            ? OutputChar((char)code)
                            : OutputString(char.ConvertFromUtf32(code));
                        cancellationToken.ThrowIfCancellationRequested();
                        stack.RemoveAt(stack.Count - 1);
                        break;
                    }
                case WhitespaceInstructionKind.OutputNumber:
                    {
                        Require(stack, 1, instruction);
                        var value = stack[^1];
                        yield return OutputLine(value.ToString(CultureInfo.InvariantCulture));
                        cancellationToken.ThrowIfCancellationRequested();
                        stack.RemoveAt(stack.Count - 1);
                        break;
                    }
                case WhitespaceInstructionKind.ReadChar:
                    {
                        Require(stack, 1, instruction);
                        var address = stack[^1];
                        CheckInteger(address, instruction);
                        if (!heap.ContainsKey(address)
                            && Context.Options.MaxHeapEntries is { } maxHeap
                            && heap.Count >= maxHeap)
                            throw Error(instruction, $"Heap entry limit of {maxHeap} reached.");
                        char? input = null;
                        yield return InputChar(c => input = c);
                        cancellationToken.ThrowIfCancellationRequested();
                        // No write means end of input: Brainfuck-style NUL.
                        stack.RemoveAt(stack.Count - 1);
                        heap[address] = input ?? '\0';
                        break;
                    }
                case WhitespaceInstructionKind.ReadNumber:
                    {
                        Require(stack, 1, instruction);
                        var address = stack[^1];
                        CheckInteger(address, instruction);
                        if (!heap.ContainsKey(address)
                            && Context.Options.MaxHeapEntries is { } maxHeap
                            && heap.Count >= maxHeap)
                            throw Error(instruction, $"Heap entry limit of {maxHeap} reached.");
                        string? line = null;
                        yield return InputLine(l => line = l);
                        cancellationToken.ThrowIfCancellationRequested();
                        var text = (line ?? string.Empty).Trim();
                        BigInteger value;
                        if (text.Length == 0)
                        {
                            // End of input reads as zero, mirroring the
                            // NUL that read-char stores at EOF.
                            value = BigInteger.Zero;
                        }
                        else if (!BigInteger.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
                        {
                            throw Error(instruction, $"Input '{text}' is not a decimal integer.");
                        }
                        CheckInteger(value, instruction);
                        stack.RemoveAt(stack.Count - 1);
                        heap[address] = value;
                        break;
                    }
            }

            var step = new WhitespaceStepInfo(instruction.CommandName, pc, nextPc, stack.Count);
            pc = nextPc;
            Context.UpdateBoundary(pc, stack, heap, callStack, step);
            if (emitStepEvents)
                yield return Step(Context.Steps);
        }

        yield return End(0);
    }

    static BigInteger Arithmetic(WhitespaceInstruction instruction, BigInteger a, BigInteger b)
    {
        // Only called for the five arithmetic kinds; the guard
        // keeps the throw without an unreachable switch default
        // (the default below merges with Divide/Modulo).
        if (instruction.Kind is not (WhitespaceInstructionKind.Add or WhitespaceInstructionKind.Subtract or WhitespaceInstructionKind.Multiply or WhitespaceInstructionKind.Divide or WhitespaceInstructionKind.Modulo)) throw Error(instruction, "Unknown arithmetic instruction.");
        switch (instruction.Kind)
        {
            case WhitespaceInstructionKind.Add: return a + b;
            case WhitespaceInstructionKind.Subtract: return a - b;
            case WhitespaceInstructionKind.Multiply: return a * b;
            case WhitespaceInstructionKind.Divide:
            case WhitespaceInstructionKind.Modulo:
            default:
                if (b.IsZero)
                    throw Error(instruction, instruction.Kind == WhitespaceInstructionKind.Divide
                        ? "Division by zero."
                        : "Modulo by zero.");
                var quotient = BigInteger.DivRem(a, b, out var remainder);
                // Floor direction, matching the reference implementation.
                if (!remainder.IsZero && remainder.Sign < 0 != b.Sign < 0)
                {
                    quotient -= BigInteger.One;
                    remainder += b;
                }
                return instruction.Kind == WhitespaceInstructionKind.Divide ? quotient : remainder;
        }
    }

    void CheckPush(List<BigInteger> stack, BigInteger value, WhitespaceInstruction instruction)
    {
        CheckInteger(value, instruction);
        if (Context.Options.MaxStackDepth is { } max && stack.Count >= max)
            throw Error(instruction, $"Stack depth limit of {max} reached.");
    }

    void CheckInteger(BigInteger value, WhitespaceInstruction instruction)
    {
        if (Context.Options.MaxIntegerBytes is { } max && value.GetByteCount() > max)
            throw Error(instruction, $"Integer size limit of {max} bytes reached.");
    }

    static void Require(List<BigInteger> stack, int count, WhitespaceInstruction instruction)
    {
        if (stack.Count < count)
            throw Error(instruction, $"Stack underflow: {instruction.CommandName} needs {count} value(s), stack depth is {stack.Count}.");
    }

    static WhitespaceRuntimeException Error(WhitespaceInstruction instruction, string message)
        => new(message, instruction);
}
