using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Converts library coordinates to Stride coordinates. Engine-free (only Stride's math value types),
/// so it is covered by headless tests.
/// </summary>
/// <remarks>
/// <para>
/// The library frame is right-handed and Z-up, with values in <c>System.Numerics</c> types. Stride's frame
/// is right-handed and Y-up, with −Z forward. The mapping (x, y, z) → (x, z, −y) is a proper rotation
/// (−90° about X), so handedness is preserved and the same mapping converts quaternions and local axes.
/// </para>
/// <para>
/// Library +X → Stride +X, library +Y → Stride −Z, library +Z (up) → Stride +Y (up).
/// </para>
/// </remarks>
public static class LevelCoordinates
{
  /// <summary>Edge length of one library cell, in metres.</summary>
  public const float CellSize = 1.0f;

  /// <summary>Offset from a cell's minimum corner to its centre, in cells.</summary>
  private const float CellCenterOffset = 0.5f;

  /// <summary>
  /// Converts a library position (or direction) to Stride.
  /// </summary>
  /// <param name="position">Library position, metres.</param>
  /// <returns>Stride position: (x, z, −y).</returns>
  public static Vector3 ToStridePosition(NumVector3 position)
  {
    return new Vector3(position.X, position.Z, -position.Y);
  }

  /// <summary>
  /// Converts a Stride position (or direction) back to the library frame; inverse of <see cref="ToStridePosition"/>.
  /// </summary>
  /// <param name="position">Stride position, metres.</param>
  /// <returns>Library position: (x, −z, y).</returns>
  public static NumVector3 ToLevelPosition(Vector3 position)
  {
    return new NumVector3(position.X, -position.Z, position.Y);
  }

  /// <summary>
  /// Converts a library rotation to Stride. The vector part transforms like a direction; the scalar part stays.
  /// </summary>
  /// <param name="rotation">Library rotation (unit quaternion).</param>
  /// <returns>Stride rotation: (x, z, −y, w).</returns>
  public static Quaternion ToStrideRotation(NumQuaternion rotation)
  {
    return new Quaternion(rotation.X, rotation.Z, -rotation.Y, rotation.W);
  }

  /// <summary>
  /// Converts a library per-axis scale to Stride. Scale is a magnitude per local axis, so the axes are
  /// only reordered (library local Y becomes Stride local Z), never negated.
  /// </summary>
  /// <param name="scale">Library scale per local axis.</param>
  /// <returns>Stride scale: (x, z, y).</returns>
  public static Vector3 ToStrideScale(NumVector3 scale)
  {
    return new Vector3(scale.X, scale.Z, scale.Y);
  }

  /// <summary>
  /// Centre of a library cell in Stride coordinates. A cell spans its coordinates to coordinates + 1.
  /// </summary>
  /// <param name="cell">Library cell.</param>
  /// <returns>Stride position of the cell's centre; for example (1, 2, 3) → (1.5, 3.5, −2.5).</returns>
  public static Vector3 CellCenter(LilPoint cell)
  {
    var center = new NumVector3(
      (cell.X + CellCenterOffset) * CellSize,
      (cell.Y + CellCenterOffset) * CellSize,
      (cell.Z + CellCenterOffset) * CellSize);
    return ToStridePosition(center);
  }
}
