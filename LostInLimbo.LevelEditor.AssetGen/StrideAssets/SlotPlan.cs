using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// A slot of a changed model asset.
/// </summary>
/// <param name="Name">Name it gets.</param>
/// <param name="Existing">Index of the slot it was; null for a new one.</param>
public sealed record PlannedSlot(string Name, int? Existing);

/// <summary>
/// Works out how the slots of a model asset follow the catalog while keeping what was set in Game Studio.
/// </summary>
public static class SlotPlan
{
  /// <summary>
  /// Arranges the slots.
  /// </summary>
  /// <param name="existing">Names in the asset.</param>
  /// <param name="wanted">Names in the catalog.</param>
  /// <returns>All slots in the order of the catalog.</returns>
  public static IReadOnlyList<PlannedSlot> Arrange(IReadOnlyList<string> existing, IReadOnlyList<string> wanted)
  {
    ArgumentNullException.ThrowIfNull(existing);
    ArgumentNullException.ThrowIfNull(wanted);

    var free = Enumerable.Range(0, existing.Count).ToList();
    var slots = new PlannedSlot[wanted.Count];
    for (int i = 0; i < wanted.Count; i++)
    {
      int index = free.FindIndex(candidate => string.Equals(existing[candidate], wanted[i], StringComparison.Ordinal));
      slots[i] = new PlannedSlot(wanted[i], index < 0 ? null : free[index]);
      if (index >= 0) free.RemoveAt(index);
    }

    // One gone and one new: it was renamed. With more of them nobody can tell which is which.
    int added = Array.FindIndex(slots, slot => slot.Existing == null);
    if (free.Count == 1 && added >= 0 && slots.Count(slot => slot.Existing == null) == 1)
      slots[added] = slots[added] with { Existing = free[0] };
    return slots;
  }

  /// <summary>
  /// Describes the changes.
  /// </summary>
  /// <param name="existing">Names in the asset.</param>
  /// <param name="slots">Arranged slots.</param>
  /// <returns>For example <c>slot "seat" added</c>; null when nothing changes.</returns>
  public static string? Describe(IReadOnlyList<string> existing, IReadOnlyList<PlannedSlot> slots)
  {
    ArgumentNullException.ThrowIfNull(existing);
    ArgumentNullException.ThrowIfNull(slots);

    var changes = new List<string>();
    foreach (PlannedSlot slot in slots)
    {
      if (slot.Existing is not { } index) changes.Add($"slot \"{slot.Name}\" added");
      else if (existing[index] != slot.Name) changes.Add($"slot \"{existing[index]}\" renamed to \"{slot.Name}\"");
    }
    for (int i = 0; i < existing.Count; i++)
      if (slots.All(slot => slot.Existing != i)) changes.Add($"slot \"{existing[i]}\" removed");

    int[] kept = slots.Where(slot => slot.Existing != null).Select(slot => slot.Existing!.Value).ToArray();
    if (!kept.SequenceEqual(kept.Order())) changes.Add("slots put in the order of the catalog");
    return changes.Count == 0 ? null : string.Join(", ", changes);
  }
}
