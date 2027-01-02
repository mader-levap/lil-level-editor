using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Theme;
using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Main;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Headless tests for <see cref="WorldInspector"/> on a small world written through the library's public map editor.
/// </summary>
public sealed class WorldInspectorTests
{
  /// <summary>Graph node realized by the test area.</summary>
  private static readonly Guid NodeA = Guid.Parse("0000000a-0000-0000-0000-000000000000");

  /// <summary>Second graph node.</summary>
  private static readonly Guid NodeB = Guid.Parse("0000000b-0000-0000-0000-000000000000");

  /// <summary>Edge between the two nodes.</summary>
  private static readonly Guid EdgeAb = Guid.Parse("000000ab-0000-0000-0000-000000000000");

  /// <summary>Cell owned by the test area, with a boundary on its −X face.</summary>
  private static readonly LilPoint OwnedCell = new(1, 0, 0);

  /// <summary>Asset key of the test piece.</summary>
  private const string PieceKey = "test.piece";

  #region Fixtures

  /// <summary>
  /// A world with two linked graph nodes and one space: two solid cells at (0..1, 0, 0), the second owned by area 1
  /// (theme "home", tag "f.bathroom", realizes <see cref="NodeA"/>) and walled on its −X face; a removed area 2; one piece.
  /// </summary>
  /// <returns>World.</returns>
  private static LilWorld BuildWorld()
  {
    var editor = new LevelMapEditor(new LilMap(), worldSeed: 1);
    int space = editor.AddSpace();
    int area = editor.AddArea(new LilAreaSpec { SpaceId = space, Theme = "home", Tags = ["f.bathroom"], GraphNodeIds = [NodeA] });
    int removedArea = editor.AddArea(new LilAreaSpec { SpaceId = space });
    editor.RemoveArea(removedArea);

    // Revision 1: the written chunk gets stamped with it, as during generation.
    editor.BeginRevision();
    editor.FillCells(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(2, 1, 1)), LilCell.Solid());
    editor.SetOwner(space, OwnedCell, area);
    ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = 0.1f });
    editor.SetFace(space, new LilFaceRef(OwnedCell, EnDimension.X), new LilFace(wall, 0, 0, 0));
    editor.AddPiece(new LilPieceSpec
    {
      Key = PieceKey,
      SpaceId = space,
      Position = new NumVector3(0.5f, 0.5f, 0.5f),
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(0, 0, 0)), null, 0),
      HiddenSides = EnPieceSides.MinX | EnPieceSides.MaxZ,
    });

    var world = new LilWorld { Map = editor.Map, RunId = 3 };
    world.Graph.Nodes.Add(new LilNode { Id = NodeA, RelSize = 2, MaxEdges = 3, BuildOrder = 1 });
    world.Graph.Nodes.Add(new LilNode { Id = NodeB, RelSize = 1, MaxEdges = 1, BuildOrder = 2 });
    world.Graph.Edges.Add(new LilEdge { Id = EdgeAb, From = NodeA, To = NodeB });
    return world;
  }

  /// <summary>
  /// A snapshot with a world.
  /// </summary>
  /// <param name="world">World; null for <see cref="BuildWorld"/>.</param>
  /// <param name="status">Status; null for the default one.</param>
  /// <param name="runInputs">Run inputs; null for none.</param>
  /// <returns>Snapshot.</returns>
  private static InspectSnapshot Snapshot(LilWorld? world = null, GenerationStatus? status = null, LevelGenRunInputs? runInputs = null) =>
    new(status ?? GenerationStatus.Default, world ?? BuildWorld(), runInputs, CommandVersion: 4);

  /// <summary>A snapshot without a world.</summary>
  private static InspectSnapshot EmptySnapshot { get; } = new(GenerationStatus.Default, null, null, 0);

  /// <summary>
  /// Answers a request.
  /// </summary>
  /// <param name="snapshot">Snapshot.</param>
  /// <param name="route">Route.</param>
  /// <param name="query">Query parameters as name, value pairs.</param>
  /// <returns>Answer.</returns>
  private static InspectResponse Ask(InspectSnapshot snapshot, string route, params (string Name, string Value)[] query) =>
    new WorldInspector().Handle(
      InspectRequest.Create(route, query.Select(pair => new KeyValuePair<string, string>(pair.Name, pair.Value))),
      snapshot);

  /// <summary>
  /// Checks that a request succeeded and parses the answer.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <returns>Root element.</returns>
  private static JsonElement Ok(InspectResponse response)
  {
    Assert.True(response.StatusCode == InspectResponse.Ok, response.Json);
    return JsonDocument.Parse(response.Json).RootElement;
  }

  /// <summary>
  /// Checks that a request failed with a status code.
  /// </summary>
  /// <param name="response">Answer.</param>
  /// <param name="statusCode">Expected status code.</param>
  /// <returns>Error message.</returns>
  private static string Fails(InspectResponse response, int statusCode)
  {
    Assert.Equal(statusCode, response.StatusCode);
    return JsonDocument.Parse(response.Json).RootElement.GetProperty("error").GetString() ?? "";
  }

  #endregion

  #region Routing and status

  /// <summary>
  /// The help lists every route with its method and parameters, under "help" and under the bare address.
  /// </summary>
  [Fact]
  public void Help_ListsEveryRoute()
  {
    // Act: Empty route and "help".
    JsonElement empty = Ok(Ask(EmptySnapshot, "/"));
    JsonElement help = Ok(Ask(EmptySnapshot, "help"));

    // Assert: Both list the routes, including the cell query.
    Assert.Equal(WorldInspector.Routes.Count, empty.GetArrayLength());
    Assert.Equal(empty.GetRawText(), help.GetRawText());
    Assert.Contains(help.EnumerateArray(), route => route.GetProperty("route").GetString() == "map/cells");

    // Assert: What changes something needs a POST, everything else is a GET.
    string[] post =
    [
      "export", "generation/start", "generation/step", "generation/pause", "generation/stop", "generation/clear",
      "generation/next", "set-forms", "status-log/clear", "generation/loop", "import", "dialog/answer", "menu/close", "set-view", "set-options",
      "set-camera", "camera/frame", "machinima/refresh", "machinima/select", "machinima/play", "machinima/stop", "machinima/delete",
      "show-overlay", "editor/quit", "menu/open", "window/restore", "set-graph-view", "graph-view/move-node", "set-leaves",
    ];
    Assert.All(help.EnumerateArray(), route => Assert.Equal(
      post.Contains(route.GetProperty("route").GetString()) ? "POST" : "GET", route.GetProperty("method").GetString()));

    // Assert: Every changing route is listed; a start also with its parameters.
    Assert.All(post, name => Assert.Contains(help.EnumerateArray(), route => route.GetProperty("route").GetString() == name));
    JsonElement start = help.EnumerateArray().Single(route => route.GetProperty("route").GetString() == "generation/start");
    Assert.Equal("seed, randomSeed, difficulty, manyThemes, graphBuilder, catalog, overrideActive, startBuilder, startSize, startTheme, startSubtheme, startZone, startTags, startGraph, then, afterMs, wait", start.GetProperty("parameters").GetString());
  }

  /// <summary>
  /// An unknown route is not found, and the answer tells where the routes are listed.
  /// </summary>
  [Fact]
  public void UnknownRoute_IsNotFound()
  {
    // Act + Assert: An unknown route names the help route.
    Assert.Contains("help", Fails(Ask(EmptySnapshot, "nope"), InspectResponse.NotFound));
  }

  /// <summary>
  /// Parameters are checked for the reading routes, too, not ignored.
  /// </summary>
  [Theory]
  [InlineData("issues", "severty", "error", "Unknown parameter 'severty'")]
  [InlineData("status", "limit", "1", "no parameters")]
  [InlineData("graph/nodes", "limit", "", "'limit' has no value")]
  [InlineData("map/objects", "kinds", "areas", "Unknown parameter 'kinds'")]
  public void BadParameter_IsBadRequest(string route, string name, string value, string message)
  {
    // Act + Assert: Refused with the reason, not answered as if it was not there.
    Assert.Contains(message, Fails(Ask(Snapshot(), route, (name, value)), InspectResponse.BadRequest));
  }

  /// <summary>
  /// Without a world, the routes about it are a conflict.
  /// </summary>
  [Fact]
  public void WorldRoutes_WithoutWorld_AreConflict()
  {
    // Act + Assert: Summary, graph, objects, cells and catalog all refuse.
    foreach (string route in new[] { "summary", "graph/nodes", "map/objects", "map/cells", "catalog/entries", "catalog/entry" })
      Fails(Ask(EmptySnapshot, route), InspectResponse.Conflict);
  }

  /// <summary>
  /// The status counts the issues by severity and tells whether there is a world.
  /// </summary>
  [Fact]
  public void Status_ReportsResultIssuesAndWorld()
  {
    // Arrange: A paused run with one error and two warnings.
    var status = new GenerationStatus
    {
      Result = EnGenResult.Paused,
      Seed = 42,
      Completion = 0.5f,
      ValidationIssues =
      [
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.NodeIdEmpty, "e1"),
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w1"),
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w2"),
      ],
    };

    // Act: Status with a world, and without one.
    JsonElement withWorld = Ok(Ask(Snapshot(status: status), "status"));
    JsonElement withoutWorld = Ok(Ask(EmptySnapshot, "status"));

    // Assert: Result, seed, issue counts and world data; no run id without a world.
    Assert.Equal("Paused", withWorld.GetProperty("result").GetString());
    Assert.Equal(42, withWorld.GetProperty("seed").GetInt64());
    Assert.Equal(1, withWorld.GetProperty("errorIssues").GetInt32());
    Assert.Equal(2, withWorld.GetProperty("warningIssues").GetInt32());
    Assert.Equal(4, withWorld.GetProperty("commandVersion").GetInt64());
    Assert.True(withWorld.GetProperty("hasWorld").GetBoolean());
    Assert.Equal(3, withWorld.GetProperty("runId").GetInt64());
    Assert.False(withoutWorld.GetProperty("hasWorld").GetBoolean());
    Assert.False(withoutWorld.TryGetProperty("runId", out _));
  }

  /// <summary>
  /// The status tells about the loop, whether everything is drawn, and the commands possible now.
  /// </summary>
  [Fact]
  public void Status_TellsWhatGoesOnAndWhatIsPossible()
  {
    // Arrange: A loop runs; before the UI exists nothing is known.
    InspectSnapshot looping = Snapshot() with { Control = new LevelGenControlState(true, false, [EnLevelGenCommand.LoopOff, EnLevelGenCommand.Next]) };

    // Act
    JsonElement answer = Ok(Ask(looping, "status"));
    JsonElement loading = Ok(Ask(EmptySnapshot, "status"));

    // Assert: With the state of the control, and without the three members while there is none.
    Assert.True(answer.GetProperty("looping").GetBoolean());
    Assert.False(answer.GetProperty("settled").GetBoolean());
    Assert.Equal(["loopOff", "next"], answer.GetProperty("possibleCommands").EnumerateArray().Select(name => name.GetString()));
    Assert.All(["looping", "settled", "possibleCommands"], name => Assert.False(loading.TryGetProperty(name, out _), name));
  }

  /// <summary>
  /// The status lists what is wrong with the editor's theme catalog, and nothing when all is well.
  /// </summary>
  [Fact]
  public void Status_ListsCatalogProblems()
  {
    // Arrange
    InspectSnapshot broken = Snapshot() with { CatalogProblems = ["First.", "Second."] };

    // Act + Assert
    Assert.Equal(["First.", "Second."], Ok(Ask(broken, "status")).GetProperty("catalogProblems").EnumerateArray().Select(problem => problem.GetString()));
    Assert.False(Ok(Ask(Snapshot() with { CatalogProblems = [] }, "status")).TryGetProperty("catalogProblems", out _));
  }

  /// <summary>
  /// The status tells what blocks changes, with all that is needed to answer a dialog; an open overlay blocks nothing.
  /// </summary>
  [Fact]
  public void Status_TellsWhatBlocksChanges()
  {
    // Arrange
    var dialog = new EditorDialog(7, "Maps", "Gone.", null, "OK", false);
    var free = new EditorUiState("Closed", null, "LevelInfo", false);

    // Act + Assert: A dialog with its id, the menu, a machinima.
    JsonElement blocked = Ok(Ask(Snapshot() with { Ui = free with { Dialog = dialog } }, "status")).GetProperty("blockedBy");
    Assert.Equal(7, blocked.GetProperty("dialog").GetProperty("id").GetInt32());
    Assert.Equal("Gone.", blocked.GetProperty("dialog").GetProperty("message").GetString());
    Assert.Equal("Maps", Ok(Ask(Snapshot() with { Ui = free with { Menu = "Maps" } }, "status")).GetProperty("blockedBy").GetProperty("menu").GetString());
    Assert.True(Ok(Ask(Snapshot() with { Ui = free with { MachinimaPlaying = true } }, "status")).TryGetProperty("blockedBy", out _));

    // Assert: Absent when nothing blocks, or while there is no UI.
    Assert.False(Ok(Ask(Snapshot() with { Ui = free }, "status")).TryGetProperty("blockedBy", out _));
    Assert.False(Ok(Ask(EmptySnapshot, "status")).TryGetProperty("blockedBy", out _));
  }

  /// <summary>
  /// A paused run that couldn't go on is still paused, with the error besides.
  /// </summary>
  [Fact]
  public void Status_PausedWithError_StaysPausedAndTellsError()
  {
    // Arrange: A paused run that could not be resumed.
    var status = new GenerationStatus
    {
      Result = EnGenResult.Paused,
      Error = new InvalidOperationException("no thread"),
    };

    // Act
    JsonElement answer = Ok(Ask(Snapshot(status: status), "status"));

    // Assert: The result is not turned into a failure; the reason is there.
    Assert.Equal("Paused", answer.GetProperty("result").GetString());
    Assert.Contains("no thread", answer.GetProperty("error").GetString());
  }

  /// <summary>
  /// The summary counts what is on the map, without removed objects.
  /// </summary>
  [Fact]
  public void Summary_CountsLiveObjects()
  {
    // Act: Summary of the test world.
    JsonElement summary = Ok(Ask(Snapshot(), "summary"));

    // Assert: The removed area is not counted; graph and pieces are; the space is listed.
    JsonElement counts = summary.GetProperty("counts");
    Assert.Equal(2, counts.GetProperty("graphNodes").GetInt32());
    Assert.Equal(1, counts.GetProperty("graphEdges").GetInt32());
    Assert.Equal(1, counts.GetProperty("spaces").GetInt32());
    Assert.Equal(1, counts.GetProperty("areas").GetInt32());
    Assert.Equal(1, counts.GetProperty("pieces").GetInt32());
    Assert.Equal(3, summary.GetProperty("runId").GetInt64());
    Assert.Equal(1, summary.GetProperty("spaces")[0].GetProperty("id").GetInt32());
  }

  /// <summary>
  /// Issues can be filtered by severity, keep their index in the whole list, and name what they are about.
  /// </summary>
  [Fact]
  public void Issues_FilterBySeverityAndCarrySubjects()
  {
    // Arrange: An error about node A and a warning about cells.
    var status = new GenerationStatus
    {
      ValidationIssues =
      [
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.NodeIdEmpty, "e1", [LilIssueSubject.Node(NodeA)]),
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.BuildFailure, "w1", [LilIssueSubject.Cell(1, OwnedCell)]),
      ],
    };

    // Act: Warnings only.
    JsonElement page = Ok(Ask(Snapshot(status: status), "issues", ("severity", "warning")));

    // Assert: Only the warning, with its index and a cell subject in short form.
    Assert.Equal(1, page.GetProperty("total").GetInt32());
    JsonElement issue = page.GetProperty("items")[0];
    Assert.Equal(1, issue.GetProperty("index").GetInt32());
    JsonElement subject = issue.GetProperty("subjects")[0];
    Assert.Equal("Cells", subject.GetProperty("kind").GetString());
    Assert.Equal(1, subject.GetProperty("spaceId").GetInt32());
    Assert.Equal("[1,0,0]", subject.GetProperty("box").GetProperty("min").GetRawText());
    Assert.False(subject.TryGetProperty("graphId", out _));
  }

  /// <summary>
  /// A severity that doesn't exist is refused.
  /// </summary>
  [Fact]
  public void Issues_UnknownSeverity_IsBadRequest()
  {
    // Act + Assert: Refused, not answered with an empty list.
    Fails(Ask(Snapshot(), "issues", ("severity", "fatal")), InspectResponse.BadRequest);
  }

  /// <summary>
  /// The inputs of the run are told as JSON objects; without a run there are none.
  /// </summary>
  [Fact]
  public void RunInputs_WriteCanonicalJson()
  {
    // Arrange: Default props and configuration.
    var inputs = new LevelGenRunInputs(PropMain.Default, CnfLevelGeneration.Default);

    // Act: Run inputs, and without a run.
    JsonElement answer = Ok(Ask(Snapshot(runInputs: inputs), "run-inputs"));
    InspectResponse none = Ask(Snapshot(), "run-inputs");

    // Assert: Props and config are the canonical JSON (not strings); no run is a conflict.
    Assert.Equal(JsonValueKind.Object, answer.GetProperty("props").ValueKind);
    Assert.Equal(JsonValueKind.Object, answer.GetProperty("config").ValueKind);
    Assert.False(answer.TryGetProperty("error", out _));
    Fails(none, InspectResponse.Conflict);
  }

  /// <summary>
  /// A map can come without properties; its configuration is told alone.
  /// </summary>
  [Fact]
  public void RunInputs_WithoutProps_WriteConfigOnly()
  {
    // Arrange: Inputs of an imported map that holds no properties.
    var inputs = new LevelGenRunInputs(null, CnfLevelGeneration.Default);

    // Act
    JsonElement answer = Ok(Ask(Snapshot(runInputs: inputs), "run-inputs"));
    JsonElement status = Ok(Ask(Snapshot(runInputs: inputs), "status"));

    // Assert: No props, which is not an error; the status has no text seed.
    Assert.Equal(JsonValueKind.Object, answer.GetProperty("config").ValueKind);
    Assert.False(answer.TryGetProperty("props", out _));
    Assert.False(answer.TryGetProperty("error", out _));
    Assert.False(status.TryGetProperty("textSeed", out _));
  }

  /// <summary>
  /// The camera is told in the coordinates of Stride and of the level, and needs no world.
  /// </summary>
  [Fact]
  public void Camera_ReportsBothFramesWithoutWorld()
  {
    // Arrange: Camera at Stride (1, 2, 3), unrotated (looking along Stride −Z), no world.
    var snapshot = new InspectSnapshot(GenerationStatus.Default, null, null, 0,
                                       new InspectCamera(new Vector3(1f, 2f, 3f), Quaternion.Identity));

    // Act
    JsonElement camera = Ok(Ask(snapshot, "camera"));

    // Assert: Stride pose as given; level frame is (x, −z, y); Stride −Z forward is library +Y; waypoint line present.
    Assert.Equal("[1,2,3]", camera.GetProperty("position").GetRawText());
    Assert.Equal("[0,0,0,1]", camera.GetProperty("rotation").GetRawText());
    Assert.Equal("[0,0,-1]", camera.GetProperty("forward").GetRawText());
    Assert.Equal("[1,-3,2]", camera.GetProperty("levelPosition").GetRawText());
    Assert.Equal("[0,1,0]", camera.GetProperty("levelForward").GetRawText());
    Assert.StartsWith("{\"time\":0,\"position\":[1,2,3]",
                      camera.GetProperty("waypointCode").GetString());
  }

  /// <summary>
  /// A turned camera is told with its yaw in degrees and its direction.
  /// </summary>
  [Fact]
  public void Camera_Turned_ReportsYawAndForward()
  {
    // Arrange: Camera yawed 90° (left turn about Stride +Y): it looks along Stride −X.
    Quaternion yaw = Quaternion.RotationYawPitchRoll(MathUtil.PiOverTwo, 0f, 0f);
    var snapshot = new InspectSnapshot(GenerationStatus.Default, null, null, 0, new InspectCamera(Vector3.Zero, yaw));

    // Act
    JsonElement camera = Ok(Ask(snapshot, "camera"));

    // Assert: Yaw 90°, forward −X in both frames.
    JsonElement angles = camera.GetProperty("yawPitchRollDegrees");
    Assert.Equal(90f, angles[0].GetSingle(), 1e-3f);
    Assert.Equal(0f, angles[1].GetSingle(), 1e-3f);
    JsonElement forward = camera.GetProperty("forward");
    Assert.Equal(-1f, forward[0].GetSingle(), 1e-5f);
    Assert.Equal(0f, forward[2].GetSingle(), 1e-5f);
    Assert.Equal(-1f, camera.GetProperty("levelForward")[0].GetSingle(), 1e-5f);
  }

  /// <summary>
  /// Without a main camera the route is a conflict.
  /// </summary>
  [Fact]
  public void Camera_WithoutCamera_IsConflict()
  {
    // Act + Assert: No camera in the snapshot.
    Assert.Contains("camera", Fails(Ask(EmptySnapshot, "camera"), InspectResponse.Conflict));
  }

  #endregion

  #region Graph

  /// <summary>
  /// Every node is told with the number of its edges.
  /// </summary>
  [Fact]
  public void GraphNodes_ReportDegree()
  {
    // Act: All nodes.
    JsonElement page = Ok(Ask(Snapshot(), "graph/nodes"));

    // Assert: Both nodes, each touched by the one edge.
    Assert.Equal(2, page.GetProperty("total").GetInt32());
    Assert.All(page.GetProperty("items").EnumerateArray(), node => Assert.Equal(1, node.GetProperty("degree").GetInt32()));
  }

  /// <summary>
  /// One node is told with its edges and the areas that realize it.
  /// </summary>
  [Fact]
  public void GraphNode_ListsEdgesAndAreas()
  {
    // Act: Node A.
    JsonElement node = Ok(Ask(Snapshot(), "graph/node", ("id", NodeA.ToString())));

    // Assert: Its edge and the area that realizes it.
    Assert.Equal(EdgeAb, node.GetProperty("edges")[0].GetProperty("id").GetGuid());
    Assert.Equal("[1]", node.GetProperty("areaIds").GetRawText());
  }

  /// <summary>
  /// A node needs a valid id of an existing node.
  /// </summary>
  [Fact]
  public void GraphNode_BadOrUnknownId_Fails()
  {
    // Act + Assert: Not a GUID, and no such node.
    Fails(Ask(Snapshot(), "graph/node", ("id", "x")), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "graph/node", ("id", Guid.NewGuid().ToString())), InspectResponse.NotFound);
  }

  /// <summary>
  /// Lists are cut into pages, with the total number told, and the limits of a page are checked.
  /// </summary>
  [Fact]
  public void Paging_CutsPagesAndValidatesLimits()
  {
    // Act: The second node only.
    JsonElement page = Ok(Ask(Snapshot(), "graph/nodes", ("offset", "1"), ("limit", "1")));

    // Assert: The total stays 2, the page holds node B; a limit or an offset out of range is refused.
    Assert.Equal(2, page.GetProperty("total").GetInt32());
    Assert.Equal(1, page.GetProperty("count").GetInt32());
    Assert.Equal(NodeB, page.GetProperty("items")[0].GetProperty("id").GetGuid());
    Fails(Ask(Snapshot(), "graph/nodes", ("limit", "0")), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "graph/nodes", ("limit", (WorldInspector.MaxPageSize + 1).ToString())), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "graph/nodes", ("offset", "-1")), InspectResponse.BadRequest);
  }

  #endregion

  #region Map objects

  /// <summary>
  /// Removed areas are left out unless asked for, and names stand beside the indices of strings.
  /// </summary>
  [Fact]
  public void MapObjects_Areas_SkipRemovedAndResolveStrings()
  {
    // Act: Areas, without and with removed ones.
    JsonElement live = Ok(Ask(Snapshot(), "map/objects", ("kind", "areas")));
    JsonElement all = Ok(Ask(Snapshot(), "map/objects", ("kind", "areas"), ("includeRemoved", "true")));

    // Assert: One live area with its theme and tags resolved; two with removed ones.
    Assert.Equal(1, live.GetProperty("total").GetInt32());
    JsonElement area = live.GetProperty("items")[0];
    Assert.Equal("home", area.GetProperty("themeName").GetString());
    Assert.Equal("[\"f.bathroom\"]", area.GetProperty("tagNames").GetRawText());
    Assert.Equal(1, area.GetProperty("area").GetProperty("id").GetInt32());
    Assert.Equal(2, all.GetProperty("total").GetInt32());
  }

  /// <summary>
  /// The filter by space keeps the objects of that space.
  /// </summary>
  [Fact]
  public void MapObjects_SpaceFilter_KeepsOnlyThatSpace()
  {
    // Arrange: A second space with a piece of its own.
    LilWorld world = BuildWorld();
    var editor = new LevelMapEditor(world.Map, worldSeed: 1);
    int otherSpace = editor.AddSpace();
    editor.AddPiece(new LilPieceSpec
    {
      Key = "test.other",
      SpaceId = otherSpace,
      Position = new NumVector3(0.5f, 0.5f, 0.5f),
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(new LilPoint(0, 0, 0)), null, 0),
    });

    // Act: Pieces of all spaces, of space 1 and of the second one.
    JsonElement all = Ok(Ask(Snapshot(world), "map/objects", ("kind", "pieces")));
    JsonElement inSpace = Ok(Ask(Snapshot(world), "map/objects", ("kind", "pieces"), ("space", "1")));
    JsonElement elsewhere = Ok(Ask(Snapshot(world), "map/objects", ("kind", "pieces"), ("space", $"{otherSpace}")));

    // Assert: Without the filter there are both pieces.
    Assert.Equal(2, all.GetProperty("total").GetInt32());

    // Assert: Only the first piece is in space 1, with id 1 and its asset key resolved.
    Assert.Equal(1, inSpace.GetProperty("total").GetInt32());
    JsonElement piece = inSpace.GetProperty("items")[0];
    Assert.Equal(1, piece.GetProperty("id").GetInt32());
    Assert.Equal(PieceKey, piece.GetProperty("assetKeyName").GetString());
    Assert.Equal("[0.5,0.5,0.5]", piece.GetProperty("piece").GetProperty("position").GetRawText());
    // Assert: Its hidden sides are shown by name.
    Assert.Equal("MinX, MaxZ", piece.GetProperty("piece").GetProperty("hiddenSides").GetString());

    // Assert: Only the other piece is in the second space.
    Assert.Equal(1, elsewhere.GetProperty("total").GetInt32());
    Assert.Equal("test.other", elsewhere.GetProperty("items")[0].GetProperty("assetKeyName").GetString());
  }

  /// <summary>
  /// A filter by space is refused for a kind without a space, and for a space that doesn't exist.
  /// </summary>
  [Fact]
  public void MapObjects_SpaceThatCannotMatch_Refused()
  {
    // Act + Assert: An empty list would look like "there are none".
    Assert.Contains("areas", Fails(Ask(Snapshot(), "map/objects", ("kind", "passages"), ("space", "1")), InspectResponse.BadRequest));
    Assert.Contains("9", Fails(Ask(Snapshot(), "map/objects", ("kind", "areas"), ("space", "9")), InspectResponse.NotFound));
  }

  /// <summary>
  /// Entities tell what they stand on, and entity types their surfaces and the faces they can rest on.
  /// </summary>
  [Fact]
  public void MapObjects_Stacking_ShowsSupportSurfacesAndRestFaces()
  {
    // Arrange: One owned cell with an unmounted table (its top a surface at 0.75 m) and keys resting on it.
    var editor = new LevelMapEditor(new LilMap(), worldSeed: 1);
    int space = editor.AddSpace();
    int area = editor.AddArea(new LilAreaSpec { SpaceId = space });
    editor.SetOwner(space, new LilPoint(0, 0, 0), area);
    ushort tableType = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "table", Box = new(new NumVector3(-0.4f, -0.3f, 0.0f), new NumVector3(0.4f, 0.3f, 0.75f)), Occupancy = EnOccupancy.Body,
      Surfaces = [new LilEntitySurface(new NumVector3(-0.4f, -0.3f, 0.75f), new NumVector3(0.4f, 0.3f, 0.75f))],
    });
    ushort keysType = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "keys", Box = new(new NumVector3(-0.05f, -0.05f, 0.0f), new NumVector3(0.05f, 0.05f, 0.02f)), Occupancy = EnOccupancy.Body,
      RestFaces = EnRestFaces.Bottom | EnRestFaces.Top,
    });
    int table = editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = tableType, SpaceId = space, Position = new NumVector3(0.5f, 0.5f, 0.0f), Anchor = new LilPoint(0, 0, 0), Mount = EnMount.None,
    });
    editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = keysType, SpaceId = space, Position = new NumVector3(0.5f, 0.5f, 0.75f), Anchor = new LilPoint(0, 0, 0),
      Mount = EnMount.None, Support = table,
    });
    InspectSnapshot snapshot = Snapshot(new LilWorld { Map = editor.Map, RunId = 1 });

    // Act: The entities and the entity types.
    JsonElement entities = Ok(Ask(snapshot, "map/objects", ("kind", "entities"))).GetProperty("items");
    JsonElement types = Ok(Ask(snapshot, "map/objects", ("kind", "entityTypes"))).GetProperty("items");

    // Assert: The keys name their support; the table type lists its surface, the keys type its rest faces by name.
    Assert.Equal(0, entities[0].GetProperty("entity").GetProperty("support").GetInt32());
    Assert.Equal(table, entities[1].GetProperty("entity").GetProperty("support").GetInt32());
    JsonElement tableEntry = types[tableType].GetProperty("entry");
    Assert.Equal(1, tableEntry.GetProperty("surfaces").GetArrayLength());
    Assert.Equal("[-0.4,-0.3,0.75]", tableEntry.GetProperty("surfaces")[0].GetProperty("min").GetRawText());
    Assert.Equal("Bottom", tableEntry.GetProperty("surfaces")[0].GetProperty("face").GetString());
    Assert.Equal("Bottom, Top", types[keysType].GetProperty("entry").GetProperty("restFaces").GetString());
  }

  /// <summary>
  /// Held entities tell where they are held, and entity types where they hold something.
  /// </summary>
  [Fact]
  public void MapObjects_Held_ShowsHoldAndHolds()
  {
    // Arrange: A stand in one owned cell that holds a ring at its tip.
    var editor = new LevelMapEditor(new LilMap(), worldSeed: 1);
    int space = editor.AddSpace();
    editor.SetOwner(space, new LilPoint(0, 0, 0), editor.AddArea(new LilAreaSpec { SpaceId = space }));
    ushort standType = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "stand", Box = new(new NumVector3(-0.1f, -0.1f, 0.0f), new NumVector3(0.1f, 0.1f, 0.5f)), Occupancy = EnOccupancy.Body, Holds = [new NumVector3(0.0f, 0.0f, 0.5f)],
    });
    ushort ringType = editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = "ring", Box = new(new NumVector3(-0.05f), new NumVector3(0.05f)), Occupancy = EnOccupancy.Body,
    });
    var spec = new LilEntitySpec { Kind = EnEntityKind.Prop, Type = standType, SpaceId = space, Position = new NumVector3(0.5f, 0.5f, 0.0f), Anchor = new LilPoint(0, 0, 0) };
    int stand = editor.AddEntity(spec);
    editor.AddEntity(spec with { Type = ringType, Position = new NumVector3(0.5f, 0.5f, 0.5f), Support = stand, Hold = 0 });
    InspectSnapshot snapshot = Snapshot(new LilWorld { Map = editor.Map, RunId = 1 });

    // Act: The entities and the entity types.
    JsonElement entities = Ok(Ask(snapshot, "map/objects", ("kind", "entities"))).GetProperty("items");
    JsonElement types = Ok(Ask(snapshot, "map/objects", ("kind", "entityTypes"))).GetProperty("items");

    // Assert: Only the ring is held; the place is in the type of the stand.
    Assert.False(entities[0].GetProperty("entity").TryGetProperty("hold", out _));
    Assert.Equal((stand, 0), (entities[1].GetProperty("entity").GetProperty("support").GetInt32(), entities[1].GetProperty("entity").GetProperty("hold").GetInt32()));
    Assert.Equal("[[0,0,0.5]]", types[standType].GetProperty("entry").GetProperty("holds").GetRawText());
  }

  /// <summary>
  /// Features and openings tell their kind, shape and measures, in lists and with a cell.
  /// </summary>
  [Fact]
  public void MapObjects_Features_ShowShapeAndHole()
  {
    // Arrange: An area owning (0..2, 0..5, 0..3), a slab on plane Z = 3, a Straight staircase 1 × 5 × 4 heading N
    // through it, and a hole in the slab over cell (2, 0).
    var editor = new LevelMapEditor(new LilMap(), worldSeed: 1);
    int space = editor.AddSpace();
    int area = editor.AddArea(new LilAreaSpec { SpaceId = space });
    editor.FillOwners(space, new LilBox(new LilPoint(0, 0, 0), new LilPoint(3, 6, 4)), area);
    ushort slab = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "slab", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = 0.2f,
    });
    editor.FillFaces(space, new LilFaceRect(EnDimension.Z, 3, 0, 0, 3, 6), new LilFace(slab, 0, 0, 0));
    int stairs = editor.AddFeature(new LilFeatureSpec
    {
      SpaceId = space, Kind = EnFeatureKind.Stairs, Box = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 5, 4)),
      Direction = EnDir.N, Shape = EnFeatureShape.Straight,
      OuterMin = new System.Numerics.Vector3(0.25f, 0, 0), OuterMax = new System.Numerics.Vector3(1, 5, 4),
    });
    int hole = editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = space, Rect = new LilFaceRect(EnDimension.Z, 3, 2, 0, 1, 1), Kind = EnOpeningKind.Hole, PassableFrom = EnOpeningPass.Both,
      FrameProtrusion = 0.25f,
    });
    InspectSnapshot snapshot = Snapshot(new LilWorld { Map = editor.Map, RunId = 1 });

    // Act: The features, the openings and a cell of the staircase.
    JsonElement features = Ok(Ask(snapshot, "map/objects", ("kind", "features"))).GetProperty("items");
    JsonElement openings = Ok(Ask(snapshot, "map/objects", ("kind", "openings"))).GetProperty("items");
    JsonElement cell = Ok(Ask(snapshot, "map/cell", ("space", space.ToString()), ("cell", "0,2,1")));

    // Assert: The staircase's kind and shape by name, the hole's kind by name and its frame, and the cell's feature with its shape.
    JsonElement feature = features[0];
    Assert.True(feature.GetProperty("id").GetInt32() == stairs && feature.GetProperty("kind").GetString() == "Stairs",
      $"Feature: {feature.GetRawText()}");
    Assert.True(feature.GetProperty("shape").GetString() == "Straight", $"Feature shape: {feature.GetRawText()}");
    foreach (JsonElement shown in new[] { feature, cell.GetProperty("feature") })
    {
      Assert.True(shown.GetProperty("outerMin").GetRawText() == "[0.25,0,0]" && shown.GetProperty("outerMax").GetRawText() == "[1,5,4]",
        $"Outer box: {shown.GetRawText()}");
    }
    JsonElement opening = openings[0].GetProperty("opening");
    Assert.True(opening.GetProperty("id").GetInt32() == hole && opening.GetProperty("kind").GetString() == "Hole", $"Opening: {opening.GetRawText()}");
    Assert.True(opening.GetProperty("frameProtrusion").GetSingle() == 0.25f, $"Opening frame: {opening.GetRawText()}");
    Assert.True(cell.GetProperty("feature").GetProperty("shape").GetString() == "Straight", $"Cell: {cell.GetRawText()}");
  }

  /// <summary>
  /// One object is found by its id, with any spelling of its kind, and also when it was removed.
  /// </summary>
  [Fact]
  public void MapObject_FindsByIdAcrossKindSpellings()
  {
    // Act: Boundary type 1 spelled two ways; the removed area by id.
    JsonElement wall = Ok(Ask(Snapshot(), "map/object", ("kind", "boundary-types"), ("id", "1")));
    JsonElement same = Ok(Ask(Snapshot(), "map/object", ("kind", "boundaryTypes"), ("id", "1")));
    JsonElement removed = Ok(Ask(Snapshot(), "map/object", ("kind", "areas"), ("id", "2")));

    // Assert: The wall with its key resolved; removed objects are still found by id.
    Assert.Equal("wall", wall.GetProperty("keyName").GetString());
    Assert.Equal(wall.GetRawText(), same.GetRawText());
    Assert.True(removed.GetProperty("area").GetProperty("removed").GetBoolean());
  }

  /// <summary>
  /// A kind or id that doesn't exist is refused.
  /// </summary>
  [Fact]
  public void MapObject_UnknownKindOrId_Fails()
  {
    // Act + Assert: Unknown kind, missing kind, and no such id.
    Fails(Ask(Snapshot(), "map/objects", ("kind", "dragons")), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "map/objects"), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "map/object", ("kind", "areas"), ("id", "99")), InspectResponse.NotFound);
  }

  #endregion

  #region Cells and chunks

  /// <summary>
  /// The cells of a box are told with owner and faces; empty ones are left out.
  /// </summary>
  [Fact]
  public void Cells_ReturnNonEmptyCellsWithOwnerAndFaces()
  {
    // Act: A 4 × 2 × 2 box around the two solid cells, with faces.
    JsonElement answer = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "-1,-1,-1,4,2,2"), ("faces", "true")));

    // Assert: Only the two solid cells; the owned one has its owner and the wall on −X.
    Assert.Equal(2, answer.GetProperty("matching").GetInt32());
    Assert.False(answer.GetProperty("truncated").GetBoolean());
    JsonElement owned = answer.GetProperty("cells")[1];
    Assert.Equal("[1,0,0]", owned.GetProperty("position").GetRawText());
    Assert.Equal("Solid", owned.GetProperty("fill").GetString());
    Assert.Equal(1, owned.GetProperty("owner").GetInt32());
    JsonElement face = owned.GetProperty("faces")[0];
    Assert.Equal("-X", face.GetProperty("side").GetString());
    Assert.Equal(1, face.GetProperty("boundaryType").GetInt32());
  }

  /// <summary>
  /// A limit cuts the list, which is told; empty cells are told when asked for.
  /// </summary>
  [Fact]
  public void Cells_LimitTruncatesAndEmptyCellsCanBeAsked()
  {
    // Act: Both cells with a limit of 1; and a box with an empty cell, empty ones included.
    JsonElement limited = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,2,1,1"), ("limit", "1")));
    JsonElement withEmpty = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,3,1,1"), ("includeEmpty", "1")));

    // Assert: Two match, one returned; every cell of the box with empty ones.
    Assert.Equal(2, limited.GetProperty("matching").GetInt32());
    Assert.Equal(1, limited.GetProperty("cells").GetArrayLength());
    Assert.True(limited.GetProperty("truncated").GetBoolean());
    Assert.Equal(3, withEmpty.GetProperty("cells").GetArrayLength());
  }

  /// <summary>
  /// An offset continues a list that the limit has cut.
  /// </summary>
  [Fact]
  public void Cells_OffsetGoesOnWhereTheLimitCut()
  {
    // Act: The second of two cells, and past the end.
    JsonElement second = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,2,1,1"), ("offset", "1"), ("limit", "1")));
    JsonElement past = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,2,1,1"), ("offset", "2147483647")));

    // Assert: All are counted; nothing follows.
    Assert.Equal("[1,0,0]", Assert.Single(second.GetProperty("cells").EnumerateArray()).GetProperty("position").GetRawText());
    Assert.Equal((2, 1), (second.GetProperty("matching").GetInt32(), second.GetProperty("offset").GetInt32()));
    Assert.False(second.GetProperty("truncated").GetBoolean());
    Assert.Equal((2, 0), (past.GetProperty("matching").GetInt32(), past.GetProperty("cells").GetArrayLength()));
    Assert.False(past.GetProperty("truncated").GetBoolean());
    Fails(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,2,1,1"), ("offset", "-1")), InspectResponse.BadRequest);
  }

  /// <summary>
  /// A box must be valid, not too large, and in a space that exists.
  /// </summary>
  [Fact]
  public void Cells_BadBox_IsBadRequest()
  {
    // Act + Assert: Too large, zero size, wrong count, unknown space.
    Fails(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,100,100,100")), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,0,1,1")), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0")), InspectResponse.BadRequest);
    Fails(Ask(Snapshot(), "map/cells", ("space", "9"), ("box", "0,0,0,1,1,1")), InspectResponse.NotFound);
  }

  /// <summary>
  /// A box beyond the coordinates a level can have is refused.
  /// </summary>
  [Theory]
  [InlineData("8192,0,0,1,1,1")] // just past the upper limit
  [InlineData("0,-8193,0,1,1,1")] // just past the lower limit
  [InlineData("0,0,8191,1,1,2")] // starts inside, ends outside
  [InlineData("2147483647,0,0,1,1,1")] // the end of the box overflows
  public void Cells_BoxOutsideCoordinateLimits_IsBadRequest(string box)
  {
    // Act + Assert: Small boxes, but no level can have cells there.
    Fails(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", box)), InspectResponse.BadRequest);
  }

  /// <summary>
  /// A box whose number of cells doesn't fit into 64 bits is refused.
  /// </summary>
  [Fact]
  public void Cells_BoxWithOverflowingVolume_IsBadRequest()
  {
    // Act + Assert: 2^64 cells, which overflows to a volume of 0; without a check the scan would never end.
    Fails(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "0,0,0,2097152,2097152,4194304")), InspectResponse.BadRequest);
  }

  /// <summary>
  /// The outermost cells a level can have can still be read.
  /// </summary>
  [Fact]
  public void Cells_BoxEndingAtCoordinateLimit_IsRead()
  {
    // Act: The last cell inside the limits, and the first one.
    JsonElement last = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "8191,8191,8191,1,1,1"), ("includeEmpty", "1")));
    JsonElement first = Ok(Ask(Snapshot(), "map/cells", ("space", "1"), ("box", "-8192,-8192,-8192,1,1,1"), ("includeEmpty", "1")));

    // Assert: One empty cell each.
    Assert.Equal(1, last.GetProperty("cells").GetArrayLength());
    Assert.Equal(1, first.GetProperty("cells").GetArrayLength());
  }

  /// <summary>
  /// One cell is told with all its sides, also those the neighboring cell owns, and with its area.
  /// </summary>
  [Fact]
  public void Cell_ShowsAllSidesAndOwnerArea()
  {
    // Act: The cell west of the wall (its +X face is the wall) and the owned cell.
    JsonElement west = Ok(Ask(Snapshot(), "map/cell", ("space", "1"), ("cell", "0,0,0")));
    JsonElement owned = Ok(Ask(Snapshot(), "map/cell", ("space", "1"), ("cell", "1,0,0")));

    // Assert: The wall shows as +X of the west cell; the owned cell has its area.
    JsonElement westFace = west.GetProperty("cell").GetProperty("faces")[0];
    Assert.Equal("+X", westFace.GetProperty("side").GetString());
    Assert.Equal("[1,0,0]", westFace.GetProperty("cell").GetRawText());
    Assert.False(west.TryGetProperty("ownerArea", out _));
    Assert.Equal("home", owned.GetProperty("ownerArea").GetProperty("themeName").GetString());
  }

  /// <summary>
  /// A cell tells how much of the sky's light reaches it: all under the open sky, none in solid mass.
  /// </summary>
  [Fact]
  public void Cell_TellsLightOfTheSky()
  {
    // Act: The cell above the solid ones, and one of them.
    JsonElement free = Ok(Ask(Snapshot(), "map/cell", ("space", "1"), ("cell", "0,0,1")));
    JsonElement solid = Ok(Ask(Snapshot(), "map/cell", ("space", "1"), ("cell", "0,0,0")));

    // Assert
    Assert.Equal((1f, 0f), (free.GetProperty("skyLight").GetSingle(), solid.GetProperty("skyLight").GetSingle()));
  }

  /// <summary>
  /// Chunks are listed with the revision of their last change.
  /// </summary>
  [Fact]
  public void Chunks_ListTheWrittenChunk()
  {
    // Act
    JsonElement page = Ok(Ask(Snapshot(), "map/chunks", ("space", "1")));

    // Assert: The origin chunk, stamped with the revision it was written in.
    Assert.Equal(1, page.GetProperty("total").GetInt32());
    JsonElement chunk = page.GetProperty("items")[0];
    Assert.Equal("[0,0,0]", chunk.GetProperty("key").GetRawText());
    Assert.Equal(1, chunk.GetProperty("revision").GetInt64());
  }

  #endregion

  #region Theme data

  /// <summary>
  /// An issue about the theme catalog names the entry; other subjects have no such field.
  /// </summary>
  [Fact]
  public void Issues_CatalogSubject_HasKey()
  {
    // Arrange: One issue about an asset and a cell.
    var status = new GenerationStatus
    {
      ValidationIssues =
      [
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.CatalogAssetKindMissing, "e", [LilIssueSubject.Catalog("assets/a.b_c"), LilIssueSubject.Cell(1, OwnedCell)]),
      ],
    };

    // Act
    JsonElement subjects = Ok(Ask(Snapshot(status: status), "issues")).GetProperty("items")[0].GetProperty("subjects");

    // Assert: The path as it is, only for the asset.
    Assert.Equal("Catalog", subjects[0].GetProperty("kind").GetString());
    Assert.Equal("assets/a.b_c", subjects[0].GetProperty("key").GetString());
    Assert.False(subjects[1].TryGetProperty("key", out _), $"Subject: {subjects[1].GetRawText()}");
  }

  /// <summary>
  /// A face tells its dominant side when it has one.
  /// </summary>
  [Fact]
  public void Faces_TellDominantSideOnlyWhenSet()
  {
    // Arrange: Three walls around a cell: side A dominates one, side B another, none the third.
    var editor = new LevelMapEditor(new LilMap(), worldSeed: 1);
    int space = editor.AddSpace();
    ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = 0.1f });
    editor.SetFace(space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.X), new LilFace(wall, 0, 0, 0) { Dominant = EnFaceSide.A });
    editor.SetFace(space, new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.Y), new LilFace(wall, 0, 0, 0) { Dominant = EnFaceSide.B });
    editor.SetFace(space, new LilFaceRef(new LilPoint(1, 0, 0), EnDimension.X), new LilFace(wall, 0, 0, 0));
    InspectSnapshot snapshot = Snapshot(new LilWorld { Map = editor.Map, RunId = 1 });

    // Act: The cell, alone and in a box.
    JsonElement single = Ok(Ask(snapshot, "map/cell", ("space", $"{space}"), ("cell", "0,0,0"))).GetProperty("cell");
    JsonElement boxed = Ok(Ask(snapshot, "map/cells", ("space", $"{space}"), ("box", "0,0,0,1,1,1"), ("faces", "true"))).GetProperty("cells")[0];

    // Assert: The sides by name; the field is missing without one.
    Assert.Equal("-X:A, -Y:B, +X:none", Dominants(single));
    Assert.Equal("-X:A, -Y:B", Dominants(boxed));

    static string Dominants(JsonElement cell) => string.Join(", ", cell.GetProperty("faces").EnumerateArray().Select(face =>
      $"{face.GetProperty("side").GetString()}:{(face.TryGetProperty("dominant", out JsonElement side) ? side.GetString() : "none")}"));
  }

  /// <summary>
  /// The summary has the map's degeneration and wear, and each area shows those that count for it beside its own.
  /// </summary>
  [Fact]
  public void DegenerationAndWear_ShownForMapAndAreas()
  {
    // Arrange: An area without a value, one with 0.75, one below that, and one with 0, which is a value, too. Wear is set in other areas.
    var editor = new LevelMapEditor(new LilMap { Degeneration = 0.25f, Wear = 0.5f }, worldSeed: 1);
    int space = editor.AddSpace();
    int plain = editor.AddArea(new LilAreaSpec { SpaceId = space });
    int own = editor.AddArea(new LilAreaSpec { SpaceId = space, ParentId = plain, Degeneration = 0.75f });
    editor.AddArea(new LilAreaSpec { SpaceId = space, ParentId = own, Wear = 1.0f });
    editor.AddArea(new LilAreaSpec { SpaceId = space, ParentId = own, Degeneration = 0.0f });
    InspectSnapshot snapshot = Snapshot(new LilWorld { Map = editor.Map, RunId = 1 });

    // Act
    JsonElement summary = Ok(Ask(snapshot, "summary"));
    JsonElement areas = Ok(Ask(snapshot, "map/objects", ("kind", "areas"))).GetProperty("items");

    // Assert: The map's values, then per area its own and the effective one.
    Assert.Equal((0.25f, 0.5f), (summary.GetProperty("degeneration").GetSingle(), summary.GetProperty("wear").GetSingle()));
    Assert.Equal(["-/0.25", "0.75/0.75", "-/0.75", "0/0"], Values("degeneration", "effectiveDegeneration"));
    Assert.Equal(["-/0.5", "-/0.5", "1/1", "-/0.5"], Values("wear", "effectiveWear"));

    IEnumerable<string> Values(string own, string effective) => areas.EnumerateArray().Select(area =>
      $"{(area.GetProperty("area").TryGetProperty(own, out JsonElement value) ? value.GetRawText() : "-")}/{area.GetProperty(effective).GetRawText()}");
  }

  /// <summary>
  /// Areas of a broken map, whose parents form a circle or whose id is wrong, are still answered, without an effective degeneration or wear.
  /// </summary>
  [Fact]
  public void Degeneration_BrokenParents_LeftOut()
  {
    // Arrange: Two areas that are each other's parent, and one whose id is no index of the list.
    LilWorld world = BuildWorld();
    world.Map.Areas.Clear();
    world.Map.Areas.Add(new LilMapArea { Id = 1, ParentId = 2, SpaceId = 1 });
    world.Map.Areas.Add(new LilMapArea { Id = 2, ParentId = 1, SpaceId = 1 });
    world.Map.Areas.Add(new LilMapArea { Id = 99, SpaceId = 1 });

    // Act
    JsonElement page = Ok(Ask(Snapshot(world), "map/objects", ("kind", "areas")));

    // Assert: All three are listed, none with the fields.
    Assert.Equal(3, page.GetProperty("total").GetInt32());
    Assert.All(page.GetProperty("items").EnumerateArray(), area => Assert.False(
      area.TryGetProperty("effectiveDegeneration", out _) || area.TryGetProperty("effectiveWear", out _), $"Area: {area.GetRawText()}"));
  }

  /// <summary>
  /// Pieces tell the colors they got from color sets, by slot, in the look they have; without any, and without a catalog, there is nothing.
  /// </summary>
  [Fact]
  public void MapObjects_PiecesTellTheirColors()
  {
    // Arrange: The wood of a chair's body has a color set; its second look has concrete there, which has one color.
    ThmCatalog catalog = TestCatalogs.WithColorSet(TestCatalogs.Wood);
    int seed = TestCatalogs.SeedFor(catalog, TestCatalogs.Wood, TestCatalogs.SecondColor);
    var map = new LilMap { Strings = ["", TestCatalogs.ChairKey, "gone"] };
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1, SetSeed = seed });
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1 });
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1, SetSeed = seed, Variant = 1 });
    map.Pieces.Add(new LilPiece { AssetKey = 2, SpaceId = 1, SetSeed = seed });
    var world = new LilWorld { Map = map, Meta = { Catalog = catalog } };

    // Act
    string[] colors = Colors();
    JsonElement single = Ok(Ask(Snapshot(world), "map/object", ("kind", "pieces"), ("id", "1")));
    world.Meta.Catalog = null;

    // Assert
    string Expected(string color) => $$"""[{"slot":"body","material":"{{TestCatalogs.Wood}}","colorSet":"{{TestCatalogs.ColorSetKey}}","color":"{{color}}"}]""";
    Assert.Equal([Expected(TestCatalogs.SecondColor), Expected(TestCatalogs.FirstColor), "-", "-"], colors);
    Assert.Equal(colors[0], single.GetProperty("colors").GetRawText());
    Assert.All(Colors(), text => Assert.Equal("-", text));

    string[] Colors() => [.. Ok(Ask(Snapshot(world), "map/objects", ("kind", "pieces"))).GetProperty("items").EnumerateArray()
      .Select(piece => piece.TryGetProperty("colors", out JsonElement value) ? value.GetRawText() : "-")];
  }

  /// <summary>
  /// Pieces tell the pictures they got from texture sets, by slot, in the look they have, also in a catalog without color sets.
  /// </summary>
  [Fact]
  public void MapObjects_PiecesTellTheirTextures()
  {
    // Arrange: The wood of a chair's body has a texture set; its second look has concrete there, which has none.
    ThmCatalog catalog = TestCatalogs.WithTextureSet(TestCatalogs.Wood);
    int seed = TestCatalogs.SeedForPicture(catalog, TestCatalogs.Wood, 1);
    var map = new LilMap { Strings = ["", TestCatalogs.ChairKey] };
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1, SetSeed = seed });
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1 });
    map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1, SetSeed = seed, Variant = 1 });

    // Act
    JsonElement page = Ok(Ask(Snapshot(new LilWorld { Map = map, Meta = { Catalog = catalog } }), "map/objects", ("kind", "pieces")));

    // Assert
    string Expected(int index, string text) =>
      $$"""[{"slot":"body","material":"{{TestCatalogs.Wood}}","textureSet":"{{TestCatalogs.TextureSetKey}}","index":{{index}},"description":"{{text}}"}]""";
    Assert.Equal([Expected(1, "second"), Expected(0, "first"), "-"], page.GetProperty("items").EnumerateArray()
      .Select(piece => piece.TryGetProperty("textures", out JsonElement value) ? value.GetRawText() : "-"));
  }

  /// <summary>
  /// Openings name their asset and dressings, entities their type and pieces their materials; what is not there has no name.
  /// </summary>
  [Fact]
  public void MapObjects_NameTheirAssetsAndMaterials()
  {
    // Arrange: A map without grid data: an opening with everything, a plain one, one with a number outside the table; entities
    // with a type and with a missing one; pieces with three different materials, with one, with none and with a missing one.
    var map = new LilMap { Strings = ["", "door", "curtain", "lock", "chair", "wood", "stone"] };
    map.EntityTypes.Add(new LilEntityType { Id = 1, Key = 4 });
    map.Finishes.Add(new LilFinish { Id = 1, Key = 5 });
    map.Finishes.Add(new LilFinish { Id = 2, Key = 6 });
    map.Openings.Add(new LilOpening { Id = 1, SpaceId = 1, Asset = 1, DressingFront = 2, DressingBack = 3 });
    map.Openings.Add(new LilOpening { Id = 2, SpaceId = 1 });
    map.Openings.Add(new LilOpening { Id = 3, SpaceId = 1, Asset = 77 });
    map.Entities.Add(new LilEntity { Id = 1, SpaceId = 1, Type = 1 });
    map.Entities.Add(new LilEntity { Id = 2, SpaceId = 1, Type = 9 });
    foreach (LilPieceMaterials materials in new LilPieceMaterials[] { new(2, 1, 0), new(0, 1, 2), new(1, 0, 0), default, new(9, 1, 0) })
      map.Pieces.Add(new LilPiece { AssetKey = 1, SpaceId = 1, Materials = materials });
    InspectSnapshot snapshot = Snapshot(new LilWorld { Map = map, RunId = 1 });

    // Act
    JsonElement openings = Ok(Ask(snapshot, "map/objects", ("kind", "openings"))).GetProperty("items");
    JsonElement entities = Ok(Ask(snapshot, "map/objects", ("kind", "entities"))).GetProperty("items");
    JsonElement pieces = Ok(Ask(snapshot, "map/objects", ("kind", "pieces"))).GetProperty("items");

    // Assert: Each name at its place, and the stored object with its numbers beside it.
    Assert.Equal(["door/curtain/lock", "-/-/-", "-/-/-"], openings.EnumerateArray().Select(opening =>
      $"{Text(opening, "assetName")}/{Text(opening, "dressingFrontName")}/{Text(opening, "dressingBackName")}"));
    Assert.Equal(77, openings[2].GetProperty("opening").GetProperty("asset").GetInt32());
    Assert.Equal(["chair", "-"], entities.EnumerateArray().Select(entity => Text(entity, "typeName")));
    Assert.Equal(9, entities[1].GetProperty("entity").GetProperty("type").GetInt32());
    Assert.Equal(["""["stone","wood",null]""", """[null,"wood","stone"]""", """["wood",null,null]""", "-", """[null,"wood",null]"""],
      pieces.EnumerateArray().Select(piece => piece.TryGetProperty("materialNames", out JsonElement names) ? names.GetRawText() : "-"));

    static string? Text(JsonElement item, string name) => item.TryGetProperty(name, out JsonElement value) ? value.GetString() : "-";
  }

  #endregion

  /// <summary>
  /// Status names the file of an imported map, and leaves the member out for a generated one.
  /// </summary>
  [Fact]
  public void Status_ImportedMap_NamesFile()
  {
    // Arrange
    InspectSnapshot imported = Snapshot() with { ImportedFrom = @"C:\maps\level.lilmap" };

    // Act
    JsonElement withFile = Ok(Ask(imported, "status"));
    JsonElement generated = Ok(Ask(Snapshot(), "status"));

    // Assert: The path of the file, and no such member for the generated world.
    Assert.Equal(@"C:\maps\level.lilmap", withFile.GetProperty("importedFrom").GetString());
    Assert.False(generated.TryGetProperty("importedFrom", out JsonElement value) && value.ValueKind != JsonValueKind.Null);
  }
}
