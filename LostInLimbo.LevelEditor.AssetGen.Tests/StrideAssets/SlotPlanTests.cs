using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.StrideAssets;

/// <summary>
/// Tests of <see cref="SlotPlan"/>.
/// </summary>
public class SlotPlanTests
{
  /// <summary>
  /// Slots are kept by name, added, removed, renamed and sorted.
  /// </summary>
  /// <param name="existing">Slots of the asset, separated by spaces.</param>
  /// <param name="wanted">Slots of the catalog.</param>
  /// <param name="origins">Where each slot of the catalog comes from; "-" for a new one.</param>
  /// <param name="description">What changes; null for nothing.</param>
  [Theory]
  [InlineData("a b", "a b", "0 1", null)]
  [InlineData("a b", "b a", "1 0", "slots put in the order of the catalog")]
  [InlineData("a", "a b", "0 -", "slot \"b\" added")]
  [InlineData("a", "b a", "- 0", "slot \"b\" added")]
  [InlineData("a b", "b", "1", "slot \"a\" removed")]
  [InlineData("a b", "a c", "0 1", "slot \"b\" renamed to \"c\"")]
  [InlineData("a b", "c d", "- -", "slot \"c\" added, slot \"d\" added, slot \"a\" removed, slot \"b\" removed")]
  public void Arrange_FollowsCatalog(string existing, string wanted, string origins, string? description)
  {
    // Act
    IReadOnlyList<PlannedSlot> slots = SlotPlan.Arrange(existing.Split(' '), wanted.Split(' '));

    // Assert
    Assert.Equal(wanted.Split(' '), slots.Select(slot => slot.Name));
    Assert.Equal(origins, string.Join(' ', slots.Select(slot => slot.Existing?.ToString() ?? "-")));
    Assert.Equal(description, SlotPlan.Describe(existing.Split(' '), slots));
  }
}
