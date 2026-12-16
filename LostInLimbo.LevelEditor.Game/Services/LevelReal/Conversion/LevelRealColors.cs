using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Colours the level realization uses whatever the realizer: the error colour of what cannot be drawn and the
/// colours of the debug overlay. Engine-free: only colours; the shell turns them into materials.
/// </summary>
public static class LevelRealColors
{
  /// <summary>Colour of anything that cannot be drawn (an unknown piece key, an unknown asset): unmistakably an error.</summary>
  public static readonly Color Error = new(255, 0, 255);

  /// <summary>Colour of the debug overlay's chunk boundary wires: black (unlit lines).</summary>
  public static readonly Color ChunkWire = new(0, 0, 0);

  /// <summary>
  /// Colour of the debug overlay's reservation boxes: pink, for both the translucent self-lit fill and the
  /// edge lines.
  /// </summary>
  public static readonly Color Reservation = new(255, 95, 176);

  /// <summary>
  /// Colours of the debug overlay's area wireframes and label rows by area depth (root first), cycled for deeper
  /// areas: cyan, yellow, lime, orange, violet.
  /// </summary>
  public static IReadOnlyList<Color> AreaDepthColors { get; } =
  [
    new Color(0, 220, 255),
    new Color(255, 230, 0),
    new Color(120, 255, 60),
    new Color(255, 140, 0),
    new Color(190, 110, 255),
  ];

  /// <summary>
  /// Colour of an area's wireframe and label row.
  /// </summary>
  /// <param name="depth">Area depth (0 for roots); negative values count as 0.</param>
  /// <returns>Colour from <see cref="AreaDepthColors"/>, cycled.</returns>
  public static Color AreaColor(int depth) => AreaDepthColors[Math.Max(0, depth) % AreaDepthColors.Count];
}
