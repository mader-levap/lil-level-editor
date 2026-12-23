using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One material slot's run of indices in a split index list.
/// </summary>
/// <param name="Start">First index of the run.</param>
/// <param name="Count">Number of indices in the run (a multiple of 3).</param>
public readonly record struct IndexRun(int Start, int Count);

/// <summary>
/// Indices of a box mesh reordered into three contiguous runs, one per material slot.
/// </summary>
/// <param name="Indices">Reordered triangle-list indices: slot 0's triangles, then slot 1's, then slot 2's.</param>
/// <param name="Runs">Run of each slot (index 0, 1, 2) in <see cref="Indices"/>.</param>
public sealed record AxisCubeSplitResult(int[] Indices, IReadOnlyList<IndexRun> Runs);

/// <summary>
/// Splits the triangles of an axis-aligned box mesh (Stride local space) into three material slots by the
/// <b>library</b> axis their sides face, for notch fillers whose finishes differ per axis. Engine-free.
/// </summary>
/// <remarks>
/// Library → Stride swaps Y and Z (library local Y is Stride local Z; see <see cref="LevelCoordinates"/>), so:
/// slot 0 (finish X) = triangles with Stride normal ±X, slot 1 (finish Y) = ±Z, slot 2 (finish Z) = ±Y.
/// Triangle order within a slot is kept.
/// </remarks>
public static class AxisCubeSplit
{
  /// <summary>Number of material slots: one per axis.</summary>
  public const int SlotCount = 3;

  /// <summary>Slot of the sides perpendicular to library X (Stride X).</summary>
  public const int SlotX = 0;

  /// <summary>Slot of the sides perpendicular to library Y (Stride Z).</summary>
  public const int SlotY = 1;

  /// <summary>Slot of the sides perpendicular to library Z (Stride Y).</summary>
  public const int SlotZ = 2;

  /// <summary>Vertices per triangle.</summary>
  private const int TriangleSize = 3;

  /// <summary>Smallest dominant normal component accepted as axis-aligned.</summary>
  private const float AxisAlignedThreshold = 0.99f;

  /// <summary>
  /// Splits a triangle list into the three slots.
  /// </summary>
  /// <param name="normals">Vertex normals, Stride local space, indexed by <paramref name="indices"/>.</param>
  /// <param name="indices">Triangle-list indices.</param>
  /// <returns>Reordered indices and the run of each slot.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">
  /// The index count is not a multiple of 3, an index is out of range, or a triangle does not face along one axis.
  /// </exception>
  public static AxisCubeSplitResult Split(IReadOnlyList<Vector3> normals, IReadOnlyList<int> indices)
  {
    ArgumentNullException.ThrowIfNull(normals);
    ArgumentNullException.ThrowIfNull(indices);
    if (indices.Count % TriangleSize != 0)
    {
      throw new ArgumentException("Index count must be a multiple of 3 (triangle list).", nameof(indices));
    }

    var slots = new List<int>[SlotCount];
    for (int slot = 0; slot < SlotCount; slot++) slots[slot] = [];

    for (int first = 0; first < indices.Count; first += TriangleSize)
    {
      // The triangle's normal: sum of its vertex normals (a flat box face has equal ones).
      Vector3 normal = Vector3.Zero;
      for (int corner = 0; corner < TriangleSize; corner++)
      {
        int index = indices[first + corner];
        if (index < 0 || index >= normals.Count)
        {
          throw new ArgumentException($"Index {index} is out of range.", nameof(indices));
        }
        normal += normals[index];
      }

      List<int> target = slots[SlotOf(normal, first / TriangleSize)];
      for (int corner = 0; corner < TriangleSize; corner++) target.Add(indices[first + corner]);
    }

    var reordered = new int[indices.Count];
    var runs = new IndexRun[SlotCount];
    int start = 0;
    for (int slot = 0; slot < SlotCount; slot++)
    {
      slots[slot].CopyTo(reordered, start);
      runs[slot] = new IndexRun(start, slots[slot].Count);
      start += slots[slot].Count;
    }
    return new AxisCubeSplitResult(reordered, runs);
  }

  /// <summary>
  /// Slot of a triangle by its (unnormalized) normal.
  /// </summary>
  /// <param name="normal">Triangle normal, Stride local space.</param>
  /// <param name="triangle">Triangle number, for the error message.</param>
  /// <returns>The slot.</returns>
  /// <exception cref="ArgumentException">The normal does not point along one axis.</exception>
  private static int SlotOf(Vector3 normal, int triangle)
  {
    float length = normal.Length();
    if (length > 0.0f)
    {
      Vector3 unit = normal / length;
      if (MathF.Abs(unit.X) >= AxisAlignedThreshold) return SlotX;
      if (MathF.Abs(unit.Z) >= AxisAlignedThreshold) return SlotY;
      if (MathF.Abs(unit.Y) >= AxisAlignedThreshold) return SlotZ;
    }
    throw new ArgumentException($"Triangle {triangle} does not face along one axis (normal {normal}).");
  }
}
