using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// The light profiles in use, as rows of one table. Equal profiles share a row. Engine-free; not safe for several threads.
/// </summary>
public sealed class LampProfileRows
{
  /// <summary>Number of rows. The shader <c>LampProfileReader</c> knows it too.</summary>
  public const int Capacity = 64;

  /// <summary>Row of a lamp without a profile.</summary>
  public const int Even = 0;

  /// <summary>Row of each profile.</summary>
  private readonly Dictionary<LampProfile, int> _rows = [];

  /// <summary>
  /// Creates a table that holds only the row <see cref="Even"/>.
  /// </summary>
  public LampProfileRows()
  {
    Values = new float[Capacity * LampProfile.AngleCount];
    Values.AsSpan().Fill(1.0f);
  }

  /// <summary>Values of all rows, one row after the other. Rows not in use are 1.</summary>
  public float[] Values { get; }

  /// <summary>Whether there is no row left for one more profile.</summary>
  public bool IsFull => _rows.Count >= Capacity - 1;

  /// <summary>
  /// Finds the row of a profile, and adds it if needed.
  /// </summary>
  /// <param name="profile">The profile; null for none.</param>
  /// <param name="isNew">Whether the table changed.</param>
  /// <returns>Its row; <see cref="Even"/> for none, and for a new one when the table is full.</returns>
  public int Find(LampProfile? profile, out bool isNew)
  {
    isNew = false;
    if (profile == null) return Even;
    if (_rows.TryGetValue(profile, out int row)) return row;
    if (IsFull) return Even;

    row = _rows.Count + 1;
    _rows.Add(profile, row);
    for (int i = 0; i < LampProfile.AngleCount; i++) Values[row * LampProfile.AngleCount + i] = profile.Values[i];
    isNew = true;
    return row;
  }
}
