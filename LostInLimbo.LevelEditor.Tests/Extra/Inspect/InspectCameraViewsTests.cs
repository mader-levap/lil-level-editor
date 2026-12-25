using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for the route <c>camera/views</c> (<see cref="InspectCameraViews"/>) with a generated room and a fake editor.
/// </summary>
public sealed class InspectCameraViewsTests
{
  /// <summary>Route under test.</summary>
  private const string Route = "camera/views";

  /// <summary>A finished world; only read.</summary>
  private static readonly Lazy<LilWorld> Room = new(() => GeneratedRooms.Steps("views-1").Last());

  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>World shown; null for none.</summary>
  private LilWorld? _world = Room.Value;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectCameraViewsTests()
  {
    _actions = new InspectActions(new InspectCameraCommands(
      _editor.Gate, () => new InspectSnapshot(GenerationStatus.Default, _world, null, 0, _editor.Camera), _editor.Host));
  }

  /// <summary>First entity that is there.</summary>
  private static LilEntity AnyEntity => Room.Value.Map.Entities.First(entity => !entity.Removed);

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
  /// Sends a request that must be refused.
  /// </summary>
  /// <param name="status">Expected status code.</param>
  /// <param name="reason">Expected part of the reason.</param>
  /// <param name="parameters">Parameters.</param>
  /// <returns>Task.</returns>
  private async Task Refused(int status, string reason, params (string, string)[] parameters)
  {
    InspectResponse answer = await _editor.Send(_actions, Route, parameters);
    Assert.True(answer.StatusCode == status, $"{answer.StatusCode} {answer.Json}");
    Assert.Contains(reason, JsonDocument.Parse(answer.Json).RootElement.GetProperty("error").GetString());
  }

  /// <summary>
  /// A pose from the answer, given to set-camera unchanged, looks at the object. Asking alone doesn't move the camera.
  /// </summary>
  [Theory]
  [InlineData("entities")]
  [InlineData("openings")]
  public async Task Views_GivenToSetCamera_LookAtTheObject(string kind)
  {
    // Arrange
    LilMap map = Room.Value.Map;
    int id = kind == "entities" ? AnyEntity.Id : map.Openings.First(opening => !opening.Removed).Id;
    LilPiece? drawn = map.Pieces.Find(piece => piece.Source.Kind == EnPieceSource.Entity && piece.Source.Id == id);
    Vector3 middle = (kind == "entities" ? ViewTargets.Of(map, map.Entities[id - 1], drawn) : ViewTargets.Of(map.Openings[id - 1])).Box.Center;
    InspectCamera? before = _editor.Camera;

    // Act
    JsonElement answer = await Ok(Route, ("kind", kind), ("id", $"{id}"));

    // Assert: It tells what it is about, and the camera stayed.
    Assert.Equal(kind, answer.GetProperty("target").GetProperty("kind").GetString());
    Assert.Equal(id, answer.GetProperty("target").GetProperty("id").GetInt32());
    Assert.NotEqual(0, answer.GetProperty("target").GetProperty("key").GetString()!.Length);
    Assert.Equal(before, _editor.Camera);

    // Assert: Each pose looks at the middle of the object.
    JsonElement[] views = [.. answer.GetProperty("views").EnumerateArray()];
    Assert.InRange(views.Length, 1, 3);
    foreach (JsonElement view in views)
    {
      await Ok("set-camera", ("position", view.GetProperty("position").GetRawText().Trim('[', ']')), ("yaw", view.GetProperty("yaw").GetRawText()),
               ("pitch", view.GetProperty("pitch").GetRawText()));
      Vector3 toMiddle = middle - _editor.Camera!.Position;
      float distance = toMiddle.Length();
      Vector3 looksAt = _editor.Camera.Position + Vector3.Transform(-Vector3.UnitZ, _editor.Camera.Rotation) * distance;
      Assert.True(Vector3.Distance(looksAt, middle) < 0.02f, $"{view}: {looksAt} instead of {middle}");
      Assert.InRange(view.GetProperty("visible").GetSingle(), 0.01f, 1.0f);
      Assert.InRange(view.GetProperty("yaw").GetSingle(), 0.0f, 359.95f);
    }
  }

  /// <summary>
  /// Nearly everything in generated rooms can be seen, with what is in the way named otherwise.
  /// </summary>
  [Fact]
  public async Task Views_AllOfARoom_MostAreSeen()
  {
    // Arrange
    LilMap map = Room.Value.Map;
    (string Kind, int Id)[] objects =
    [
      .. map.Entities.Where(entity => !entity.Removed).Select(entity => ("entities", entity.Id)),
      .. map.Openings.Where(opening => !opening.Removed).Select(opening => ("openings", opening.Id)),
      .. map.Features.Where(feature => !feature.Removed).Select(feature => ("features", feature.Id)),
    ];
    int seen = 0;
    var badlySeen = new List<string>();

    foreach ((string kind, int id) in objects)
    {
      // Act
      JsonElement answer = await Ok(Route, ("kind", kind), ("id", $"{id}"), ("limit", "1"));

      // Assert: A view, or a reason.
      if (answer.GetProperty("views").GetArrayLength() == 0)
        Assert.NotEqual(0, answer.GetProperty("hiddenBy").GetArrayLength());
      if (answer.GetProperty("views").EnumerateArray().Any(view => view.GetProperty("visible").GetSingle() >= 0.5f))
        seen++;
      else
        badlySeen.Add(answer.GetRawText());
    }

    // Assert: Hardly anything stands so that not even half of it can be seen.
    Assert.True(seen >= objects.Length * 0.9, $"Only {seen} of {objects.Length}: {string.Join('\n', badlySeen)}");
  }

  /// <summary>
  /// What is asked wrongly is refused with the reason; for other kinds it names the way to look at them.
  /// </summary>
  [Fact]
  public async Task BadParameters_AreRefused()
  {
    // Act + Assert
    await Refused(InspectResponse.BadRequest, "'kind' is required", ("id", "1"));
    await Refused(InspectResponse.BadRequest, "'id' is required", ("kind", "entities"));
    await Refused(InspectResponse.BadRequest, "camera/frame", ("kind", "areas"), ("id", "1"));
    await Refused(InspectResponse.BadRequest, "from 1 to 8", ("kind", "entities"), ("id", "1"), ("limit", "0"));
    await Refused(InspectResponse.BadRequest, "from 1 to 8", ("kind", "entities"), ("id", "1"), ("limit", "9"));
    await Refused(InspectResponse.NotFound, "99999", ("kind", "entities"), ("id", "99999"));
  }

  /// <summary>
  /// Without a level, pieces, camera or picture there is nothing to answer from.
  /// </summary>
  [Fact]
  public async Task NothingToSee_IsConflict()
  {
    // Arrange
    (string, string)[] query = [("kind", "openings"), ("id", "1")];

    // Act + Assert: Minimized window, no camera, level hidden because of its catalog.
    _editor.Lens = _editor.Lens! with { AspectRatio = float.NaN };
    await Refused(InspectResponse.Conflict, "window/restore", query);
    _editor.Lens = null;
    await Refused(InspectResponse.Conflict, "no main camera", query);
    _editor.Lens = new FakeInspectHost().Lens;
    _editor.LevelReal.Problems = ["Broken."];
    await Refused(InspectResponse.Conflict, "Broken", query);
    _editor.LevelReal.Problems = [];

    // Act + Assert: A map without pieces yet, then none at all.
    _world = new LilWorld { Map = new LilMap { Openings = [new LilOpening { Id = 1, Rect = new LilFaceRect(EnDimension.Y, 5, 2, 0, 1, 2) }] } };
    await Refused(InspectResponse.Conflict, "Nothing is drawn yet", query);
    _world = null;
    await Refused(InspectResponse.Conflict, "", query);
  }

  /// <summary>
  /// As it only reads, it also works while the menu is open and while a machinima plays.
  /// </summary>
  [Fact]
  public async Task MenuOpenOrMachinimaPlays_StillAnswers()
  {
    // Arrange
    _editor.IsModalOpen = true;
    _editor.IsPlaying = true;

    // Act + Assert
    JsonElement answer = await Ok(Route, ("kind", "Entities"), ("id", $"{AnyEntity.Id}"), ("limit", "8"));
    Assert.InRange(answer.GetProperty("views").GetArrayLength(), 1, 8);
  }
}
