using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Lays out a notch filler piece as one box. Engine-free.
/// </summary>
/// <remarks>
/// UNDERTAKING_03 (notch fillers): the pivot is the box's minimum corner and the scale is its size in metres, a
/// unit box (0, 0, 0)–(1, 1, 1) scaled; the library emits no rotation, but the given one is applied anyway.
/// </remarks>
public static class FillerLayout
{
  /// <summary>
  /// Lays out the box of a notch filler.
  /// </summary>
  /// <param name="position">Piece position (the box's minimum corner), library frame.</param>
  /// <param name="rotation">Piece rotation, library frame.</param>
  /// <param name="scale">Piece scale (the box's size in metres), library frame; positive (checked by <see cref="FillerPieceReader"/>).</param>
  /// <returns>Stride box.</returns>
  public static LevelBox Layout(NumVector3 position, NumQuaternion rotation, NumVector3 scale)
    => LocalFrame.ToStrideBox(position, rotation, NumVector3.Zero, scale);
}
