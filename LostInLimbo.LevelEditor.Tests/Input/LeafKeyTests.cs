using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;
using Stride.Core.Mathematics;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Tests.Input;

/// <summary>
/// Tests for <see cref="LeafKey"/>.
/// </summary>
public sealed class LeafKeyTests
{
  /// <summary>Leaf at every point.</summary>
  private readonly Leaf _leaf = HingedOpenings.Leaf(1, 1, HingedOpenings.Left);

  /// <summary>Points that were asked for.</summary>
  private readonly List<Vector2> _asked = [];

  /// <summary>What draws the level.</summary>
  private readonly FakeLevelRealService _level = new();

  /// <summary>Creates the level with the leaf.</summary>
  public LeafKeyTests() => _level.FindLeaf = point =>
  {
    _asked.Add(point);
    return _leaf;
  };

  /// <summary>Presses F.</summary>
  private void Press(Vector2? pointer, bool isOverUi = false, bool isCaptured = false, Keys? held = null) =>
    LeafKey.Update(new GameInput(() => true, key => key == Keys.F || key == held, () => isCaptured), key => key == Keys.F, pointer, isOverUi, _level);

  /// <summary>
  /// The key opens the leaf under the pointer, and closes it again. While the pointer is hidden, the middle counts, also over the UI.
  /// </summary>
  [Fact]
  public void Update_Pressed_TogglesLeafUnderPointer()
  {
    // Act + Assert
    Press(new Vector2(0.2f, 0.7f));
    Assert.Equal(1.0f, _leaf.Target);
    Press(null, isOverUi: true);
    Assert.Equal(0.0f, _leaf.Target);
    Assert.Equal([new Vector2(0.2f, 0.7f), new Vector2(0.5f)], _asked);
  }

  /// <summary>
  /// Over the UI, while typing and with Ctrl or Alt nothing happens, nor without a leaf or a press.
  /// </summary>
  [Fact]
  public void Update_NotMeant_DoesNothing()
  {
    // Act
    Press(Vector2.Zero, isOverUi: true);
    Press(Vector2.Zero, isCaptured: true);
    Press(Vector2.Zero, held: Keys.LeftCtrl);
    LeafKey.Update(new GameInput(() => true, _ => true, () => false), _ => false, Vector2.Zero, false, _level);
    Assert.Empty(_asked);
    _level.FindLeaf = _ => null;
    Press(Vector2.Zero);

    // Assert
    Assert.Equal(0.0f, _leaf.Target);
  }
}
