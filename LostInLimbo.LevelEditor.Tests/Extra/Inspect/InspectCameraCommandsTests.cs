using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectCameraCommands"/> with a fake camera and level. The camera starts at Stride (1, 2, 3), looking along
/// −Z; that is (1, −3, 2) in the map, looking along +Y.
/// </summary>
public sealed class InspectCameraCommandsTests
{
  /// <summary>Tolerance for angles and positions.</summary>
  private const float Tolerance = 1e-3f;

  /// <summary>Extent of the level.</summary>
  private static readonly BoundingBox Level = new(new Vector3(-10), new Vector3(20));

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>Generated world; null for none.</summary>
  private LilWorld? _world = new()
  {
    Map = new LilMap
    {
      Areas =
      [
        new LilMapArea { Id = 1, Bounds = new LilBox(new LilPoint(1, 2, 3), new LilPoint(4, 5, 6)) },
        new LilMapArea { Id = 2 },
        new LilMapArea { Id = 3, Bounds = new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), Removed = true },
      ],
    },
  };

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectCameraCommandsTests()
  {
    _editor.LevelReal.ShownBounds = Level;
    _actions = new InspectActions(new InspectCameraCommands(
      _editor.Gate, () => new InspectSnapshot(GenerationStatus.Default, _world, null, 0, _editor.Camera), _editor.Host));
  }

  /// <summary>Position of the camera.</summary>
  private Vector3 Position => _editor.Camera!.Position;

  /// <summary>Direction the camera looks in.</summary>
  private Vector3 Forward => Vector3.Transform(-Vector3.UnitZ, _editor.Camera!.Rotation);

  /// <summary>
  /// Sends a request that must succeed.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Answer.</returns>
  private async Task<JsonElement> Ok(string route, params (string, string)[] parameters)
  {
    InspectResponse answer = await _editor.Send(_actions, route, parameters);
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    return JsonDocument.Parse(answer.Json).RootElement;
  }

  /// <summary>
  /// Checks that two vectors are nearly equal.
  /// </summary>
  /// <param name="expected">Expected.</param>
  /// <param name="actual">Actual.</param>
  private static void AssertNear(Vector3 expected, Vector3 actual) =>
    Assert.True(Vector3.Distance(expected, actual) < Tolerance, $"Expected {expected}, got {actual}.");

  #region Pose

  /// <summary>
  /// A position is given in the coordinates of the map (default) or of Stride, and doesn't turn the camera.
  /// </summary>
  [Fact]
  public async Task Position_InMapOrStrideCoordinates_DirectionStays()
  {
    // Arrange: A tilted camera, as a machinima may leave it.
    Quaternion tilted = Quaternion.RotationYawPitchRoll(1, 0.5f, 0.3f);
    _editor.Camera = new InspectCamera(Vector3.Zero, tilted);

    // Act + Assert: Coordinates of the map; the answer tells both.
    JsonElement answer = await Ok("set-camera", ("position", "10, 20,1.7"));
    Assert.Equal(new Vector3(10, 1.7f, -20), Position);
    Assert.Equal("[10,20,1.7]", answer.GetProperty("levelPosition").GetRawText());

    // Act + Assert: Stride's coordinates.
    await Ok("set-camera", ("position", "10,20,30"), ("coordinates", "Stride"));
    Assert.Equal(new Vector3(10, 20, 30), Position);

    // Assert: Nothing was asked about the direction.
    Assert.Equal(tilted, _editor.Camera.Rotation);
  }

  /// <summary>
  /// Yaw and pitch change on their own: what isn't given stays, and so does the position.
  /// </summary>
  [Fact]
  public async Task YawAndPitch_WhatIsNotGivenStays()
  {
    // Act + Assert: Left turn: along −X in both coordinates.
    await Ok("set-camera", ("yaw", "90"));
    AssertNear(new Vector3(-1, 0, 0), Forward);

    // Act + Assert: Then down by 45°, still along −X.
    await Ok("set-camera", ("pitch", "-45"));
    AssertNear(Vector3.Normalize(new Vector3(-1, -1, 0)), Forward);

    // Act + Assert: Straight down and level again: the yaw is not lost on the way.
    await Ok("set-camera", ("pitch", "-90"));
    AssertNear(-Vector3.UnitY, Forward);
    await Ok("set-camera", ("pitch", "0"));
    AssertNear(new Vector3(-1, 0, 0), Forward);
    Assert.Equal(new Vector3(1, 2, 3), Position);
  }

  /// <summary>
  /// A point to look at is seen from the new position, if one is given with it.
  /// </summary>
  [Fact]
  public async Task LookAt_FromTheNewPosition()
  {
    // Act: Both at once, in the map's coordinates.
    await Ok("set-camera", ("position", "0,0,10"), ("lookAt", "10,0,0"));

    // Assert: Along +X and down.
    AssertNear(new Vector3(0, 10, 0), Position);
    AssertNear(Vector3.Normalize(new Vector3(1, -1, 0)), Forward);

    // Act + Assert: Alone, from where the camera is.
    await Ok("set-camera", ("lookAt", "0,5,10"));
    AssertNear(new Vector3(0, 10, 0), Position);
    AssertNear(new Vector3(0, 0, -1), Forward);
  }

  /// <summary>
  /// A pose that is incomplete, contradictory or out of range is refused, and the camera stays.
  /// </summary>
  [Theory]
  [InlineData("position=1,2")]
  [InlineData("position=1,2,200000")]
  [InlineData("position=")]
  [InlineData("lookAt=0,0,0&yaw=1")]
  [InlineData("lookAt=0,0,0&pitch=1")]
  [InlineData("lookAt=1,-3,2")] // where the camera is
  [InlineData("yaw=361")]
  [InlineData("pitch=-91")]
  [InlineData("coordinates=stride")]
  [InlineData("position=1,2,3&coordinates=unity")]
  [InlineData("")]
  public async Task BadPose_CameraStays(string query)
  {
    // Arrange
    InspectCamera? before = _editor.Camera;
    (string, string)[] parameters = query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => pair.Split('=')).Select(pair => (pair[0], pair[1])).ToArray();

    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-camera", parameters);

    // Assert: Refused, nothing moved.
    Assert.True(answer.StatusCode == InspectResponse.BadRequest, answer.Json);
    Assert.Equal(before, _editor.Camera);
  }

  /// <summary>
  /// Without a main camera there is nothing to move.
  /// </summary>
  [Fact]
  public async Task NoCamera_IsConflict()
  {
    // Arrange
    _editor.Camera = null;

    // Act + Assert: A conflict, not a wrong request.
    Assert.Equal(InspectResponse.Conflict, (await _editor.Send(_actions, "set-camera", ("yaw", "1"))).StatusCode);
  }

  #endregion

  #region Frame

  /// <summary>
  /// The whole level, one object or a box can be framed, from the current direction or another one.
  /// </summary>
  [Fact]
  public async Task Frame_WholeLevelObjectOrBox()
  {
    // Act: The first from the current direction, the others from a new one.
    await Ok("camera/frame");
    await Ok("camera/frame", ("kind", "Areas"), ("id", "1"), ("pitch", "-90"));
    await Ok("camera/frame", ("box", "1,2,3,4,5,6"), ("yaw", "180"));

    // Assert: The box is that of the area.
    var area = new BoundingBox(new Vector3(1, 3, -7), new Vector3(5, 9, -2));
    Assert.Equal([(Level, null, null), (area, null, -MathUtil.PiOverTwo), (area, MathUtil.Pi, null)], _editor.LevelReal.Frames);
  }

  /// <summary>
  /// What doesn't exist, has no place or is given wrongly cannot be framed.
  /// </summary>
  [Theory]
  [InlineData("kind=areas&id=99", InspectResponse.NotFound)]
  [InlineData("kind=areas&id=3", InspectResponse.NotFound)] // removed
  [InlineData("kind=pieces&id=1", InspectResponse.NotFound)]
  [InlineData("kind=areas&id=2", InspectResponse.Conflict)] // has no bounds
  [InlineData("kind=strings&id=0", InspectResponse.BadRequest)] // has no place in the level
  [InlineData("kind=areas", InspectResponse.BadRequest)]
  [InlineData("kind=&id=1", InspectResponse.BadRequest)]
  [InlineData("id=1", InspectResponse.BadRequest)]
  [InlineData("box=1,2,3,4,5,6&id=1", InspectResponse.BadRequest)]
  [InlineData("box=1,2,3,4,5,0", InspectResponse.BadRequest)]
  [InlineData("pitch=100", InspectResponse.BadRequest)]
  public async Task Frame_NotPossible_CameraStays(string query, int expected)
  {
    // Arrange
    (string, string)[] parameters = query.Split('&').Select(pair => pair.Split('=')).Select(pair => (pair[0], pair[1])).ToArray();

    // Act
    InspectResponse answer = await _editor.Send(_actions, "camera/frame", parameters);

    // Assert: Refused with the matching status code, nothing moved.
    Assert.True(answer.StatusCode == expected, $"{answer.StatusCode} {answer.Json}");
    Assert.Empty(_editor.LevelReal.Frames);
  }

  /// <summary>
  /// Without a camera or a level, framing is a conflict.
  /// </summary>
  [Fact]
  public async Task Frame_NothingThere_IsConflict()
  {
    // Act + Assert: No camera.
    _editor.LevelReal.HasCamera = false;
    Assert.Equal(InspectResponse.Conflict, (await _editor.Send(_actions, "camera/frame")).StatusCode);

    // Act + Assert: No level.
    _editor.LevelReal.HasCamera = true;
    _editor.LevelReal.ShownBounds = null;
    _world = null;
    Assert.Equal(InspectResponse.Conflict, (await _editor.Send(_actions, "camera/frame")).StatusCode);
    Assert.Equal(InspectResponse.Conflict, (await _editor.Send(_actions, "camera/frame", ("kind", "areas"), ("id", "1"))).StatusCode);
    Assert.Empty(_editor.LevelReal.Frames);
  }

  /// <summary>
  /// When no level is shown because of the theme catalog, the reason says so instead of asking for a new level.
  /// </summary>
  [Fact]
  public async Task Frame_LevelHidden_TellsWhy()
  {
    // Arrange
    _editor.LevelReal.ShownBounds = null;
    _editor.LevelReal.Problems = ["Broken."];

    // Act
    InspectResponse answer = await _editor.Send(_actions, "camera/frame");

    // Assert
    Assert.Equal(InspectResponse.Conflict, answer.StatusCode);
    Assert.Contains("Broken", answer.Json);
  }

  #endregion
}
