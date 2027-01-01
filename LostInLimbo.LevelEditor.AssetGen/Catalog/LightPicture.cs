using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// A picture of the light that gets out of a lamp in each direction, for one of its looks. The editor lets the lamp shine through it, so
/// that the pattern of a lampshade appears on the walls.
/// </summary>
/// <param name="Look">Number of the look: 0 for the asset itself, from 1 for its variants. Pieces of the map have the same.</param>
/// <param name="Light">Where the light is, meters relative to the pivot.</param>
/// <param name="Slots">Parts of the lamp that change the light, in the order of the catalog. All others let it pass, or cast a real shadow.</param>
public sealed record LightPicture(int Look, Vector3 Light, IReadOnlyList<LightPictureSlot> Slots)
{
  /// <summary>
  /// Whether another picture shows the same.
  /// </summary>
  /// <param name="other">Picture.</param>
  /// <returns>True when look, light and all parts are the same.</returns>
  public bool IsSame(LightPicture other)
  {
    ArgumentNullException.ThrowIfNull(other);
    return Look == other.Look && Light == other.Light && Slots.SequenceEqual(other.Slots);
  }
}

/// <summary>
/// A part of a lamp that changes its light.
/// </summary>
/// <param name="Name">Name of the slot.</param>
/// <param name="Color">Color of its material, <c>#RRGGBB</c>; null when it has none.</param>
/// <param name="Shared">Id of its shared Stride material; null when it names none.</param>
/// <param name="Through">Share of the light that gets through, 0 to 1. The color and the image of the material color it.</param>
/// <param name="Blur">How soft it is in the picture, degrees.</param>
public sealed record LightPictureSlot(string Name, string? Color, string? Shared, float Through, float Blur)
{
  /// <summary>Key of the color set its material names; null for none. Such a part can't have a picture, which has one color.</summary>
  public string? ColorSet { get; init; }
}
