using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// Checks the arguments of a tool call before the tool runs. The SDK leaves out arguments the tool does not have, so a
/// misspelled seed would generate another level than asked for, and it does not tell what is wrong with a missing or mistyped one.
/// </summary>
public static class ToolArgumentCheck
{
  /// <summary>
  /// Wraps the handler of tool calls: a call with bad arguments is answered with the reason and does not reach the tool.
  /// </summary>
  /// <param name="next">Handler that runs the tool.</param>
  /// <returns>Handler with the check.</returns>
  public static McpRequestHandler<CallToolRequestParams, CallToolResult> Filter(McpRequestHandler<CallToolRequestParams, CallToolResult> next) =>
    (context, cancellationToken) =>
    {
      // An unknown tool is refused by the SDK.
      if (context.MatchedPrimitive is McpServerTool tool
          && FindProblem(tool.ProtocolTool.InputSchema, context.Params?.Arguments) is { } problem)
      {
        return ValueTask.FromResult(new CallToolResult
        {
          IsError = true,
          Content = [new TextContentBlock { Text = $"'{tool.ProtocolTool.Name}' was not called: {problem}" }],
        });
      }
      return next(context, cancellationToken);
    };

  /// <summary>
  /// Finds what is wrong with the arguments of a call.
  /// </summary>
  /// <param name="inputSchema">JSON schema of the tool's arguments.</param>
  /// <param name="arguments">Arguments; null for none.</param>
  /// <returns>Problem, as a sentence that names the argument; null when there is none.</returns>
  public static string? FindProblem(JsonElement inputSchema, IEnumerable<KeyValuePair<string, JsonElement>>? arguments)
  {
    Dictionary<string, JsonElement> known = inputSchema.TryGetProperty("properties", out JsonElement properties)
      ? properties.EnumerateObject().ToDictionary(property => property.Name, property => property.Value)
      : [];
    var given = new HashSet<string>();
    foreach ((string name, JsonElement value) in arguments ?? [])
    {
      if (!known.TryGetValue(name, out JsonElement schema))
        return $"unknown argument '{name}'. It takes {(known.Count > 0 ? string.Join(", ", known.Keys) : "no arguments")}.";

      string[] types = TypesOf(schema);
      if (types.Length > 0 && !types.Any(type => IsOfType(value, type)))
        return $"argument '{name}' must be {string.Join(" or ", types.Where(type => type != "null").Select(Describe))}, got {value.GetRawText()}.";
      given.Add(name);
    }

    if (!inputSchema.TryGetProperty("required", out JsonElement required)) return null;
    string? missing = required.EnumerateArray().Select(name => name.GetString()).FirstOrDefault(name => name != null && !given.Contains(name));
    return missing == null ? null : $"argument '{missing}' is required.";
  }

  /// <summary>
  /// Reads the types an argument may have.
  /// </summary>
  /// <param name="schema">Schema of the argument.</param>
  /// <returns>Names of JSON schema types; empty when the schema does not tell.</returns>
  private static string[] TypesOf(JsonElement schema)
  {
    if (schema.ValueKind != JsonValueKind.Object || !schema.TryGetProperty("type", out JsonElement type)) return [];
    return type.ValueKind == JsonValueKind.Array
      ? type.EnumerateArray().Select(item => item.GetString() ?? string.Empty).ToArray()
      : [type.GetString() ?? string.Empty];
  }

  /// <summary>
  /// Tells whether the SDK can convert a value to a type. It takes numbers written as text, too.
  /// </summary>
  /// <param name="value">Value.</param>
  /// <param name="type">Name of the JSON schema type.</param>
  /// <returns>True when it can, or when the type is none that the tools use.</returns>
  private static bool IsOfType(JsonElement value, string type) => type switch
  {
    "null" => value.ValueKind == JsonValueKind.Null,
    "string" => value.ValueKind == JsonValueKind.String,
    "boolean" => value.ValueKind is JsonValueKind.True or JsonValueKind.False,
    "integer" => NumberOf(value) is { } number && number.TryGetInt32(out _),
    "number" => NumberOf(value) is { } number && number.TryGetSingle(out float single) && float.IsFinite(single),
    _ => true,
  };

  /// <summary>
  /// Reads a number, also one written as text.
  /// </summary>
  /// <param name="value">Value.</param>
  /// <returns>Number; null when it is none.</returns>
  private static JsonElement? NumberOf(JsonElement value)
  {
    if (value.ValueKind == JsonValueKind.Number) return value;
    if (value.ValueKind != JsonValueKind.String) return null;
    try
    {
      using JsonDocument parsed = JsonDocument.Parse(value.GetString() ?? string.Empty);
      return parsed.RootElement.ValueKind == JsonValueKind.Number ? parsed.RootElement.Clone() : null;
    }
    catch (JsonException)
    {
      return null; // any other text
    }
  }

  /// <summary>
  /// Puts a type into words for the message.
  /// </summary>
  /// <param name="type">Name of the JSON schema type.</param>
  /// <returns>Words, for example <c>a number</c>.</returns>
  private static string Describe(string type) => type switch
  {
    "string" => "a text",
    "boolean" => "true or false",
    "integer" => "a whole number",
    "number" => "a number",
    _ => type,
  };
}
