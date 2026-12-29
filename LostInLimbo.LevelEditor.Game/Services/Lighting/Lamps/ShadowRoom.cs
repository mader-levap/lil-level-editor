using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// Shadow maps that a lamp wants.
/// </summary>
/// <param name="Size">Width and height of each, pixels.</param>
/// <param name="Maps">Number of them: 6 for a lamp that shines in all directions, 1 for a cone.</param>
public readonly record struct ShadowRequest(int Size, int Maps)
{
  /// <summary>Room for all of them at full size, pixels.</summary>
  public long Room => (long)Size * Size * Maps;
}

/// <summary>
/// Shares out the room in the texture that holds all shadow maps, the nearest lamps first. Engine-free.
/// </summary>
public static class ShadowRoom
{
  /// <summary>Result for a lamp that gets no shadow.</summary>
  public const int None = -1;

  /// <summary>How often the size of a shadow map can be halved.</summary>
  public const int MaxHalvings = 2;

  /// <summary>Smallest size that a shadow map is halved to, pixels. One that is smaller anyway stays as it is.</summary>
  public const int SmallestSize = 128;

  /// <summary>Part of the room in which the nearest lamps keep their full size, before others may get any.</summary>
  private const double FullSizeShare = 0.5;

  /// <summary>
  /// Shares out the room. As long as everything fits, everyone gets the wanted size. Otherwise shadow maps are halved from the
  /// farthest lamp on, first all of them once, then once more; the nearest lamps are spared. What still doesn't fit gets none.
  /// </summary>
  /// <param name="requests">What the lamps want, the nearest lamp first.</param>
  /// <param name="room">Room there is, pixels.</param>
  /// <param name="maxMaps">Largest number of shadow maps that may be drawn, whatever their size.</param>
  /// <returns>For each lamp how often its size is halved, or <see cref="None"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="requests"/> is null.</exception>
  public static int[] Share(IReadOnlyList<ShadowRequest> requests, long room, int maxMaps)
  {
    ArgumentNullException.ThrowIfNull(requests);
    int[] halvings = new int[requests.Count];

    // Drawing costs the same at any size, so the number is limited first. A cone may still fit after a lamp that doesn't.
    int maps = 0;
    for (int i = 0; i < halvings.Length; i++)
    {
      if (maps + requests[i].Maps <= maxMaps) maps += requests[i].Maps;
      else halvings[i] = None;
    }

    long needed = requests.Where((_, i) => halvings[i] != None).Sum(request => request.Room);
    if (needed <= room) return halvings;

    int spared = CountSpared(requests, halvings, (long)(room * FullSizeShare));
    for (int step = 1; step <= MaxHalvings; step++)
    {
      for (int i = halvings.Length - 1; i >= spared && needed > room; i--)
      {
        if (halvings[i] == None || requests[i].Size >> step < SmallestSize) continue;
        needed -= RoomOf(requests[i], halvings[i]) - RoomOf(requests[i], step);
        halvings[i] = step;
      }
    }

    for (int i = halvings.Length - 1; i >= 0 && needed > room; i--)
    {
      if (halvings[i] == None) continue;
      needed -= RoomOf(requests[i], halvings[i]);
      halvings[i] = None;
    }

    return halvings;
  }

  /// <summary>
  /// Counts the nearest lamps that keep their full size.
  /// </summary>
  /// <param name="requests">What the lamps want, the nearest lamp first.</param>
  /// <param name="halvings">Which of them get none.</param>
  /// <param name="room">Room for them, pixels.</param>
  /// <returns>Number of lamps from the beginning of the list.</returns>
  private static int CountSpared(IReadOnlyList<ShadowRequest> requests, int[] halvings, long room)
  {
    long used = 0;
    for (int i = 0; i < requests.Count; i++)
    {
      if (halvings[i] == None) continue;
      used += requests[i].Room;
      if (used > room) return i;
    }

    return requests.Count;
  }

  /// <summary>
  /// Computes the room for a lamp.
  /// </summary>
  /// <param name="request">What it wants.</param>
  /// <param name="halvings">How often the size is halved; at least 0.</param>
  /// <returns>Room, pixels.</returns>
  private static long RoomOf(ShadowRequest request, int halvings) => request.Room >> (2 * halvings);
}
