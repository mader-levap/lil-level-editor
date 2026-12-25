using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Glb;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Finds faces that show their back: Stride doesn't draw those, so the model has holes.
/// </summary>
/// <remarks>
/// A face flipped in Blender takes its normal along, so comparing the two finds nothing. Its neighbours tell: along a shared edge,
/// both go in opposite directions when they face the same side. A whole piece that is inside out has a negative volume.
/// A closed piece leaves no doubt; for one with an edge that is open it is only a warning, since it may be meant so.
/// </remarks>
public static class FacingChecks
{
  /// <summary>Corners that are nearer to each other, in meters, are the same.</summary>
  private const float WeldDistance = 0.00001f;

  /// <summary>
  /// Part of an open piece's faces that has to look inward, so that it counts as inside out: 1 for a box, about 0 for a flat or
  /// folded sheet, which has no inside.
  /// </summary>
  private const double InwardShare = 0.5;

  /// <summary>
  /// Runs the checks.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <returns>Findings.</returns>
  public static IReadOnlyList<Finding> Check(string subject, GlbModel model)
  {
    ArgumentNullException.ThrowIfNull(subject);
    ArgumentNullException.ThrowIfNull(model);

    var findings = new List<Finding>();
    foreach (GlbSurface surface in model.Surfaces)
    {
      if (CountAgainstNormals(surface) is > 0 and var count)
        findings.Add(Finding.Error(subject, $"\"{surface.Object}\" ({surface.Material ?? "no material"}) has {count} triangle(s) whose normals point to their back."));
    }

    // Pieces go on across materials, but not across objects.
    foreach (IGrouping<string, GlbSurface> item in model.Surfaces.GroupBy(surface => surface.Object, StringComparer.Ordinal))
      foreach (Piece piece in Pieces(item))
      {
        string where = $"The piece of \"{item.Key}\" from {BriefText.Point(piece.Min)} to {BriefText.Point(piece.Max)}";
        if (!piece.IsConsistent) findings.Add(Make(piece, $"{where} has flipped faces: neighbours face opposite sides."));
        else if (piece.IsInsideOut) findings.Add(Make(piece, $"{where} is inside out."));
      }
    return findings;

    Finding Make(Piece piece, string message) =>
      piece.IsClosed ? Finding.Error(subject, message) : Finding.Warning(subject, message + " Look at it: it has open edges, so it may be meant so.");
  }

  /// <summary>
  /// Counts triangles whose normals point to the other side than their corners say.
  /// </summary>
  /// <param name="surface">Triangles.</param>
  /// <returns>Number; 0 without normals, which another check finds.</returns>
  private static int CountAgainstNormals(GlbSurface surface)
  {
    if (surface.Normals.Count != surface.Positions.Count) return 0;
    return Triangles(surface.Indices).Count(triangle =>
    {
      Vector3 side = Cross(surface.Positions[triangle.A], surface.Positions[triangle.B], surface.Positions[triangle.C]);
      // All three together, because with smooth shading a single one may lean over a sharp edge.
      return Vector3.Dot(side, surface.Normals[triangle.A] + surface.Normals[triangle.B] + surface.Normals[triangle.C]) < 0f;
    });
  }

  /// <summary>
  /// Splits an object into pieces: triangles connected by edges that exactly two of them share.
  /// </summary>
  /// <param name="surfaces">Triangles of the object, for each material.</param>
  /// <returns>Pieces.</returns>
  private static IEnumerable<Piece> Pieces(IEnumerable<GlbSurface> surfaces)
  {
    var points = new List<Vector3>();
    var numbers = new Dictionary<(long, long, long), int>();
    var triangles = new List<(int A, int B, int C)>();
    foreach (GlbSurface surface in surfaces)
    {
      int[] welded = [.. surface.Positions.Select(Weld)];
      triangles.AddRange(Triangles(surface.Indices)
        .Select(triangle => (welded[triangle.A], welded[triangle.B], welded[triangle.C]))
        // Without area it has no side; another check finds it.
        .Where(triangle => triangle.Item1 != triangle.Item2 && triangle.Item2 != triangle.Item3 && triangle.Item3 != triangle.Item1));
    }

    var edges = new Dictionary<(int, int), List<(int Triangle, bool IsForward)>>();
    for (int i = 0; i < triangles.Count; i++)
      foreach ((int from, int to) in Edges(triangles[i]))
      {
        (int, int) key = (Math.Min(from, to), Math.Max(from, to));
        if (!edges.TryGetValue(key, out List<(int, bool)>? users)) edges[key] = users = [];
        users.Add((i, from < to));
      }

    var isVisited = new bool[triangles.Count];
    for (int start = 0; start < triangles.Count; start++)
    {
      if (isVisited[start]) continue;
      isVisited[start] = true;
      bool isClosed = true, isConsistent = true;
      var piece = new List<(int A, int B, int C)>();
      var next = new Stack<int>([start]);
      while (next.TryPop(out int current))
      {
        piece.Add(triangles[current]);
        foreach ((int from, int to) in Edges(triangles[current]))
        {
          List<(int Triangle, bool IsForward)> users = edges[(Math.Min(from, to), Math.Max(from, to))];
          // Open, or several pieces touch there and nobody can tell which belong together.
          if (users.Count != 2)
          {
            isClosed = false;
            continue;
          }
          if (users[0].IsForward == users[1].IsForward) isConsistent = false;
          foreach ((int neighbour, _) in users)
          {
            if (isVisited[neighbour]) continue;
            isVisited[neighbour] = true;
            next.Push(neighbour);
          }
        }
      }
      yield return Measure(points, piece, isClosed, isConsistent);
    }

    int Weld(Vector3 point)
    {
      (long, long, long) key = ((long)MathF.Round(point.X / WeldDistance), (long)MathF.Round(point.Y / WeldDistance), (long)MathF.Round(point.Z / WeldDistance));
      if (numbers.TryGetValue(key, out int number)) return number;
      points.Add(point);
      return numbers[key] = points.Count - 1;
    }
  }

  /// <summary>
  /// Finds out whether a piece looks inward.
  /// </summary>
  /// <param name="points">Corners.</param>
  /// <param name="triangles">Triangles of the piece.</param>
  /// <param name="isClosed">Whether it has no open edges.</param>
  /// <param name="isConsistent">Whether neighbours face the same side.</param>
  /// <returns>Piece.</returns>
  private static Piece Measure(List<Vector3> points, List<(int A, int B, int C)> triangles, bool isClosed, bool isConsistent)
  {
    Vector3[] corners = [.. triangles.SelectMany(triangle => new[] { points[triangle.A], points[triangle.B], points[triangle.C] })];
    Vector3 min = corners.Aggregate(Vector3.Min), max = corners.Aggregate(Vector3.Max), middle = (min + max) / 2f;
    double volume = 0, total = 0;
    foreach ((int a, int b, int c) in triangles)
    {
      // Volume between the triangle and the middle, negative when it looks there.
      double part = Vector3.Dot(points[a] - middle, Cross(points[a], points[b], points[c]));
      volume += part;
      total += Math.Abs(part);
    }
    return new Piece(min, max, isClosed, isConsistent, isClosed ? volume < 0 : volume < -InwardShare * total);
  }

  /// <summary>
  /// Splits a list of corners into triangles.
  /// </summary>
  /// <param name="indices">Corners.</param>
  /// <returns>Triangles.</returns>
  private static IEnumerable<(int A, int B, int C)> Triangles(IReadOnlyList<int> indices)
  {
    for (int i = 0; i + GlbSurface.CornersPerTriangle <= indices.Count; i += GlbSurface.CornersPerTriangle)
      yield return (indices[i], indices[i + 1], indices[i + 2]);
  }

  /// <summary>
  /// Edges of a triangle, in its direction.
  /// </summary>
  /// <param name="triangle">Triangle.</param>
  /// <returns>Edges.</returns>
  private static (int From, int To)[] Edges((int A, int B, int C) triangle) => [(triangle.A, triangle.B), (triangle.B, triangle.C), (triangle.C, triangle.A)];

  /// <summary>
  /// Direction in which a triangle shows its front.
  /// </summary>
  /// <param name="a">First corner.</param>
  /// <param name="b">Second corner.</param>
  /// <param name="c">Third corner.</param>
  /// <returns>Direction, as long as twice the area.</returns>
  private static Vector3 Cross(Vector3 a, Vector3 b, Vector3 c) => Vector3.Cross(b - a, c - a);

  /// <summary>
  /// Connected triangles.
  /// </summary>
  /// <param name="Min">Minimum corner.</param>
  /// <param name="Max">Maximum corner.</param>
  /// <param name="IsClosed">Whether it has no open edges.</param>
  /// <param name="IsConsistent">Whether neighbours face the same side.</param>
  /// <param name="IsInsideOut">Whether it looks inward.</param>
  private sealed record Piece(Vector3 Min, Vector3 Max, bool IsClosed, bool IsConsistent, bool IsInsideOut);
}
