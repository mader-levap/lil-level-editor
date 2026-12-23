using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Finishes of the faces an opening cuts: what the sides of the hole look like where no frame covers them. Engine-free.
/// </summary>
public sealed class OpeningFinishes
{
  /// <summary>Finish keys of side A, row by row from the minimum corner.</summary>
  private readonly IReadOnlyList<string> _keysA;

  /// <summary>Finish keys of side B, as <see cref="_keysA"/>.</summary>
  private readonly IReadOnlyList<string> _keysB;

  /// <summary>
  /// Creates the finishes of a rect.
  /// </summary>
  /// <param name="axis">Normal of the faces.</param>
  /// <param name="sizeU">Number of faces along U.</param>
  /// <param name="sizeV">Number of faces along V.</param>
  /// <param name="offsetU">How far the opening's piece starts inside the rect along U, cells.</param>
  /// <param name="offsetV">How far it starts inside the rect along V, cells.</param>
  /// <param name="keysA">Finish keys of side A (facing minus), row by row along U from the minimum corner; empty for no finish.</param>
  /// <param name="keysB">Finish keys of side B (facing plus), likewise.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">There isn't one key per face and side.</exception>
  public OpeningFinishes(EnDimension axis, int sizeU, int sizeV, float offsetU, float offsetV, IReadOnlyList<string> keysA, IReadOnlyList<string> keysB)
  {
    ArgumentNullException.ThrowIfNull(keysA);
    ArgumentNullException.ThrowIfNull(keysB);
    if (sizeU < 1 || sizeV < 1 || keysA.Count != sizeU * sizeV || keysB.Count != keysA.Count)
      throw new ArgumentException($"{sizeU} x {sizeV} faces need as many keys per side, not {keysA.Count} and {keysB.Count}.", nameof(keysA));
    (Axis, SizeU, SizeV, OffsetU, OffsetV, _keysA, _keysB) = (axis, sizeU, sizeV, offsetU, offsetV, keysA, keysB);
  }

  /// <summary>Normal of the faces.</summary>
  public EnDimension Axis { get; }

  /// <summary>Number of faces along U.</summary>
  public int SizeU { get; }

  /// <summary>Number of faces along V.</summary>
  public int SizeV { get; }

  /// <summary>How far the opening's piece starts inside the rect along U, cells.</summary>
  public float OffsetU { get; }

  /// <summary>How far the opening's piece starts inside the rect along V, cells.</summary>
  public float OffsetV { get; }

  /// <summary>
  /// Creates the finishes of a single face.
  /// </summary>
  /// <param name="axis">Normal of the face.</param>
  /// <param name="keyA">Finish key of side A; empty for no finish.</param>
  /// <param name="keyB">Finish key of side B; empty for no finish.</param>
  /// <returns>The finishes.</returns>
  public static OpeningFinishes OfFace(EnDimension axis, string keyA, string keyB) => new(axis, 1, 1, 0.0f, 0.0f, [keyA], [keyB]);

  /// <summary>
  /// Gets the finish of a face. A side without one takes the other's, as the edges of walls do.
  /// </summary>
  /// <param name="side">Side of the face.</param>
  /// <param name="u">Face along U, from 0.</param>
  /// <param name="v">Face along V, from 0.</param>
  /// <returns>Its key; empty when neither side has a finish.</returns>
  /// <exception cref="ArgumentOutOfRangeException">There is no such face.</exception>
  public string KeyAt(EnFaceSide side, int u, int v)
  {
    ArgumentOutOfRangeException.ThrowIfNegative(u);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(u, SizeU);
    ArgumentOutOfRangeException.ThrowIfNegative(v);
    ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(v, SizeV);
    int index = v * SizeU + u;
    (string own, string other) = side == EnFaceSide.A ? (_keysA[index], _keysB[index]) : (_keysB[index], _keysA[index]);
    return own.Length > 0 ? own : other;
  }
}
