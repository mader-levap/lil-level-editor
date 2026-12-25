using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Writes a brief as JSON for the Blender scripts (<c>guides.py</c> and <c>look.py</c>), which read these names.
/// </summary>
public static class BriefJson
{
  /// <summary>Indented, and readable for people too.</summary>
  private static readonly JsonSerializerOptions Options = new()
  {
    WriteIndented = true,
    PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
  };

  /// <summary>
  /// Writes a brief.
  /// </summary>
  /// <param name="brief">Brief.</param>
  /// <param name="images">Color images of the slots, for scripts that show them.</param>
  /// <returns>JSON.</returns>
  public static string Write(AssetBrief brief, params IEnumerable<SlotImage> images)
  {
    ArgumentNullException.ThrowIfNull(brief);
    return JsonSerializer.Serialize(new
    {
      brief.Key,
      brief.Kind,
      brief.Model,
      brief.Description,
      brief.General,
      Box = brief.Bounds is { } bounds ? new { Min = Numbers(bounds.Min), Max = Numbers(bounds.Max), bounds.OpenBelow } : null,
      brief.Pivot,
      brief.Stretch,
      brief.TriangleLimit,
      brief.Slots,
      Boxes = brief.Boxes.Select(box => new { box.Name, Min = Numbers(box.Min), Max = Numbers(box.Max) }),
      brief.Notes,
      Images = images,
    }, Options);
  }

  /// <summary>
  /// A point as a list, as Blender takes it.
  /// </summary>
  /// <param name="point">Point.</param>
  /// <returns>X, Y and Z.</returns>
  private static float[] Numbers(Vector3 point) => [point.X, point.Y, point.Z];
}
