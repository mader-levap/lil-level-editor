using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Lays out a half panel, which is one surface seen from its local +Y side, as a thin box behind that surface. Engine-free.
/// </summary>
/// <remarks>
/// The pivot lies on the surface, at the lower corner of its −X end; the surface spans local X and Z from there. The scale
/// along local Y only stretches relief, which isn't drawn.
/// </remarks>
public static class HalfPanelLayout
{
  /// <summary>Depth of the box behind the surface, meters: thinner than half of any wall.</summary>
  public const float Depth = 0.01f;

  /// <summary>
  /// How far a box may stand out of the surface, meters, so it doesn't flicker where a panel's box ends in the same plane: too
  /// little to be seen.
  /// </summary>
  public const float StandOut = 0.001f;

  /// <summary>
  /// Lays out a half panel.
  /// </summary>
  /// <param name="position">Piece position (pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale, library frame; positive (checked by <see cref="SurfacePieceReader"/>).</param>
  /// <param name="standOut">How far the box stands out of the surface, meters: 0 for a +Y side exactly on it, or <see cref="StandOut"/>.</param>
  /// <returns>Stride box.</returns>
  public static LevelBox Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale, float standOut)
    => LocalFrame.ToStrideBox(position, rotation, new NumVector3(0.0f, -Depth, 0.0f), new NumVector3(scale.X, standOut, scale.Z));
}
