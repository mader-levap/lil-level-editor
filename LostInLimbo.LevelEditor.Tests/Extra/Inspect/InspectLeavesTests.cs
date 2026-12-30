using System.Text.Json;
using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;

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

  /// <summary>A door with two leaves and one with a single leaf.</summary>
  private readonly Leaf[] _leaves = [new(3, 1, HingedOpenings.Left), new(3, 2, HingedOpenings.Right), new(8, 1, HingedOpenings.Left)];

  /// <summary>
  /// Creates the handler.
  /// </summary>
  public InspectLeavesTests()
  {
    _actions = new InspectActions(new InspectLeaves(_editor.Gate, _editor.Host));
    _editor.LevelReal.Leaves = _leaves;
  }

  /// <summary>
  /// The leaves are listed with their state, on request only those of one door.
  /// </summary>
  [Fact]
  public async Task Leaves_Lists()
  {
    // Arrange
    _leaves[1].MoveTo(0.5f);

    // Act
    InspectResponse all = await _editor.Send(_actions, "leaves", ("offset", "1")), one = await _editor.Send(_actions, "leaves", ("opening", "8"));

    // Assert
    Assert.Equal("""{"total":3,"offset":1,"count":2,"items":[{"opening":3,"leaf":2,"openness":0,"target":0.5,"openAngle":-90},{"opening":8,"leaf":1,"openness":0,"target":0,"openAngle":90}]}""", all.Json);
    Assert.Equal(1, JsonDocument.Parse(one.Json).RootElement.GetProperty("total").GetInt32());
  }

  /// <summary>
  /// All leaves, those of a door or a single one are told to move.
  /// </summary>
  /// <param name="opening">Door; null for all.</param>
  /// <param name="leaf">Leaf; null for all of the door.</param>
  /// <param name="expected">How far open they will be.</param>
  [Theory]
  [InlineData(null, null, new[] { 0.5f, 0.5f, 0.5f })]
  [InlineData("3", null, new[] { 0.5f, 0.5f, 0.0f })]
  [InlineData("3", "2", new[] { 0.0f, 0.5f, 0.0f })]
  public async Task SetLeaves_MovesOnlyThose(string? opening, string? leaf, float[] expected)
  {
    // Arrange
    List<(string, string)> parameters = [("open", "0.5")];
    if (opening != null) parameters.Add(("opening", opening));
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
