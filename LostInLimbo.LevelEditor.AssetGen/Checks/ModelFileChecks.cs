using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Glb;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Compares an exported model with what the catalog says about it.
/// </summary>
public static class ModelFileChecks
{
  /// <summary>How far a model may miss its box, in meters.</summary>
  public const float Tolerance = 0.005f;

  /// <summary>How far the length of a normal may be from 1.</summary>
  private const float NormalTolerance = 0.01f;

  /// <summary>Triangles with a smaller area, in square meters, have none: 0.001 square millimeters.</summary>
  private const float SmallestArea = 1e-9f;

  /// <summary>Names of the axes.</summary>
  private static readonly string[] Axes = ["X", "Y", "Z"];

  /// <summary>
  /// Runs all checks of the file.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="texturedSlots">Slots whose material has a texture.</param>
  /// <returns>Findings.</returns>
  public static IReadOnlyList<Finding> Check(string subject, GlbModel model, AssetBrief brief, IReadOnlySet<string> texturedSlots)
  {
    ArgumentNullException.ThrowIfNull(subject);
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(brief);
    ArgumentNullException.ThrowIfNull(texturedSlots);

    var extras = model.Extras.Select(extra => Finding.Warning(subject, $"It holds {extra}, which a model doesn't need."));
    int triangles = model.Surfaces.Sum(surface => surface.TriangleCount);
    if (triangles == 0) return [Finding.Error(subject, "It has no triangles."), .. extras];

    var findings = new List<Finding>();
    CheckSlots(subject, model, brief, findings);
    CheckBounds(subject, model, brief, findings);
    foreach (GlbSurface surface in model.Surfaces) CheckSurface(subject, surface, texturedSlots, findings);
    if (triangles > brief.TriangleLimit)
      findings.Add(Finding.Warning(subject, $"It has {triangles} triangles; {brief.TriangleLimit} should be enough."));
    findings.AddRange(extras);
    return findings;
  }

  /// <summary>
  /// Checks that model and catalog have the same slots.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="findings">Gets the findings.</param>
  private static void CheckSlots(string subject, GlbModel model, AssetBrief brief, List<Finding> findings)
  {
    foreach (GlbSurface surface in model.Surfaces.Where(surface => surface.Material == null).DistinctBy(surface => surface.Object))
      findings.Add(Finding.Error(subject, $"\"{surface.Object}\" has surfaces without a material, so no slot colors them."));

    string[] used = model.Surfaces.Where(surface => surface.Material != null).Select(surface => surface.Material!).Distinct().Order(StringComparer.Ordinal).ToArray();
    string[] wanted = [.. brief.Slots.Select(slot => slot.Name)];
    foreach (string material in used.Except(wanted, StringComparer.Ordinal))
      findings.Add(Finding.Error(subject, $"Its material \"{material}\" is no slot of {brief.Key}. The slots are: {string.Join(", ", wanted)}."));
    foreach (string slot in wanted.Except(used, StringComparer.Ordinal))
      findings.Add(Finding.Error(subject, $"No surface has the material \"{slot}\", which is a slot of {brief.Key}."));
  }

  /// <summary>
  /// Checks that the model fills its box and stays inside.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="model">Content of the file.</param>
  /// <param name="brief">What the catalog says.</param>
  /// <param name="findings">Gets the findings.</param>
  private static void CheckBounds(string subject, GlbModel model, AssetBrief brief, List<Finding> findings)
  {
    if (brief.Bounds is not { } box)
    {
      findings.Add(Finding.Warning(subject, $"Its size can't be checked. {string.Join(" ", brief.Notes)}"));
      return;
    }
    // Only what is drawn counts, not corners that no triangle uses.
    Vector3[] corners = [.. model.Surfaces.SelectMany(surface => surface.Indices.Select(index => surface.Positions[index]))];
    Vector3 min = corners.Aggregate(Vector3.Min), max = corners.Aggregate(Vector3.Max);

    var outside = new List<string>();
    var inside = new List<string>();
    for (int axis = 0; axis < Axes.Length; axis++)
    {
      bool isOpen = box.OpenBelow && Axes[axis] == "Z";
      Compare($"-{Axes[axis]}", box.Min[axis] - min[axis], isOpen, outside, inside);
      Compare($"+{Axes[axis]}", max[axis] - box.Max[axis], false, outside, inside);
    }
    string sizes = $"It goes from {BriefText.Point(min)} to {BriefText.Point(max)}, its box from {BriefText.Point(box.Min)} to {BriefText.Point(box.Max)}.";
    if (outside.Count > 0) findings.Add(Finding.Error(subject, $"It is outside of its box at {string.Join(", ", outside)}. {sizes}"));
    if (inside.Count > 0) findings.Add(Finding.Warning(subject, $"It doesn't fill its box at {string.Join(", ", inside)}. {sizes}"));
  }

  /// <summary>
  /// Compares one side of the model with that of its box.
  /// </summary>
  /// <param name="side">Name of the side.</param>
  /// <param name="excess">How far the model is outside, in meters; negative when it is inside.</param>
  /// <param name="isOpen">Whether it may go outside there.</param>
  /// <param name="outside">Gets the side if the model is outside.</param>
  /// <param name="inside">Gets the side if the model doesn't reach it.</param>
  private static void Compare(string side, float excess, bool isOpen, List<string> outside, List<string> inside)
  {
    const float millimeters = 1000f;
    string text = FormattableString.Invariant($"{side} by {Math.Abs(excess) * millimeters:0.#} mm");
    if (excess > Tolerance && !isOpen) outside.Add(text);
    else if (excess < -Tolerance) inside.Add(text);
  }

  /// <summary>
  /// Checks the triangles of one object with one material.
  /// </summary>
  /// <param name="subject">File as shown to the user.</param>
  /// <param name="surface">Triangles.</param>
  /// <param name="texturedSlots">Slots whose material has a texture.</param>
  /// <param name="findings">Gets the findings.</param>
  private static void CheckSurface(string subject, GlbSurface surface, IReadOnlySet<string> texturedSlots, List<Finding> findings)
  {
    string where = $"\"{surface.Object}\" ({surface.Material ?? "no material"})";
    if (surface.Material != null && texturedSlots.Contains(surface.Material) && !surface.HasTexCoords)
      findings.Add(Finding.Error(subject, $"{where} has no texture coordinates, but its material has a texture."));

    if (surface.Normals.Count != surface.Positions.Count) findings.Add(Finding.Error(subject, $"{where} has no normals."));
    else if (surface.Normals.Count(normal => !(Math.Abs(normal.Length() - 1f) <= NormalTolerance)) is > 0 and var wrong)
      findings.Add(Finding.Error(subject, $"{where} has {wrong} normal(s) that don't have the length 1."));

    int empty = 0;
    for (int i = 0; i + GlbSurface.CornersPerTriangle <= surface.Indices.Count; i += GlbSurface.CornersPerTriangle)
    {
      Vector3 first = surface.Positions[surface.Indices[i]];
      Vector3 cross = Vector3.Cross(surface.Positions[surface.Indices[i + 1]] - first, surface.Positions[surface.Indices[i + 2]] - first);
      if (!(cross.Length() / 2f >= SmallestArea)) empty++;
    }
    if (empty > 0) findings.Add(Finding.Error(subject, $"{where} has {empty} triangle(s) without area."));
  }
}
