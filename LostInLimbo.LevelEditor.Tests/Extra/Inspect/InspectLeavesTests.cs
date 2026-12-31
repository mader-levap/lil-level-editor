using System.Numerics;
using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectLeaves"/> with fake services.
/// </summary>
public sealed class InspectLeavesTests
{
  /// <summary>Fake editor.</summary>
  private readonly FakeInspectHost _editor = new();

  /// <summary>Handler under test.</summary>
  private readonly InspectActions _actions;

  /// <summary>A door with two leaves, one with a single leaf, and an entity with the same id as that and a part that slides 0.5 m.</summary>
  private readonly Leaf[] _leaves =
  [
    HingedOpenings.Leaf(3, 1, HingedOpenings.Left), HingedOpenings.Leaf(3, 2, HingedOpenings.Right), HingedOpenings.Leaf(8, 1, HingedOpenings.Left),
    new(EnPieceSource.Entity, 8, 1, new LeafMotion(EnDimension.Z, 0, new Vector3(0.3f, 0, 0.4f))),
  ];

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectLeavesTests()
  {
    _actions = new InspectActions(new InspectLeaves(_editor.Gate, _editor.Host));
    _editor.LevelReal.Leaves = _leaves;
  }

  /// <summary>
  /// The leaves are listed with their state, on request only those of one door or entity.
  /// </summary>
  [Fact]
  public async Task Leaves_Lists()
  {
    // Arrange
    _leaves[1].MoveTo(0.5f);

    // Act
    InspectResponse all = await _editor.Send(_actions, "leaves", ("offset", "1")), one = await _editor.Send(_actions, "leaves", ("opening", "8")),
      part = await _editor.Send(_actions, "leaves", ("entity", "8"));

    // Assert
    Assert.Equal("""{"total":4,"offset":1,"count":3,"items":[{"opening":3,"leaf":2,"openness":0,"target":0.5,"openAngle":-90},{"opening":8,"leaf":1,"openness":0,"target":0,"openAngle":90},{"entity":8,"leaf":1,"openness":0,"target":0,"slide":0.5}]}""", all.Json);
    Assert.Contains("\"total\":1,", one.Json);
    Assert.Contains("\"opening\":8", one.Json);
    Assert.Contains("\"total\":1,", part.Json);
    Assert.Contains("\"entity\":8", part.Json);
  }

  /// <summary>
  /// All leaves, those of a door or entity, or a single one are told to move.
  /// </summary>
  /// <param name="opening">Door; null for all.</param>
  /// <param name="entity">Entity; null for all.</param>
  /// <param name="leaf">Leaf; null for all of the door or entity.</param>
  /// <param name="expected">How far open they will be.</param>
  [Theory]
  [InlineData(null, null, null, new[] { 0.5f, 0.5f, 0.5f, 0.5f })]
  [InlineData("3", null, null, new[] { 0.5f, 0.5f, 0.0f, 0.0f })]
  [InlineData("3", null, "2", new[] { 0.0f, 0.5f, 0.0f, 0.0f })]
  [InlineData("8", null, null, new[] { 0.0f, 0.0f, 0.5f, 0.0f })]
  [InlineData(null, "8", null, new[] { 0.0f, 0.0f, 0.0f, 0.5f })]
  [InlineData(null, "8", "1", new[] { 0.0f, 0.0f, 0.0f, 0.5f })]
  public async Task SetLeaves_MovesOnlyThose(string? opening, string? entity, string? leaf, float[] expected)
  {
    // Arrange
    List<(string, string)> parameters = [("open", "0.5")];
    if (opening != null) parameters.Add(("opening", opening));
    if (entity != null) parameters.Add(("entity", entity));
    if (leaf != null) parameters.Add(("leaf", leaf));

    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-leaves", [.. parameters]);

    // Assert
    Assert.True(answer.StatusCode == InspectResponse.Ok, answer.Json);
    Assert.Equal(expected, _leaves.Select(known => known.Target));
    Assert.Equal(expected.Count(target => target > 0), JsonDocument.Parse(answer.Json).RootElement.GetProperty("leaves").GetInt32());
  }

  /// <summary>
  /// A wrong request is refused with the reason, and nothing moves.
  /// </summary>
  /// <param name="query">Parameters.</param>
  /// <param name="status">Status of the answer.</param>
  /// <param name="reason">Part of the message.</param>
  [Theory]
  [InlineData("", InspectResponse.BadRequest, "'open' is missing")]
  [InlineData("open=2", InspectResponse.BadRequest, "from 0 to 1")]
  [InlineData("open=1&leaf=1", InspectResponse.BadRequest, "needs 'opening'")]
  [InlineData("open=1&opening=3&entity=8", InspectResponse.BadRequest, "not both")]
  [InlineData("open=1&entity=3", InspectResponse.NotFound, "Entity 3 has no leaf")]
  [InlineData("open=1&opening=4", InspectResponse.NotFound, "Opening 4 has no leaf")]
  [InlineData("open=1&opening=8&leaf=2", InspectResponse.NotFound, "no leaf 2")]
  public async Task SetLeaves_Wrong_IsRefused(string query, int status, string reason)
  {
    // Arrange
    (string, string)[] parameters = [.. query.Split('&', StringSplitOptions.RemoveEmptyEntries).Select(pair => (pair.Split('=')[0], pair.Split('=')[1]))];

    // Act
    InspectResponse answer = await _editor.Send(_actions, "set-leaves", parameters);

    // Assert
    Assert.Equal(status, answer.StatusCode);
    Assert.Contains(reason, JsonDocument.Parse(answer.Json).RootElement.GetProperty("error").GetString());
    Assert.All(_leaves, leaf => Assert.Equal(0.0f, leaf.Target));
  }

  /// <summary>
  /// A level without doors has no leaves; that is no mistake.
  /// </summary>
  [Fact]
  public async Task NoLeaves_IsFine()
  {
    // Arrange
    _editor.LevelReal.Leaves = [];

    // Act
    InspectResponse list = await _editor.Send(_actions, "leaves"), set = await _editor.Send(_actions, "set-leaves", ("open", "1"));

    // Assert
    Assert.Equal((InspectResponse.Ok, InspectResponse.Ok), (list.StatusCode, set.StatusCode));
    Assert.Contains("\"total\":0", list.Json);
    Assert.Contains("\"leaves\":0", set.Json);
  }
}
