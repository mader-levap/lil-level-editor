using System.Reflection;
using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Mcp.Inspect;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using ModelContextProtocol.Server;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for the rules that all routes of the inspection areas share (<see cref="InspectActions"/>, <see cref="InspectGate"/>,
/// <see cref="InspectRoute"/>). They go over the list of routes, so a new route cannot be forgotten.
/// </summary>
public sealed class InspectActionsTests
{
  /// <summary>Valid parameters of the routes that need some. A new route with required parameters has to be added.</summary>
  private static readonly Dictionary<string, (string Name, string Value)[]> RequiredParameters = new()
  {
    ["export"] = [("path", @"C:\none\a.lilmap")],
    ["import"] = [("path", @"C:\a.lilmap")],
    ["generation/loop"] = [("on", "true")],
    ["dialog/answer"] = [("id", "1"), ("answer", "confirm")],
    ["menu/open"] = [("page", "Options")],
    ["set-view"] = [("debugOverlay", "true")],
    ["set-leaves"] = [("open", "1")],
    ["set-options"] = [("vSync", "false")],
    ["set-camera"] = [("yaw", "10")],
    ["camera/views"] = [("kind", "entities"), ("id", "1")],
    ["set-forms"] = [("seed", "a")],
    ["machinima/select"] = [("file", "a.json")],
    ["machinima/delete"] = [("file", "a.json")],
    ["show-overlay"] = [("overlay", "LevelInfo")],
    ["set-graph-view"] = [("fit", "true")],
    ["graph-view/move-node"] = [("id", FakeGraphView.FirstNode.ToString()), ("position", "1,2")],
  };

  /// <summary>Changing routes that work while the main menu or a dialog is open.</summary>
  private static readonly string[] PossibleWhileModal = ["export", "dialog/answer", "menu/close", "machinima/stop", "window/restore"];

  /// <summary>Changing routes that work while a machinima plays.</summary>
  private static readonly string[] PossibleWhilePlaying = ["export", "dialog/answer", "menu/close", "machinima/stop", "window/restore"];

  /// <summary>Tools whose name does not follow from their route.</summary>
  private static readonly Dictionary<string, string> OtherToolNames = new() { ["export"] = "export_world", ["import"] = "import_world" };

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test, with all areas.</summary>
  private readonly InspectActions _actions;

  /// <summary>
  /// Creates the handler over the fake editor.
  /// </summary>
  public InspectActionsTests()
  {
    var levelGen = new FakeLevelGenService();
    _actions = InspectActions.Create(_editor.Gate, () => InspectSnapshot.Take(levelGen, _editor.Camera), _editor.Host);
  }

  /// <summary>Names of the routes that change something.</summary>
  public static TheoryData<string> ChangingRoutes => new(InspectActions.Routes
    .Where(route => route.Method == InspectRequestGuard.WriteMethod).Select(route => route.Name));

  /// <summary>Names of all routes of the areas.</summary>
  public static TheoryData<string> AllRoutes => new(InspectActions.Routes.Select(route => route.Name));

  /// <summary>
  /// Sends a request with valid parameters.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <returns>Answer.</returns>
  private Task<InspectResponse> Send(string route) => _editor.Send(_actions, route, RequiredParameters.GetValueOrDefault(route) ?? []);

  /// <summary>
  /// Gets the message of a refused request.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <returns>Message; empty for a request that was not refused.</returns>
  private static string ErrorOf(InspectResponse response) =>
    response.StatusCode == InspectResponse.Ok ? string.Empty : JsonDocument.Parse(response.Json).RootElement.GetProperty("error").GetString() ?? string.Empty;

  /// <summary>
  /// While the main menu or a dialog is open, a route that changes something is refused, unless it is listed as possible.
  /// </summary>
  [Theory]
  [MemberData(nameof(ChangingRoutes))]
  public async Task ModalOpen_ChangeRefusedUnlessListed(string route)
  {
    // Arrange
    _editor.IsModalOpen = true;

    // Act
    InspectResponse answer = await Send(route);

    // Assert: Refused with the way out, or not for this reason.
    bool refused = answer.StatusCode == InspectResponse.Conflict && ErrorOf(answer).Contains("menu/close");
    Assert.True(refused != PossibleWhileModal.Contains(route), $"{route}: {answer.StatusCode} {answer.Json}");
  }

  /// <summary>
  /// While a machinima plays, a route that changes something is refused, unless it is listed as possible.
  /// </summary>
  [Theory]
  [MemberData(nameof(ChangingRoutes))]
  public async Task MachinimaPlays_ChangeRefusedUnlessListed(string route)
  {
    // Arrange
    _editor.IsPlaying = true;

    // Act
    InspectResponse answer = await Send(route);

    // Assert: Refused with the way out, or not for this reason.
    bool refused = answer.StatusCode == InspectResponse.Conflict && ErrorOf(answer).Contains("machinima/stop");
    Assert.True(refused != PossibleWhilePlaying.Contains(route), $"{route}: {answer.StatusCode} {answer.Json}");
  }

  /// <summary>
  /// Until the UI exists, no route of the areas answers, and the caller learns that the editor is still loading.
  /// </summary>
  [Theory]
  [MemberData(nameof(AllRoutes))]
  public async Task NoUiYet_IsUnavailable(string route)
  {
    // Arrange
    _editor.HasUi = false;

    // Act
    InspectResponse answer = await Send(route);

    // Assert: Unavailable, not a wrong request.
    Assert.True(answer.StatusCode == InspectResponse.Unavailable, $"{route}: {answer.StatusCode} {answer.Json}");
    Assert.Contains("loading", ErrorOf(answer));
  }

  /// <summary>
  /// A parameter a route doesn't know is refused and nothing happens, or a typing mistake would go unnoticed.
  /// </summary>
  [Theory]
  [MemberData(nameof(AllRoutes))]
  public async Task UnknownParameter_IsBadRequest(string route)
  {
    // Arrange
    InspectCamera? camera = _editor.Camera;

    // Act: A parameter no route has, besides the valid ones.
    InspectResponse answer = await _editor.Send(_actions, route, [.. RequiredParameters.GetValueOrDefault(route) ?? [], ("sede", "1")]);

    // Assert: Refused before anything happened.
    Assert.Equal(InspectResponse.BadRequest, answer.StatusCode);
    Assert.Contains("sede", ErrorOf(answer));
    Assert.Empty(_editor.LevelGen.Commands);
    Assert.Empty(_editor.LevelGen.Imports);
    Assert.Empty(_editor.LevelGen.Exports);
    Assert.Empty(_editor.Ui.Calls);
    Assert.False(_editor.LevelReal.DebugOverlayVisible);
    Assert.Empty(_editor.LevelGen.OptionChanges);
    Assert.Equal(camera, _editor.Camera);
    Assert.Empty(_editor.LevelReal.Frames);
    Assert.Empty(_editor.LevelGen.FormChanges);
    Assert.Equal(0, _editor.LevelGen.LogClears);
    Assert.False(_editor.IsPlaying);
    Assert.Equal(0, _editor.Quits);
    Assert.Empty(_editor.Ui.GraphView!.Calls);
  }

  /// <summary>
  /// An unknown route is not taken by any area.
  /// </summary>
  [Fact]
  public async Task UnknownRoute_IsNotFound()
  {
    // Act + Assert: Neither handled nor answered.
    Assert.False(_actions.Handles("nope"));
    Assert.Equal(InspectResponse.NotFound, (await Send("nope")).StatusCode);
  }

  /// <summary>
  /// Every route of the static list has an area that handles it.
  /// </summary>
  [Fact]
  public void EveryListedRoute_IsHandled()
  {
    // Act + Assert: The static list (help, HTTP methods) and the areas agree.
    Assert.All(InspectActions.Routes, route => Assert.True(_actions.Handles(route.Name), route.Name));
  }

  /// <summary>
  /// Every route can be reached through the MCP server, and the server knows which ones only read.
  /// </summary>
  [Fact]
  public void EveryRoute_HasItsMcpTool()
  {
    // Arrange: Tools by name.
    Dictionary<string, McpServerToolAttribute> tools = typeof(EditorInspectClient).Assembly.GetTypes()
      .SelectMany(type => type.GetMethods()).Select(method => method.GetCustomAttribute<McpServerToolAttribute>())
      .OfType<McpServerToolAttribute>().ToDictionary(tool => tool.Name ?? string.Empty);

    // Act: The tool of each route; the help is for people.
    List<(DatInspectRoute Route, string Tool)> expected = WorldInspector.Routes.Where(route => route.Route != "help")
      .Select(route => (route, OtherToolNames.GetValueOrDefault(route.Route) ?? route.Route.Replace('/', '_').Replace('-', '_'))).ToList();

    // Assert: One tool per route, and it tells correctly whether it only reads.
    Assert.Equal(expected.Select(pair => pair.Tool).Order(), tools.Keys.Order());
    Assert.All(expected, pair => Assert.True(
      tools[pair.Tool].ReadOnly == (pair.Route.Method == InspectRequestGuard.ReadMethod), $"{pair.Tool}: ReadOnly is wrong."));
  }

  /// <summary>
  /// The MCP tools offer exactly the parameters of their routes.
  /// </summary>
  [Fact]
  public void EveryTool_TakesTheParametersOfItsRoute()
  {
    // Arrange: Parameters of the tools by tool name.
    Dictionary<string, string> tools = typeof(EditorInspectClient).Assembly.GetTypes().SelectMany(type => type.GetMethods())
      .Where(method => method.GetCustomAttribute<McpServerToolAttribute>() != null)
      .ToDictionary(method => method.GetCustomAttribute<McpServerToolAttribute>()!.Name ?? string.Empty,
                    method => string.Join(", ", method.GetParameters()
                      .Where(parameter => parameter.ParameterType != typeof(CancellationToken)).Select(parameter => parameter.Name).Order()));

    // Act + Assert: The same names on both sides, so nothing the editor can do is out of reach.
    Assert.All(WorldInspector.Routes.Where(route => route.Route != "help"), route =>
    {
      string tool = OtherToolNames.GetValueOrDefault(route.Route) ?? route.Route.Replace('/', '_').Replace('-', '_');
      Assert.Equal(string.Join(", ", (route.Parameters?.Split(", ") ?? []).Order()), tools[tool]);
    });
  }
}
