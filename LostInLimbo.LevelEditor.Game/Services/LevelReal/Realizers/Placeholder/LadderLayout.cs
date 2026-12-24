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
/// Lays out a <c>debug.feat.ladder</c> piece as two rails with rungs. Engine-free.
/// </summary>
/// <remarks>
/// Local frame, library axes (Z up): the pivot is the bottom middle of the ladder's side at the wall, on the wall's
/// surface and the floor; local +Y points away from the wall; the scale is (width, depth, height) in meters, the height
/// reaching the floor above. The rails' outer faces are the width apart; they stand <see cref="StandOff"/> off the wall
/// and run the full height; a rung sits at every multiple of <see cref="RungSpacing"/> below the top, between the rails
/// and centered in their depth. In a ladder too small for these measures they shrink, so nothing leaves its width and
/// depth: across to a third of the width per rail, and off the wall all in proportion to the depth.
/// </remarks>
public static class LadderLayout
{
  /// <summary>Key of the only asset drawn as rails and rungs, the ladder of the debug catalog.</summary>
  public const string Key = "debug.feat.ladder";

  /// <summary>Rail cross-section (width and depth), meters.</summary>
  public const float RailSize = 0.05f;

  /// <summary>Gap between the wall and the rails, meters.</summary>
  public const float StandOff = 0.1f;

  /// <summary>Distance between rungs, and from the floor to the first, meters.</summary>
  public const float RungSpacing = 0.3f;

  /// <summary>Rung cross-section (depth and height), meters.</summary>
  public const float RungSize = 0.03f;

  /// <summary>
  /// Lays out the rails and rungs.
  /// </summary>
  /// <param name="position">The pivot (see the remarks), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Size: the ladder's width, depth and height, meters; each positive and finite.</param>
  /// <returns>The parts, Stride coordinates.</returns>
  /// <exception cref="ArgumentOutOfRangeException">A scale component is not positive and finite.</exception>
  public static LadderParts Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
  {
    if (!(IsSize(scale.X) && IsSize(scale.Y) && IsSize(scale.Z)))
      throw new ArgumentOutOfRangeException(nameof(scale), scale, "Each scale component must be positive and finite.");
    float height = scale.Z;
    float outer = scale.X / 2.0f, inner = outer - MathF.Min(RailSize, scale.X / 3.0f);
    float shrink = MathF.Min(1.0f, scale.Y / (StandOff + RailSize));
    float front = StandOff * shrink, back = (StandOff + RailSize) * shrink;

    var rails = new[]
    {
      LocalFrame.ToStrideBox(position, rotation, new NumVector3(-outer, front, 0.0f), new NumVector3(-inner, back, height)),
      LocalFrame.ToStrideBox(position, rotation, new NumVector3(inner, front, 0.0f), new NumVector3(outer, back, height)),
    };

    float middle = (front + back) / 2.0f, halfDepth = RungSize / 2.0f * shrink, halfHeight = RungSize / 2.0f;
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
