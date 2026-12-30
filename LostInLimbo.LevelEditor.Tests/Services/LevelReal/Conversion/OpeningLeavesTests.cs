using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Tests for <see cref="OpeningLeaves"/>.
/// </summary>
public sealed class OpeningLeavesTests
{
  /// <summary>
  /// Parts with the same hinge belong to one leaf; one that doesn't move belongs to none.
  /// </summary>
  [Fact]
  public void NumberOf_SameHinge_SameLeaf()
  {
    // Arrange
    ThmAsset door = HingedOpenings.Catalog().Assets.Assets[TestCatalogs.DoorKey];

    // Act + Assert: First leaf, bar, second leaf, handle of the first.
    Assert.Equal([1, 0, 2, 1], door.Components.Select(component => OpeningLeaves.NumberOf(door, component)));
  }

  /// <summary>
  /// A part turns only if it may move and its hinge has a usable angle.
  /// </summary>
  /// <param name="moves">Whether it may move.</param>
  /// <param name="angle">Angle of its hinge; null for no hinge.</param>
  /// <param name="expected">Whether it turns.</param>
  [Theory]
  [InlineData(true, 90f, true)]
  [InlineData(true, -180f, true)]
  [InlineData(false, 90f, false)]
  [InlineData(true, null, false)]
  [InlineData(true, 0f, false)]
  [InlineData(true, 181f, false)]
  [InlineData(true, float.NaN, false)]
  public void IsOnHinge_NeedsUsableHinge(bool moves, float? angle, bool expected)
  {
    // Arrange
    var component = new ThmOpeningComponent { Asset = TestCatalogs.LeafKey, Moves = moves, Hinge = angle is { } value ? new ThmHinge { OpenAngle = value } : null };

    // Act + Assert
    Assert.Equal(expected, OpeningLeaves.IsOnHinge(component));
  }
}
