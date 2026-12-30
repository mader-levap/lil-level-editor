using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Repo;
using LostInLimbo.LevelEditor.AssetGen.StrideAssets;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Checks the texture assets of the images that the editor draws on surfaces itself: patterns and wear sets. Changes nothing.
/// </summary>
public static class SurfaceChecks
{
  /// <summary>
  /// Checks all of them, of every theme.
  /// </summary>
  /// <param name="paths">Repository.</param>
  /// <returns>Findings.</returns>
  public static IReadOnlyList<Finding> CheckAll(RepoPaths paths)
  {
    ArgumentNullException.ThrowIfNull(paths);
    var findings = new List<Finding>();
    IReadOnlyList<RootAssetInfo>? roots = RepositoryChecks.Try(() => AssetReader.ReadRootAssets(paths.PackageFile), out string? packageProblem);
    if (roots == null) Error(paths.PackageFile, packageProblem!);

    IReadOnlyList<SurfaceImage> images = paths.SurfaceImages();
    foreach (SurfaceImage image in images)
    {
      string file = image.Place.TextureFile;
      if (!File.Exists(file))
      {
        Error(file, "The image has no Stride asset. The command \"assets\" creates it.");
        continue;
      }
      if (RepositoryChecks.Try(() => AssetReader.ReadSurface(image), out string? problem) is not { } texture)
      {
        Error(file, problem!);
        continue;
      }
      if (!string.Equals(texture.Source, image.Place.File, StringComparison.OrdinalIgnoreCase))
        Error(file, $"Its source is {(texture.Source == null ? "missing" : paths.Show(texture.Source))}, but should be {paths.Show(image.Place.File)}.");
      if (texture.Problem != null) Error(file, texture.Problem);
      if (roots != null && !roots.Contains(new RootAssetInfo(texture.Id, image.Place.Url)))
        Error(file, "It is not in RootAssets of the .sdpkg, so Stride wouldn't compile it. The command \"assets\" adds it.");
    }

    HashSet<string> expected = new(images.Select(image => image.Place.TextureFile), StringComparer.OrdinalIgnoreCase);
    foreach (string file in paths.SurfaceTextures().Where(file => !expected.Contains(file))) Error(file, "There is no image for it.");
    HashSet<string> urls = new(images.Select(image => image.Place.Url), StringComparer.Ordinal);
    foreach (RootAssetInfo root in (roots ?? []).Where(root => RepoPaths.IsSurfaceUrl(root.Url) && !urls.Contains(root.Url)))
      Error(paths.PackageFile, $"RootAssets has {root.Url}, for which there is no image.");
    return findings;

    void Error(string file, string message) => findings.Add(Finding.Error(paths.Show(file), message));
  }
}
