using System;
using System.Collections.Generic;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Colors the level realization uses whatever the realizer: the error color of what cannot be drawn and the
/// colors of the debug overlay. Engine-free: only colors; the shell turns them into materials.
/// </summary>
public static class LevelRealColors
{
  /// <summary>Color of anything that cannot be drawn (an unknown piece key, an unknown asset): unmistakably an error.</summary>
  public static readonly Color Error = new(255, 0, 255);

  /// <summary>Color of the inside of walls, seen where the height limit cuts them: dark gray.</summary>
  public static readonly Color Cut = new(38, 38, 42);

  /// <summary>Color of the debug overlay's chunk boundary wires: black (unlit lines).</summary>
  public static readonly Color ChunkWire = new(0, 0, 0);

  /// <summary>
  /// Color of the debug overlay's reservation boxes: pink, for both the translucent self-lit fill and the
  /// edge lines.
  /// </summary>
  public static readonly Color Reservation = new(255, 95, 176);

  /// <summary>Color of the outlines of solid collision boxes in the debug overlay: red.</summary>
  public static readonly Color SolidCollision = new(255, 45, 45);

  /// <summary>Color of collision boxes that are kept clear in the debug overlay, fill and edge lines: blue.</summary>
  public static readonly Color ClearCollision = new(60, 120, 255);

  /// <summary>Color of surfaces and holders, where entities can be put on others, in the debug overlay, fill and edge lines: yellow.</summary>
  public static readonly Color PlacementSpot = new(255, 220, 0);

  /// <summary>Color of the debug overlay's marker of the player spawn point: green.</summary>
  public static readonly Color PlayerSpawn = new(60, 220, 60);

  /// <summary>
  /// Colors of the debug overlay's area wireframes and label rows by area depth (root first), cycled for deeper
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
  /// Color of an area's wireframe and label row.
  /// </summary>
  /// <param name="depth">Area depth (0 for roots); negative values count as 0.</param>
  /// <returns>Color from <see cref="AreaDepthColors"/>, cycled.</returns>
  public static Color AreaColor(int depth) => AreaDepthColors[Math.Max(0, depth) % AreaDepthColors.Count];
}
