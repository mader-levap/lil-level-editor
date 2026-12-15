using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// The parts of a ladder. Stride coordinates.
/// </summary>
/// <param name="Rails">The −X rail, then the +X rail.</param>
/// <param name="Rungs">One rung per <see cref="LadderLayout.RungSpacing"/>, from the bottom up.</param>
public sealed record LadderParts(IReadOnlyList<LevelBox> Rails, IReadOnlyList<LevelBox> Rungs);

/// <summary>
/// Lays out a <c>debug.feat.ladder</c> piece as two rails with rungs (UNDERTAKING_03, "Pieces by key"). Engine-free.
/// </summary>
/// <remarks>
/// Local frame, library axes (Z up): the pivot is the bottom middle of the wall face the ladder stands on, on the
/// floor; local +Y points away from the wall; the scale is (1, 1, height), the height reaching the floor above. The
/// measures below are for scale 1 across; local X and Y are multiplied by the scale's X and Y. The rails stand
/// <see cref="StandOff"/> off the wall and run the full height; a rung sits at every multiple of
/// <see cref="RungSpacing"/> below the top, between the rails and centred in their depth.
/// </remarks>
public static class LadderLayout
{
  /// <summary>Width across the rails' outer faces, metres.</summary>
  public const float Width = 0.45f;

  /// <summary>Rail cross-section (width and depth), metres.</summary>
  public const float RailSize = 0.05f;

  /// <summary>Gap between the wall and the rails, metres.</summary>
  public const float StandOff = 0.1f;

  /// <summary>Distance between rungs, and from the floor to the first, metres.</summary>
  public const float RungSpacing = 0.3f;

  /// <summary>Rung cross-section (depth and height), metres.</summary>
  public const float RungSize = 0.03f;

  /// <summary>
  /// Lays out the rails and rungs.
  /// </summary>
  /// <param name="position">Piece position (the pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale: X and Y multiply the ladder's measures, Z is its height in metres; each positive and finite.</param>
  /// <returns>The parts, Stride coordinates.</returns>
  /// <exception cref="ArgumentOutOfRangeException">A scale component is not positive and finite.</exception>
  public static LadderParts Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
  {
    if (!(IsSize(scale.X) && IsSize(scale.Y) && IsSize(scale.Z)))
      throw new ArgumentOutOfRangeException(nameof(scale), scale, "Each scale component must be positive and finite.");
    float height = scale.Z;
    float outer = Width / 2.0f * scale.X, inner = (Width / 2.0f - RailSize) * scale.X;
    float front = StandOff * scale.Y, back = (StandOff + RailSize) * scale.Y;

    var rails = new[]
    {
      LocalFrame.ToStrideBox(position, rotation, new NumVector3(-outer, front, 0.0f), new NumVector3(-inner, back, height)),
      LocalFrame.ToStrideBox(position, rotation, new NumVector3(inner, front, 0.0f), new NumVector3(outer, back, height)),
    };

    float middle = (front + back) / 2.0f, halfDepth = RungSize / 2.0f * scale.Y, halfHeight = RungSize / 2.0f;
    var rungs = new List<LevelBox>();
    for (int index = 1; index * RungSpacing + halfHeight < height; index++)
    {
      float z = index * RungSpacing;
      rungs.Add(LocalFrame.ToStrideBox(position, rotation,
        new NumVector3(-inner, middle - halfDepth, z - halfHeight), new NumVector3(inner, middle + halfDepth, z + halfHeight)));
    }
    return new LadderParts(rails, rungs);
  }

  /// <summary>Whether a value is a usable size: positive and finite.</summary>
  private static bool IsSize(float value) => float.IsFinite(value) && value > 0.0f;
}
