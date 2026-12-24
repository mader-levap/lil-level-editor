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
/// Measures of a straight staircase in its local frame (see <see cref="StairsLayout"/>), meters.
/// </summary>
/// <param name="StepCount">Number of steps.</param>
/// <param name="HalfWidth">Half the width of the steps.</param>
/// <param name="Run">Depth of a step.</param>
/// <param name="Riser">Height by which a step stands above the one before it.</param>
public readonly record struct StairsMeasures(int StepCount, float HalfWidth, float Run, float Riser)
{
  /// <summary>
  /// Measures a staircase.
  /// </summary>
  /// <param name="scale">Size: width, length and rise, meters; each positive and finite.</param>
  /// <returns>The measures.</returns>
  /// <exception cref="ArgumentOutOfRangeException">A scale component is not positive and finite.</exception>
  public static StairsMeasures Of(NumVector3 scale)
  {
    if (!(float.IsFinite(scale.X) && scale.X > 0.0f && float.IsFinite(scale.Y) && scale.Y > 0.0f))
      throw new ArgumentOutOfRangeException(nameof(scale), scale, "Width and length must be positive and finite.");
    int count = StairsLayout.StepCount(scale.Z);
    return new StairsMeasures(count, scale.X / 2.0f, scale.Y / count, scale.Z / count);
  }

  /// <summary>
  /// Height of a step's top above the lower floor. The last one ends a little lower (see <see cref="StairsLayout.TopStepDrop"/>).
  /// </summary>
  /// <param name="step">Index of the step, from 0.</param>
  /// <returns>Height, meters.</returns>
  public float TopOf(int step)
  {
    float top = (step + 1) * Riser;
    return step == StepCount - 1 ? top - Math.Min(StairsLayout.TopStepDrop, Riser / 2.0f) : top;
  }
}

/// <summary>
/// Lays out a <c>debug.feat.stairs.straight</c> piece as solid steps filling its scaled box. Engine-free.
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
  /// <summary>Key of the only asset drawn as steps, the straight staircase of the debug catalog.</summary>
  public const string Key = "debug.feat.stairs.straight";

  /// <summary>
  /// How far the last step's top lies below the floor it arrives at, meters, so the two do not z-fight where the stairs
  /// clip into the floor. At most half a riser, so the last step stays above the one before it.
  /// </summary>
  public const float TopStepDrop = 0.002f;

  /// <summary>
  /// Number of steps of a rise: one per riser (<see cref="MapMetrics.Risers"/>), the rule the library sizes and checks
  /// staircases by.
  /// </summary>
  /// <param name="rise">Rise, meters; positive and finite.</param>
  /// <returns>Step count.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="rise"/> is not positive and finite.</exception>
  public static int StepCount(float rise) => MapMetrics.Risers(rise);

  /// <summary>
  /// Lays out the steps.
  /// </summary>
  /// <param name="position">The pivot (see the remarks), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Size: width, length and rise, meters; each positive and finite.</param>
  /// <returns>The steps, Stride coordinates.</returns>
  /// <exception cref="ArgumentOutOfRangeException">A scale component is not positive and finite.</exception>
  public static StairsParts Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
  {
    StairsMeasures stairs = StairsMeasures.Of(scale);
    var steps = new LevelBox[stairs.StepCount];
    for (int index = 0; index < steps.Length; index++)
    {
      steps[index] = LocalFrame.ToStrideBox(position, rotation,
        new NumVector3(-stairs.HalfWidth, index * stairs.Run, 0.0f),
        new NumVector3(stairs.HalfWidth, (index + 1) * stairs.Run, stairs.TopOf(index)));
    }
    return new StairsParts(steps);
  }
}
