using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Blender;

/// <summary>
/// What the script <c>light.py</c> needs to make the picture of a lamp's light.
/// </summary>
public sealed class LightPictureJob
{
  /// <summary>Width of a picture, once around the lamp, pixels. The editor wants all pictures to have the same size (<c>LampPicture</c>).</summary>
  public const int Width = 512;

  /// <summary>Height of a picture, from straight down to straight up, pixels.</summary>
  public const int Height = 256;

  /// <summary>Has to grow whenever the script makes other pictures from the same data, or old ones would count as right.</summary>
  private const int Version = 2;

  /// <summary>As the script reads it.</summary>
  private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

  /// <summary>
  /// Prepares the job.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <param name="model">Model, which has to be exported.</param>
  /// <param name="picture">Picture.</param>
  /// <exception cref="IOException">A file can't be read.</exception>
  public LightPictureJob(RepoPaths paths, AssetLocation model, LightPicture picture)
  {
    ArgumentNullException.ThrowIfNull(paths);
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(picture);
    var slots = picture.Slots.Select(slot =>
    {
      MaterialPlace? place = paths.MaterialOf(model, slot.Name, slot.Shared);
      string? image = place != null && File.Exists(place.Color.File) ? place.Color.File : null;
      // The image of a single model has the real colors.
      return (slot.Name, slot.Through, slot.Blur, Color: image != null && !place!.IsShared ? null : slot.Color, Image: image);
    }).ToArray();
    float[] light = [picture.Light.X, picture.Light.Y, picture.Light.Z];

    // The folder of the repository doesn't matter for the picture, only what is in the files.
    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(
      new { Version, Width, Height, light, Slots = slots.Select(slot => new { slot.Name, slot.Through, slot.Blur, slot.Color, HasImage = slot.Image != null }) }, Options));
    foreach (string file in slots.Select(slot => slot.Image).OfType<string>().Prepend(paths.GlbFile(model)))
      hash.AppendData(SHA256.HashData(File.ReadAllBytes(file)));
    Stamp = Convert.ToHexStringLower(hash.GetHashAndReset());

    Json = JsonSerializer.Serialize(
      new { Width, Height, light, Stamp, Slots = slots.Select(slot => new { slot.Name, slot.Through, slot.Blur, slot.Color, slot.Image }) }, Options);
  }

  /// <summary>Stands for all the picture is made from. The script writes it into the file, so that an outdated picture is noticed.</summary>
  public string Stamp { get; }

  /// <summary>The job as the script reads it.</summary>
  public string Json { get; }
}
