using Esolang.Generator;
using Esolang.Whitespace.Parser;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Globalization;
using System.Numerics;
using System.Text;

namespace Esolang.Whitespace.Generator;

public sealed partial class MethodGenerator
{
    // FullyQualifiedFormat drops nullable reference type annotations,
    // which would make the generated partial declaration disagree with
    // the user's declaration (CS8611) for e.g. TextReader? parameters.
    static readonly SymbolDisplayFormat FullyQualifiedNullableFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
            SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    const string RuntimeType = "global::Esolang.Whitespace.__Generated.WhitespaceRuntime";
    const string BigIntegerType = "global::System.Numerics.BigInteger";

    static EmittedMethod EmitSuccessMethod(
        IMethodSymbol methodSymbol,
        MethodDeclarationSyntax methodDeclaration,
        WhitespaceProgram program,
        MethodSignatureBinding binding,
        bool usesInput,
        bool usesOutput)
    {
        var body = new MethodBodyEmitter(methodSymbol, program, binding, usesInput, usesOutput);
        var (opening, closing) = Utils.GenerateOpeningClosingTypeDefinitionCode(methodSymbol);
        var builder = new StringBuilder();
        builder.AppendLine(opening);
        if (!HasGeneratedCodeAttribute(methodSymbol))
            builder.Append("    ").AppendLine(GeneratedCodeAttributeSource);
        builder.Append("    ").Append(Signature(methodSymbol, methodDeclaration, binding, body.IsAsync)).AppendLine();
        builder.AppendLine("    {");
        builder.Append(body.Emit());
        builder.AppendLine("    }");
        builder.Append(closing);
        return new EmittedMethod(builder.ToString(), body.Features);
    }

    static EmittedMethod EmitErrorStub(
        IMethodSymbol methodSymbol,
        MethodDeclarationSyntax methodDeclaration,
        DiagnosticDescriptor descriptor,
        string message)
    {
        var (opening, closing) = Utils.GenerateOpeningClosingTypeDefinitionCode(methodSymbol);
        var builder = new StringBuilder();
        builder.AppendLine(opening);
        if (!HasGeneratedCodeAttribute(methodSymbol))
            builder.Append("    ").AppendLine(GeneratedCodeAttributeSource);
        builder.Append("    ").Append(Signature(methodSymbol, methodDeclaration, null, isAsync: false)).AppendLine();
        builder.AppendLine("    {");
        builder.Append("        throw new global::System.NotImplementedException(")
            .Append(SymbolDisplay.FormatLiteral($"{descriptor.Id}: {message}", quote: true))
            .AppendLine(");");
        builder.AppendLine("    }");
        builder.Append(closing);
        return new EmittedMethod(builder.ToString(), RuntimeFeatures.None);
    }

    // GeneratedCodeAttribute is not AllowMultiple, and attributes on
    // the defining and implementing partial declarations merge, so a
    // consumer who already marked the defining declaration must not
    // get a second one from the generated implementation (CS0579).
    static bool HasGeneratedCodeAttribute(IMethodSymbol methodSymbol)
        => methodSymbol.GetAttributes().Any(static attribute =>
            attribute.AttributeClass?.ToDisplayString() == "System.CodeDom.Compiler.GeneratedCodeAttribute");

    static string Signature(
        IMethodSymbol methodSymbol,
        MethodDeclarationSyntax methodDeclaration,
        MethodSignatureBinding? binding,
        bool isAsync)
    {
        var builder = new StringBuilder();
        // A classic partial method (no accessibility on the defining
        // declaration) requires the implementing declaration to omit
        // accessibility too; an extended partial method repeats it.
        if (methodDeclaration.Modifiers.Any(static modifier =>
                modifier.IsKind(SyntaxKind.PublicKeyword)
                || modifier.IsKind(SyntaxKind.PrivateKeyword)
                || modifier.IsKind(SyntaxKind.ProtectedKeyword)
                || modifier.IsKind(SyntaxKind.InternalKeyword)))
        {
            builder.Append(AccessibilityText(methodSymbol.DeclaredAccessibility)).Append(' ');
        }
        if (methodSymbol.IsStatic)
            builder.Append("static ");
        if (isAsync)
            builder.Append("async ");
        builder.Append("partial ");
        builder.Append(methodSymbol.ReturnType.ToDisplayString(FullyQualifiedNullableFormat)).Append(' ');
        builder.Append(methodSymbol.Name);
        if (methodSymbol.TypeParameters.Length > 0)
        {
            // ToDisplayString, not Name: a type parameter named like a
            // keyword (@event) must keep its @ in the generated code.
            builder.Append('<')
                .Append(string.Join(", ", methodSymbol.TypeParameters.Select(static parameter =>
                    parameter.ToDisplayString(FullyQualifiedNullableFormat))))
                .Append('>');
        }
        builder.Append('(');
        builder.Append(string.Join(", ", methodSymbol.Parameters.Select(parameter =>
            ParameterText(parameter, binding))));
        builder.Append(')');
        // The implementing partial declaration must repeat the
        // defining declaration's type parameter constraints, or the
        // consumer's build fails with CS0761 (and CS8667 for a
        // nullability-only difference such as class? versus class).
        foreach (var parameter in methodSymbol.TypeParameters)
        {
            if (ConstraintText(parameter) is { } constraints)
            {
                builder.Append(" where ")
                    .Append(parameter.ToDisplayString(FullyQualifiedNullableFormat))
                    .Append(" : ")
                    .Append(constraints);
            }
        }
        return builder.ToString();
    }

    // Constraint list for one type parameter, in the only order the
    // language allows: the primary constraint (class/struct/
    // unmanaged/notnull) first, then base-type and interface
    // constraints, then new(), then the allows ref struct
    // anti-constraint last. Null when the parameter is unconstrained.
    static string? ConstraintText(ITypeParameterSymbol parameter)
    {
        var constraints = new List<string>();
        // unmanaged implies struct (both flags are set), and the two
        // cannot be written together, so unmanaged wins.
        if (parameter.HasUnmanagedTypeConstraint)
            constraints.Add("unmanaged");
        else if (parameter.HasValueTypeConstraint)
            constraints.Add("struct");
        else if (parameter.HasReferenceTypeConstraint)
            constraints.Add(
                parameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated
                    ? "class?"
                    : "class");
        else if (parameter.HasNotNullConstraint)
            constraints.Add("notnull");
        constraints.AddRange(parameter.ConstraintTypes.Select(static type =>
            type.ToDisplayString(FullyQualifiedNullableFormat)));
        if (parameter.HasConstructorConstraint)
            constraints.Add("new()");
        if (parameter.AllowsRefLikeType)
            constraints.Add("allows ref struct");
        return constraints.Count == 0 ? null : string.Join(", ", constraints);
    }

    static string ParameterText(IParameterSymbol parameter, MethodSignatureBinding? binding)
    {
        var builder = new StringBuilder();
        // Async iterators must carry EnumeratorCancellation on the
        // implementation declaration, or the token from
        // GetAsyncEnumerator is silently unconsumed (CS8425).
        if (binding is { IsAsyncEnumerable: true } value
            && value.CancellationTokenName is not null
            && parameter.Name == value.CancellationTokenName
            && !parameter.GetAttributes().Any(static attribute =>
                attribute.AttributeClass is { Name: "EnumeratorCancellationAttribute", ContainingNamespace.Name: "CompilerServices" }))
        {
            builder.Append("[global::System.Runtime.CompilerServices.EnumeratorCancellation] ");
        }
        if (parameter.IsParams)
            builder.Append("params ");
        builder.Append(parameter.RefKind switch
        {
            RefKind.In => "in ",
            RefKind.Out => "out ",
            RefKind.Ref => "ref ",
            _ => string.Empty,
        });
        builder.Append(parameter.Type.ToDisplayString(FullyQualifiedNullableFormat));
        builder.Append(' ').Append(parameter.Name);
        return builder.ToString();
    }

    // Private merges into the discard arm: it is both a real case
    // and the fallback for NotApplicable.
    static string AccessibilityText(Accessibility accessibility) => accessibility switch
    {
        Accessibility.Public => "public",
        Accessibility.Protected => "protected",
        Accessibility.Internal => "internal",
        Accessibility.ProtectedAndInternal => "private protected",
        Accessibility.ProtectedOrInternal => "protected internal",
        _ => "private",
    };

    static string BigIntegerLiteral(BigInteger value)
    {
        if (value >= int.MinValue && value <= int.MaxValue)
            return $"new {BigIntegerType}({value.ToString(CultureInfo.InvariantCulture)})";
        if (value >= long.MinValue && value <= long.MaxValue)
            return $"new {BigIntegerType}({value.ToString(CultureInfo.InvariantCulture)}L)";
        return $"{BigIntegerType}.Parse({SymbolDisplay.FormatLiteral(value.ToString(CultureInfo.InvariantCulture), quote: true)}, global::System.Globalization.CultureInfo.InvariantCulture)";
    }

    /// <summary>
    /// Emits one method body as flat goto code: one label per
    /// instruction, an explicit heap dictionary, and an explicit
    /// call stack of return instruction indices dispatched by
    /// if/goto at each return instruction. Subroutines are never
    /// generated as local methods and calls are never tail-call
    /// optimized, so the generated control flow is the program's.
    /// </summary>
    sealed class MethodBodyEmitter
    {
        const string Indent = "        ";
        const string LabelIndent = "    ";

        readonly IMethodSymbol methodSymbol;
        readonly WhitespaceProgram program;
        readonly MethodSignatureBinding binding;
        readonly bool usesInput;
        readonly bool usesOutput;
        readonly StringBuilder builder = new();
        readonly int[] returnTargets;

        public MethodBodyEmitter(
            IMethodSymbol methodSymbol,
            WhitespaceProgram program,
            MethodSignatureBinding binding,
            bool usesInput,
            bool usesOutput)
        {
            this.methodSymbol = methodSymbol;
            this.program = program;
            this.binding = binding;
            this.usesInput = usesInput;
            this.usesOutput = usesOutput;
            returnTargets = program.Instructions
                .Select((instruction, index) => (instruction, index))
                .Where(static pair => pair.instruction.Kind == WhitespaceInstructionKind.Call)
                .Select(static pair => pair.index + 1)
                .Distinct()
                .OrderBy(static target => target)
                .ToArray();
        }

        public RuntimeFeatures Features { get; private set; } = RuntimeFeatures.None;

        bool IsAsyncReturnKind => binding.ReturnKind
            is MethodReturnKind.Task or MethodReturnKind.TaskInt32
            or MethodReturnKind.TaskString or MethodReturnKind.TaskNullableString
            or MethodReturnKind.ValueTask or MethodReturnKind.ValueTaskInt32
            or MethodReturnKind.ValueTaskString or MethodReturnKind.ValueTaskNullableString
            or MethodReturnKind.IAsyncEnumerableByte;

        // Asynchronous I/O is only awaited when the signature is
        // asynchronous; a Task-returning method whose program needs
        // no asynchronous I/O stays non-async and returns a completed
        // task, like the sibling generators.
        bool UsesAwait => IsAsyncReturnKind
            && ((usesInput && binding.InputKind is MethodInputKind.TextReader or MethodInputKind.PipeReader)
                || (usesOutput && binding.OutputKind is MethodOutputKind.TextWriter or MethodOutputKind.PipeWriter));

        public bool IsAsync => UsesAwait || binding.ReturnKind == MethodReturnKind.IAsyncEnumerableByte;

        string? LoggerExpression
        {
            get
            {
                if (binding.LoggerExpression is null || program.Instructions.Count == 0)
                    return null;
                var prefix = !methodSymbol.IsStatic && !binding.IsLoggerFromParameter ? "this." : string.Empty;
                return prefix + binding.LoggerExpression;
            }
        }

        public string Emit()
        {
            EmitSetup();
            for (var i = 0; i < program.Instructions.Count; i++)
                EmitInstruction(i, program.Instructions[i]);
            builder.Append(LabelIndent).AppendLine("__ws_End:");
            // A label needs a statement; void-like returns emit
            // nothing after it.
            Line(";");
            EmitReturn();
            return builder.ToString();
        }

        void Line(string code) => builder.Append(Indent).AppendLine(code);

        string Label(int index) => index >= program.Instructions.Count ? "__ws_End" : $"__ws_{index}";

        void EmitSetup()
        {
            Line($"var __wsStack = new global::System.Collections.Generic.List<{BigIntegerType}>();");
            Line($"var __wsHeap = new global::System.Collections.Generic.Dictionary<{BigIntegerType}, {BigIntegerType}>();");
            Line("var __wsCallStack = new global::System.Collections.Generic.List<int>();");

            var kinds = new HashSet<WhitespaceInstructionKind>(
                program.Instructions.Select(static instruction => instruction.Kind));
            if (kinds.Overlaps(new[]
                {
                    WhitespaceInstructionKind.Add, WhitespaceInstructionKind.Subtract,
                    WhitespaceInstructionKind.Multiply, WhitespaceInstructionKind.Divide,
                    WhitespaceInstructionKind.Modulo, WhitespaceInstructionKind.Store,
                    WhitespaceInstructionKind.Retrieve, WhitespaceInstructionKind.JumpIfZero,
                    WhitespaceInstructionKind.JumpIfNegative, WhitespaceInstructionKind.ReadChar,
                    WhitespaceInstructionKind.ReadNumber,
                }))
            {
                Line($"{BigIntegerType} __wsA;");
            }
            if (kinds.Overlaps(new[]
                {
                    WhitespaceInstructionKind.Add, WhitespaceInstructionKind.Subtract,
                    WhitespaceInstructionKind.Multiply, WhitespaceInstructionKind.Divide,
                    WhitespaceInstructionKind.Modulo, WhitespaceInstructionKind.Store,
                }))
            {
                Line($"{BigIntegerType} __wsB;");
            }
            if (usesOutput)
                Line("string __wsText;");
            if (kinds.Contains(WhitespaceInstructionKind.ReadNumber))
                Line("string? __wsLine;");
            if (kinds.Contains(WhitespaceInstructionKind.ReadChar))
                Line("int __wsRead;");
            if (kinds.Contains(WhitespaceInstructionKind.ReadChar) && UsesAwait)
                Line("var __wsBuffer = new char[1];");
            if (kinds.Contains(WhitespaceInstructionKind.Return) && returnTargets.Length > 0)
                Line("int __wsReturnAddress;");

            if (usesInput)
            {
                Line(binding.InputKind switch
                {
                    MethodInputKind.String =>
                        $"var __wsInput = new global::System.IO.StringReader({binding.InputExpression} ?? string.Empty);",
                    MethodInputKind.TextReader =>
                        $"var __wsInput = {binding.InputExpression} ?? global::System.IO.TextReader.Null;",
                    // PipeReader is the only remaining input kind when
                    // input is required (a missing input mechanism is
                    // WS0008 before emission). A null pipe reads as EOF.
                    _ =>
                        $"var __wsInput = {binding.InputExpression} is {{ }} __wsPipeReader ? new global::System.IO.StreamReader(__wsPipeReader.AsStream(), global::System.Text.Encoding.UTF8, false, 1024, true) : global::System.IO.TextReader.Null;",
                });
            }
            // A writer local exists only for writer parameters and
            // return-string kinds (the latter even when the program
            // never outputs, so the return statement can read it);
            // byte-sequence returns yield at each output instruction
            // and need no writer.
            if (binding.OutputKind == MethodOutputKind.ReturnString)
            {
                Line("var __wsOutput = new global::System.IO.StringWriter();");
            }
            else if (usesOutput && binding.OutputKind == MethodOutputKind.TextWriter)
            {
                Line($"var __wsOutput = {binding.OutputExpression} ?? global::System.IO.TextWriter.Null;");
            }
            else if (usesOutput && binding.OutputKind == MethodOutputKind.PipeWriter)
            {
                Line($"var __wsOutput = {binding.OutputExpression} is {{ }} __wsPipeWriter ? new global::System.IO.StreamWriter(__wsPipeWriter.AsStream(), global::System.Text.Encoding.UTF8, 1024, true) : global::System.IO.TextWriter.Null;");
            }
        }

        void EmitInstruction(int index, WhitespaceInstruction instruction)
        {
            builder.Append(LabelIndent).Append("__ws_").Append(index).AppendLine(":");
            Line($"// {index}: {instruction}");
            if (LoggerExpression is { } logger)
            {
                Features |= RuntimeFeatures.LogInstruction;
                Line($"{RuntimeType}.LogInstruction({logger}, {index}, \"{instruction.CommandName}\", __wsStack.Count);");
            }
            if (binding.CancellationTokenName is not null)
                Line($"{binding.CancellationTokenName}.ThrowIfCancellationRequested();");

            var next = Label(index + 1);
            switch (instruction.Kind)
            {
                case WhitespaceInstructionKind.Push:
                    Line($"__wsStack.Add({BigIntegerLiteral(instruction.Number!.Value)});");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Duplicate:
                    Require(1, instruction);
                    Line("__wsStack.Add(__wsStack[__wsStack.Count - 1]);");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Copy:
                    Features |= RuntimeFeatures.CopyValue;
                    Line($"__wsStack.Add({RuntimeType}.CopyValue(__wsStack, {BigIntegerLiteral(instruction.Number!.Value)}));");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Swap:
                    Require(2, instruction);
                    Line("(__wsStack[__wsStack.Count - 1], __wsStack[__wsStack.Count - 2]) = (__wsStack[__wsStack.Count - 2], __wsStack[__wsStack.Count - 1]);");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Discard:
                    Require(1, instruction);
                    Line("__wsStack.RemoveAt(__wsStack.Count - 1);");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Slide:
                    Features |= RuntimeFeatures.Slide | RuntimeFeatures.Require;
                    Line($"{RuntimeType}.Slide(__wsStack, {BigIntegerLiteral(instruction.Number!.Value)});");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Add:
                case WhitespaceInstructionKind.Subtract:
                case WhitespaceInstructionKind.Multiply:
                case WhitespaceInstructionKind.Divide:
                case WhitespaceInstructionKind.Modulo:
                    Require(2, instruction);
                    Pop("__wsB");
                    Pop("__wsA");
                    Line(instruction.Kind switch
                    {
                        WhitespaceInstructionKind.Add => "__wsStack.Add(__wsA + __wsB);",
                        WhitespaceInstructionKind.Subtract => "__wsStack.Add(__wsA - __wsB);",
                        WhitespaceInstructionKind.Multiply => "__wsStack.Add(__wsA * __wsB);",
                        WhitespaceInstructionKind.Divide => DivideCall(),
                        _ => ModuloCall(),
                    });
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Store:
                    Require(2, instruction);
                    Pop("__wsB");
                    Pop("__wsA");
                    Line("__wsHeap[__wsA] = __wsB;");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Retrieve:
                    Require(1, instruction);
                    Line($"__wsStack[__wsStack.Count - 1] = __wsHeap.TryGetValue(__wsStack[__wsStack.Count - 1], out __wsA) ? __wsA : {BigIntegerType}.Zero;");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Mark:
                default:
                    // The parser only produces the 24 defined
                    // kinds; an unknown kind would fall through to
                    // the next instruction, exactly like a mark.
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Call:
                    Line($"__wsCallStack.Add({index + 1});");
                    Line($"goto {Label(instruction.TargetIndex!.Value)};");
                    break;
                case WhitespaceInstructionKind.Jump:
                    Line($"goto {Label(instruction.TargetIndex!.Value)};");
                    break;
                case WhitespaceInstructionKind.JumpIfZero:
                case WhitespaceInstructionKind.JumpIfNegative:
                    Require(1, instruction);
                    Pop("__wsA");
                    Line(instruction.Kind == WhitespaceInstructionKind.JumpIfZero
                        ? $"if (__wsA.IsZero) goto {Label(instruction.TargetIndex!.Value)};"
                        : $"if (__wsA.Sign < 0) goto {Label(instruction.TargetIndex!.Value)};");
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.Return:
                    EmitReturnInstruction();
                    break;
                case WhitespaceInstructionKind.End:
                    Line("goto __ws_End;");
                    break;
                case WhitespaceInstructionKind.OutputChar:
                    Require(1, instruction);
                    Features |= RuntimeFeatures.OutputCharText | RuntimeFeatures.Pop;
                    Line($"__wsText = {RuntimeType}.OutputCharText({RuntimeType}.Pop(__wsStack));");
                    EmitWrite();
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.OutputNumber:
                    Require(1, instruction);
                    Features |= RuntimeFeatures.Pop;
                    Line($"__wsText = {RuntimeType}.Pop(__wsStack).ToString(global::System.Globalization.CultureInfo.InvariantCulture) + global::System.Environment.NewLine;");
                    EmitWrite();
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.ReadChar:
                    Require(1, instruction);
                    Pop("__wsA");
                    if (UsesAwait)
                    {
                        Line("__wsRead = await __wsInput.ReadAsync(__wsBuffer, 0, 1);");
                        Line($"__wsHeap[__wsA] = __wsRead == 0 ? {BigIntegerType}.Zero : new {BigIntegerType}(__wsBuffer[0]);");
                    }
                    else
                    {
                        Line("__wsRead = __wsInput.Read();");
                        Line($"__wsHeap[__wsA] = __wsRead < 0 ? {BigIntegerType}.Zero : new {BigIntegerType}(__wsRead);");
                    }
                    Line($"goto {next};");
                    break;
                case WhitespaceInstructionKind.ReadNumber:
                    Require(1, instruction);
                    Pop("__wsA");
                    Line(UsesAwait
                        ? "__wsLine = await __wsInput.ReadLineAsync();"
                        : "__wsLine = __wsInput.ReadLine();");
                    Features |= RuntimeFeatures.ParseInputNumber;
                    Line($"__wsHeap[__wsA] = {RuntimeType}.ParseInputNumber(__wsLine);");
                    Line($"goto {next};");
                    break;
            }
        }

        string DivideCall()
        {
            Features |= RuntimeFeatures.Divide;
            return $"__wsStack.Add({RuntimeType}.Divide(__wsA, __wsB));";
        }

        string ModuloCall()
        {
            Features |= RuntimeFeatures.Modulo;
            return $"__wsStack.Add({RuntimeType}.Modulo(__wsA, __wsB));";
        }

        void Require(int count, WhitespaceInstruction instruction)
        {
            Features |= RuntimeFeatures.Require;
            Line($"{RuntimeType}.Require(__wsStack, {count}, \"{instruction.CommandName}\");");
        }

        void Pop(string variable)
        {
            Features |= RuntimeFeatures.Pop;
            Line($"{variable} = {RuntimeType}.Pop(__wsStack);");
        }

        void EmitWrite()
        {
            switch (binding.OutputKind)
            {
                case MethodOutputKind.ReturnIEnumerable:
                case MethodOutputKind.ReturnIAsyncEnumerable:
                    Line("foreach (var __wsByte in global::System.Text.Encoding.UTF8.GetBytes(__wsText))");
                    builder.Append(Indent).Append("    ").AppendLine("yield return __wsByte;");
                    break;
                case MethodOutputKind.TextWriter:
                case MethodOutputKind.PipeWriter:
                    if (UsesAwait)
                    {
                        Line("await __wsOutput.WriteAsync(__wsText);");
                        Line("await __wsOutput.FlushAsync();");
                    }
                    else
                    {
                        Line("__wsOutput.Write(__wsText);");
                        Line("__wsOutput.Flush();");
                    }
                    break;
                default:
                    // Return-string kinds collect into the StringWriter
                    // set up in EmitSetup; no flush is needed.
                    Line("__wsOutput.Write(__wsText);");
                    break;
            }
        }

        void EmitReturnInstruction()
        {
            if (returnTargets.Length == 0)
            {
                // No call instruction exists, so the call stack is
                // statically empty and return always fails, matching
                // the Processor.
                Line("throw new global::System.InvalidOperationException(\"Return with an empty call stack.\");");
                return;
            }
            Features |= RuntimeFeatures.PopReturnAddress;
            Line($"__wsReturnAddress = {RuntimeType}.PopReturnAddress(__wsCallStack);");
            // Dispatch by if/goto with the last target as the else
            // arm, so no unreachable fallback line is emitted.
            for (var i = 0; i < returnTargets.Length - 1; i++)
                Line($"if (__wsReturnAddress == {returnTargets[i]}) goto {Label(returnTargets[i])};");
            Line($"goto {Label(returnTargets[returnTargets.Length - 1])};");
        }

        void EmitReturn()
        {
            switch (binding.ReturnKind)
            {
                case MethodReturnKind.Void:
                default:
                    // Invalid return kinds are WS0002 before
                    // emission, so the default merges with Void.
                    break;
                case MethodReturnKind.Int32:
                    Line("return 0;");
                    break;
                case MethodReturnKind.String:
                case MethodReturnKind.NullableString:
                    Line("return __wsOutput.ToString();");
                    break;
                case MethodReturnKind.Task:
                    if (!UsesAwait)
                        Line("return global::System.Threading.Tasks.Task.CompletedTask;");
                    break;
                case MethodReturnKind.TaskInt32:
                    Line(UsesAwait
                        ? "return 0;"
                        : "return global::System.Threading.Tasks.Task.FromResult(0);");
                    break;
                case MethodReturnKind.TaskString:
                    Line(UsesAwait
                        ? "return __wsOutput.ToString();"
                        : "return global::System.Threading.Tasks.Task.FromResult(__wsOutput.ToString());");
                    break;
                case MethodReturnKind.TaskNullableString:
                    Line(UsesAwait
                        ? "return __wsOutput.ToString();"
                        : "return global::System.Threading.Tasks.Task.FromResult<string?>(__wsOutput.ToString());");
                    break;
                case MethodReturnKind.ValueTask:
                    if (!UsesAwait)
                        Line("return default;");
                    break;
                case MethodReturnKind.ValueTaskInt32:
                    Line(UsesAwait
                        ? "return 0;"
                        : "return new global::System.Threading.Tasks.ValueTask<int>(0);");
                    break;
                case MethodReturnKind.ValueTaskString:
                    Line(UsesAwait
                        ? "return __wsOutput.ToString();"
                        : "return new global::System.Threading.Tasks.ValueTask<string>(__wsOutput.ToString());");
                    break;
                case MethodReturnKind.ValueTaskNullableString:
                    Line(UsesAwait
                        ? "return __wsOutput.ToString();"
                        : "return new global::System.Threading.Tasks.ValueTask<string?>(__wsOutput.ToString());");
                    break;
                case MethodReturnKind.IEnumerableByte:
                case MethodReturnKind.IAsyncEnumerableByte:
                    Line("yield break;");
                    break;
            }
        }
    }

    static string EmitRuntime(RuntimeFeatures features)
    {
        var builder = new StringBuilder();
        builder.AppendLine("namespace Esolang.Whitespace.__Generated {");
        builder.Append("    ").AppendLine(GeneratedCodeAttributeSource);
        builder.AppendLine("    [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        builder.AppendLine("    internal static class WhitespaceRuntime");
        builder.AppendLine("    {");

        if (features.HasFlag(RuntimeFeatures.Require))
        {
            builder.AppendLine($$"""
                        public static void Require(global::System.Collections.Generic.List<{{BigIntegerType}}> stack, int count, string command)
                        {
                            if (stack.Count < count)
                                throw new global::System.InvalidOperationException($"Stack underflow: {command} needs {count} value(s), stack depth is {stack.Count}.");
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.Pop))
        {
            builder.AppendLine($$"""
                        public static {{BigIntegerType}} Pop(global::System.Collections.Generic.List<{{BigIntegerType}}> stack)
                        {
                            var value = stack[stack.Count - 1];
                            stack.RemoveAt(stack.Count - 1);
                            return value;
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.CopyValue))
        {
            builder.AppendLine($$"""
                        public static {{BigIntegerType}} CopyValue(global::System.Collections.Generic.List<{{BigIntegerType}}> stack, {{BigIntegerType}} index)
                        {
                            if (index.Sign < 0 || index >= stack.Count)
                                throw new global::System.InvalidOperationException($"Copy index {index} is outside the stack depth {stack.Count}.");
                            return stack[stack.Count - 1 - (int)index];
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.Slide))
        {
            builder.AppendLine($$"""
                        public static void Slide(global::System.Collections.Generic.List<{{BigIntegerType}}> stack, {{BigIntegerType}} count)
                        {
                            Require(stack, 1, "slide");
                            if (count.Sign < 0 || count > stack.Count - 1)
                                throw new global::System.InvalidOperationException($"Slide count {count} is outside the stack depth {stack.Count}.");
                            stack.RemoveRange(stack.Count - 1 - (int)count, (int)count);
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.Divide))
        {
            builder.AppendLine($$"""
                        public static {{BigIntegerType}} Divide({{BigIntegerType}} a, {{BigIntegerType}} b)
                        {
                            if (b.IsZero)
                                throw new global::System.InvalidOperationException("Division by zero.");
                            var quotient = {{BigIntegerType}}.DivRem(a, b, out var remainder);
                            // Floor direction, matching the Processor.
                            if (!remainder.IsZero && (remainder.Sign < 0) != (b.Sign < 0))
                                quotient -= {{BigIntegerType}}.One;
                            return quotient;
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.Modulo))
        {
            builder.AppendLine($$"""
                        public static {{BigIntegerType}} Modulo({{BigIntegerType}} a, {{BigIntegerType}} b)
                        {
                            if (b.IsZero)
                                throw new global::System.InvalidOperationException("Modulo by zero.");
                            {{BigIntegerType}}.DivRem(a, b, out var remainder);
                            // Floor direction, matching the Processor.
                            if (!remainder.IsZero && (remainder.Sign < 0) != (b.Sign < 0))
                                remainder += b;
                            return remainder;
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.PopReturnAddress))
        {
            builder.AppendLine("""
                        public static int PopReturnAddress(global::System.Collections.Generic.List<int> callStack)
                        {
                            if (callStack.Count == 0)
                                throw new global::System.InvalidOperationException("Return with an empty call stack.");
                            var address = callStack[callStack.Count - 1];
                            callStack.RemoveAt(callStack.Count - 1);
                            return address;
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.OutputCharText))
        {
            builder.AppendLine($$"""
                        public static string OutputCharText({{BigIntegerType}} value)
                        {
                            if (value.Sign < 0 || value > 0x10FFFF)
                                throw new global::System.InvalidOperationException($"Output character {value} is outside the Unicode range.");
                            return char.ConvertFromUtf32((int)value);
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.ParseInputNumber))
        {
            builder.AppendLine($$"""
                        public static {{BigIntegerType}} ParseInputNumber(string? line)
                        {
                            var text = (line ?? string.Empty).Trim();
                            if (text.Length == 0)
                                return {{BigIntegerType}}.Zero;
                            if (!{{BigIntegerType}}.TryParse(text, global::System.Globalization.NumberStyles.Integer, global::System.Globalization.CultureInfo.InvariantCulture, out var value))
                                throw new global::System.InvalidOperationException($"Input '{text}' is not a decimal integer.");
                            return value;
                        }
                """);
        }
        if (features.HasFlag(RuntimeFeatures.LogInstruction))
        {
            builder.AppendLine("""
                        private static readonly global::System.Action<global::Microsoft.Extensions.Logging.ILogger, int, string, int, global::System.Exception?> ExecutingInstruction =
                            global::Microsoft.Extensions.Logging.LoggerMessage.Define<int, string, int>(
                                global::Microsoft.Extensions.Logging.LogLevel.Trace,
                                new global::Microsoft.Extensions.Logging.EventId(1, "ExecutingInstruction"),
                                "IP {IP}: {Command} [StackDepth: {StackDepth}]");

                        public static void LogInstruction(global::Microsoft.Extensions.Logging.ILogger? logger, int ip, string command, int stackDepth)
                        {
                            if (logger is null || !logger.IsEnabled(global::Microsoft.Extensions.Logging.LogLevel.Trace)) return;
                            ExecutingInstruction(logger, ip, command, stackDepth, null);
                        }
                """);
        }

        builder.AppendLine("    }");
        builder.Append('}');
        return builder.ToString();
    }
}
