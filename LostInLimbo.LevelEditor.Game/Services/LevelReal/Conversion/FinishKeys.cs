using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Resolves finish indices (faces, piece finishes) to finish keys through <c>map.Finishes</c> and
/// <c>map.Strings</c> (UNDERTAKING_03, "Reading pieces"). Engine-free.
/// </summary>
public static class FinishKeys
{
  /// <summary>Index of "no finish" (theme default).</summary>
  public const ushort NoFinish = 0;

  /// <summary>
  /// Resolves a finish index to its key.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="finish">Finish index; <see cref="NoFinish"/> = none.</param>
  /// <param name="key">The key; empty for no finish; null when unresolvable.</param>
  /// <returns>False when the index or its string is out of range.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static bool TryResolve(LilMap map, ushort finish, [NotNullWhen(true)] out string? key)
  {
    ArgumentNullException.ThrowIfNull(map);
    key = null;
    if (finish == NoFinish)
    {
      key = string.Empty;
      return true;
    }
    if (finish >= map.Finishes.Count) return false;

    int stringIndex = map.Finishes[finish].Key;
    if (stringIndex < 0 || stringIndex >= map.Strings.Count) return false;

    key = map.Strings[stringIndex];
    return true;
  }
}
