using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Turns the text that says how an asset looks from above (<see cref="ThmAsset.TopDown"/>, which describes the format) into
/// corners. A guide for modelling only: nothing is checked against it.
/// </summary>
public static class TopDownOutline
{
  /// <summary>Straight pieces that stand for a quarter of a circle.</summary>
  private const int PiecesPerQuarter = 8;

  /// <summary>Slack for corners that fill their rectangle, meters.</summary>
  private const float Tolerance = 0.0001f;

  /// <summary>Words of a shape without rounding: its name and four coordinates.</summary>
  private const int WordCount = 5;

  /// <summary>
  /// Reads the shapes.
  /// </summary>
  /// <param name="text">Text of the catalog.</param>
  /// <param name="shapes">Corners of each shape in order, meters relative to the pivot; empty when it can't be read.</param>
  /// <param name="problem">The shape that can't be read; otherwise null.</param>
  /// <returns>True when all shapes were read.</returns>
  public static bool TryParse(string text, out IReadOnlyList<IReadOnlyList<Vector2>> shapes, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(text);
    var found = new List<IReadOnlyList<Vector2>>();
    foreach (string shape in text.Split(';'))
    {
      if (Shape(shape) is { } corners)
      {
        found.Add(corners);
        continue;
      }
      shapes = [];
      problem = $"The shape \"{shape.Trim()}\" in \"topDown\" can't be read.";
      return false;
    }
    shapes = found;
    problem = null;
    return true;
  }

  /// <summary>
  /// Reads a shape.
  /// </summary>
  /// <param name="text">Its text.</param>
  /// <returns>Corners; null when it is wrong.</returns>
  private static IReadOnlyList<Vector2>? Shape(string text)
  {
    string[] words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    if (words.Length < WordCount) return null;
    float?[] numbers = [.. words[1..WordCount].Select(Number)];
    if (numbers is not [{ } minX, { } minY, { } maxX, { } maxY] || minX >= maxX || minY >= maxY) return null;
    Vector2 min = new(minX, minY), max = new(maxX, maxY);
    switch (words[0])
    {
      case "ellipse" when words.Length == WordCount:
        return [.. Enumerable.Range(0, 4 * PiecesPerQuarter).Select(piece => (min + max) / 2f + (max - min) / 2f * Direction(piece))];
      case "rect" when words.Length == WordCount:
        return Rectangle(min, max, 0f, 0f);
      case "rect" when words.Length == WordCount + 1 && Radii(words[WordCount]) is var (back, front)
                       && 2f * MathF.Max(back, front) <= max.X - min.X + Tolerance && back + front <= max.Y - min.Y + Tolerance:
        return Rectangle(min, max, back, front);
      default:
        return null;
    }
  }

  /// <summary>
  /// Reads how round corners are.
  /// </summary>
  /// <param name="word"><c>r0.04</c> for all corners, or <c>r0.03/0.18</c>.</param>
  /// <returns>Radii of the back and the front corners; null when they are wrong.</returns>
  private static (float Back, float Front)? Radii(string word)
  {
    if (!word.StartsWith('r')) return null;
    string[] parts = word[1..].Split('/');
    return parts.Length <= 2 && Number(parts[0]) is >= 0f and var back && Number(parts[^1]) is >= 0f and var front ? (back, front) : null;
  }

  /// <summary>
  /// Reads a number with a decimal point.
  /// </summary>
  /// <param name="word">Text.</param>
  /// <returns>Number; null when it is none.</returns>
  private static float? Number(string word) =>
    float.TryParse(word, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out float number)
    && float.IsFinite(number)
      ? number
      : null;

  /// <summary>
  /// Corners of a rectangle, from the front corner at +X counterclockwise.
  /// </summary>
  /// <param name="min">Minimum corner.</param>
  /// <param name="max">Maximum corner.</param>
  /// <param name="back">Radius of the corners toward -Y.</param>
  /// <param name="front">Radius of the corners toward +Y.</param>
  /// <returns>Corners.</returns>
  private static IReadOnlyList<Vector2> Rectangle(Vector2 min, Vector2 max, float back, float front) =>
  [
    .. Corner(new Vector2(max.X - front, max.Y - front), front, 0),
    .. Corner(new Vector2(min.X + front, max.Y - front), front, 1),
    .. Corner(new Vector2(min.X + back, min.Y + back), back, 2),
    .. Corner(new Vector2(max.X - back, min.Y + back), back, 3),
  ];

  /// <summary>
  /// Points of one corner.
  /// </summary>
  /// <param name="center">Center of its circle.</param>
  /// <param name="radius">Radius; 0 for a sharp corner.</param>
  /// <param name="quarter">Which quarter of the circle, counted from +X toward +Y.</param>
  /// <returns>Points.</returns>
  private static IEnumerable<Vector2> Corner(Vector2 center, float radius, int quarter) =>
    radius == 0f ? [center] : Enumerable.Range(quarter * PiecesPerQuarter, PiecesPerQuarter + 1).Select(piece => center + radius * Direction(piece));

  /// <summary>
  /// Direction to a point of a circle.
  /// </summary>
  /// <param name="piece">Number of pieces from +X toward +Y.</param>
  /// <returns>Direction of length 1.</returns>
  private static Vector2 Direction(int piece)
  {
    (float sin, float cos) = MathF.SinCos(piece * MathF.PI / (2f * PiecesPerQuarter));
    return new Vector2(cos, sin);
  }
}
