using Esolang.Whitespace.Processor;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Esolang.Whitespace.Interpreter.Step;

/// <summary>
/// Source-generated JSON metadata for step/run results (Native AOT
/// safe), shared by the CLI and the MCP server.
/// </summary>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(WhitespaceRunResult))]
[JsonSerializable(typeof(WhitespaceStepResult))]
[JsonSerializable(typeof(WhitespaceStepState))]
[JsonSerializable(typeof(WhitespaceStepLastStep))]
[JsonSerializable(typeof(WhitespaceStepHeapEntry))]
[JsonSerializable(typeof(WhitespaceStepWaitingForInput))]
[JsonSerializable(typeof(WhitespaceStateResult))]
[JsonSerializable(typeof(WhitespaceStateJsonDocument))]
[JsonSerializable(typeof(WhitespaceStateJsonMachineState))]
sealed partial class WhitespaceStepJsonContext : JsonSerializerContext;
