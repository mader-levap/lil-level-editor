using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// The two boxes of a panel, each half as thick as the panel.
/// </summary>
/// <param name="Back">Half at local −Y.</param>
/// <param name="Front">Half at local +Y.</param>
public sealed record PanelBoxes(LevelBox Back, LevelBox Front);

/// <summary>
/// Lays out a panel, a piece of a whole wall or slab, as two boxes, so each side can show its own material. Engine-free.
/// </summary>
/// <remarks>
/// The pivot is the minimum corner of the panel's face. The panel spans local X and Z from there, and its thickness, the scale
/// along local Y, lies half on each side of the face.
/// </remarks>
public static class PanelLayout
{
  /// <summary>
  /// Lays out a panel.
  /// </summary>
  /// <param name="position">Piece position (pivot), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale (the panel's size in meters), library frame; positive (checked by <see cref="SurfacePieceReader"/>).</param>
  /// <returns>The two halves in Stride coordinates.</returns>
  public static PanelBoxes Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
  {
    float half = scale.Y / 2.0f;
    return new PanelBoxes(
      LocalFrame.ToStrideBox(position, rotation, new NumVector3(0.0f, -half, 0.0f), new NumVector3(scale.X, 0.0f, scale.Z)),
      LocalFrame.ToStrideBox(position, rotation, NumVector3.Zero, new NumVector3(scale.X, half, scale.Z)));
  }
}
