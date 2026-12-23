using System.Text.Json;
using LostInLimbo.LevelEditor.Mcp.Inspect;
using ModelContextProtocol.Server;

namespace LostInLimbo.LevelEditor.Mcp.Tests.Inspect;

/// <summary>
/// Tests for <see cref="ToolArgumentCheck"/> with the schemas the SDK makes for the real tools.
/// </summary>
public sealed class ToolArgumentCheckTests : IDisposable
{
  /// <summary>Client; nothing is sent.</summary>
  private readonly EditorInspectClient _client = new(new Uri("http://localhost:47811/"), new FakeHttpHandler());

  /// <inheritdoc />
  public void Dispose() => _client.Dispose();

  /// <summary>
  /// Checks a call.
  /// </summary>
  /// <param name="tool">Method of the tool.</param>
  /// <param name="arguments">Arguments as a JSON object; null for none.</param>
  /// <returns>Problem; null when there is none.</returns>
  private static string? Check(Delegate tool, string? arguments) => ToolArgumentCheck.FindProblem(
    McpServerTool.Create(tool).ProtocolTool.InputSchema,
    arguments == null ? null : JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(arguments));

  /// <summary>
  /// Arguments the SDK can convert pass, and so do missing optional ones; whether a value makes sense is up to the editor.
  /// </summary>
  [Theory]
  [InlineData(null)]
  [InlineData("{}")]
  [InlineData("""{"seed":"7","difficulty":5,"manyThemes":true}""")]
  [InlineData("""{"seed":null,"difficulty":null}""")] // null is the same as left out
  [InlineData("""{"difficulty":"5"}""")] // the SDK converts it
  [InlineData("""{"seed":""}""")] // the editor's business
  public void UsableArguments_NoProblem(string? arguments)
  {
    // Act + Assert: No problem is found.
    Assert.Null(Check(new GenerationTools(_client).Start, arguments));
  }

  /// <summary>
  /// An unknown argument, or one of the wrong type, is named together with the reason.
  /// </summary>
  [Theory]
  [InlineData("""{"sede":"7"}""", "unknown argument 'sede'", "seed, ")]
  [InlineData("""{"Seed":"7"}""", "unknown argument 'Seed'", "seed, ")] // the SDK tells case apart
  [InlineData("""{"cancellationToken":"7"}""", "unknown argument 'cancellationToken'", "seed, ")]
  [InlineData("""{"seed":7}""", "'seed' must be a text", "got 7")]
  [InlineData("""{"difficulty":"hard"}""", "'difficulty' must be a whole number", "hard")]
  [InlineData("""{"difficulty":2.5}""", "'difficulty' must be a whole number", "2.5")]
  [InlineData("""{"difficulty":99999999999}""", "'difficulty' must be a whole number", "99999999999")]
  [InlineData("""{"manyThemes":"true"}""", "'manyThemes' must be true or false", "true")]
  public void BadArgument_NamedWithReason(string arguments, string problem, string detail)
  {
    // Act
    string? found = Check(new GenerationTools(_client).Start, arguments);

    // Assert: The message names the argument and says what is known or what was given.
    Assert.Contains(problem, found);
    Assert.Contains(detail, found);
  }

  /// <summary>
  /// A required argument that is missing is named; null is not taken for a value.
  /// </summary>
  [Fact]
  public void MissingArgument_Named()
  {
    // Act + Assert: Only the missing one; null does not count for a required one.
    var tools = new WorldInspectTools(_client);
    Assert.Contains("'cell' is required", Check(tools.MapCell, """{"space":1}"""));
    Assert.Contains("'cell' must be a text", Check(tools.MapCell, """{"space":1,"cell":null}"""));
    Assert.Contains("'space' is required", Check(tools.MapCell, null));
  }

  /// <summary>
  /// A tool without arguments accepts none.
  /// </summary>
  [Fact]
  public void ToolWithoutArguments_TakesNone()
  {
    // Act + Assert: Nothing given is fine; anything given is refused.
    Assert.Null(Check(new FormsTools(_client).Forms, "{}"));
    Assert.Contains("no arguments", Check(new FormsTools(_client).Forms, """{"seed":"7"}"""));
  }
}
