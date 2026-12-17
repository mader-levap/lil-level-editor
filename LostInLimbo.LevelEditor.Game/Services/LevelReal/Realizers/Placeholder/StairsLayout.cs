using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// The steps of a straight staircase, in order from the near end. Stride coordinates.
/// </summary>
/// <param name="Steps">One solid box per step, each standing on the lower floor.</param>
public sealed record StairsParts(IReadOnlyList<LevelBox> Steps);

/// <summary>
/// Lays out a <c>debug.feat.stairs.straight</c> piece as solid steps filling its scaled box (UNDERTAKING_03, "Pieces
/// by key"). Engine-free.
/// </summary>
/// <remarks>
/// Local frame, library axes (Z up): the pivot is the middle of the near end's bottom edge, on the lower floor; local
/// +Y runs along the climb; the scale is (width, length, rise). With n = <see cref="StepCount"/> steps, step i (from 0)
/// spans X [−width / 2, width / 2], Y [i · length / n, (i + 1) · length / n] and Z [0, (i + 1) · rise / n], so the steps
/// tile the length without overlap. The last one ends <see cref="TopStepDrop"/> below the floor it arrives at, beyond
/// the far end: stairs may clip into that floor, and level tops would z-fight.
/// </remarks>
public static class StairsLayout
{
  /// <summary>
  /// How far the last step's top lies below the floor it arrives at, metres, so the two do not z-fight where the stairs
  /// clip into the floor. At most half a riser, so the last step stays above the one before it.
  /// </summary>
  public const float TopStepDrop = 0.002f;

  /// <summary>
  /// Number of steps of a rise: one per riser (<see cref="MapMetrics.Risers"/>), the rule the library sizes and checks
  /// staircases by.
  /// </summary>
  /// <param name="rise">Rise, metres; positive and finite.</param>
  /// <returns>Step count.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="rise"/> is not positive and finite.</exception>
  public static int StepCount(float rise) => MapMetrics.Risers(rise);

  /// <summary>
  /// Lays out the steps.
  /// </summary>
  /// <param name="position">Piece position (the pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale: width, length and rise, metres; each positive and finite.</param>
  /// <returns>The steps, Stride coordinates.</returns>
  /// <exception cref="ArgumentOutOfRangeException">A scale component is not positive and finite.</exception>
  public static StairsParts Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
  {
    if (!(float.IsFinite(scale.X) && scale.X > 0.0f && float.IsFinite(scale.Y) && scale.Y > 0.0f))
      throw new ArgumentOutOfRangeException(nameof(scale), scale, "Width and length must be positive and finite.");
    int count = StepCount(scale.Z);
    float halfWidth = scale.X / 2.0f, run = scale.Y / count, riser = scale.Z / count;

    var steps = new LevelBox[count];
    for (int index = 0; index < count; index++)
    {
      float top = (index + 1) * riser;
      if (index == count - 1) top -= Math.Min(TopStepDrop, riser / 2.0f);
      steps[index] = LocalFrame.ToStrideBox(position, rotation,
        new NumVector3(-halfWidth, index * run, 0.0f),
        new NumVector3(halfWidth, (index + 1) * run, top));
    }
    return new StairsParts(steps);
  }
}
