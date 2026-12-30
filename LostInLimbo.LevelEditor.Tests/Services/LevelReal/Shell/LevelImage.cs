using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// An image that is drawn on surfaces, read from the repository: its texture asset can't be read without a graphics device.
/// </summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="Pixels">Pixels as stored, row by row from the top.</param>
internal sealed record LevelImage(int Width, int Height, Color[] Pixels)
{
  /// <summary>File that marks the repository's root folder.</summary>
  private const string SolutionFile = "LostInLimbo.LevelEditor.slnx";

  /// <summary>Folder of the Game project.</summary>
  private static readonly string GameFolder = FindGameFolder();

  /// <summary>
  /// Reads an image, and checks that it has an asset with the URL that the editor loads, and sides that allow all mipmaps.
  /// </summary>
  /// <param name="file">File in <c>Resources/Game/</c>, with <c>/</c>.</param>
  /// <returns>The image.</returns>
  public static LevelImage Read(string file)
  {
    Assert.True(File.Exists(Path.Combine(GameFolder, "Assets", TextureAssets.UrlOf(file) + ".sdtex")), $"{file} has no asset. The command \"assets\" of the asset tool creates it.");
    using FileStream stream = File.OpenRead(Path.Combine(GameFolder, "Resources", "Game", file));
    using Image image = Image.Load(stream, loadAsSRGB: true) ?? throw new InvalidDataException($"{file} is no image.");
    PixelBuffer buffer = image.PixelBuffer[0];
    Assert.True(MathUtil.IsPow2(buffer.Width) && MathUtil.IsPow2(buffer.Height), $"{file}: the sides must be powers of two.");
    Color[] pixels = buffer.GetPixels<Color>();
    if (buffer.Format is PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb) pixels = [.. pixels.Select(pixel => new Color(pixel.B, pixel.G, pixel.R, pixel.A))];
    else Assert.True(buffer.Format is PixelFormat.R8G8B8A8_UNorm or PixelFormat.R8G8B8A8_UNorm_SRgb, $"{file}: unexpected pixel format {buffer.Format}.");
    return new LevelImage(buffer.Width, buffer.Height, pixels);
  }

  /// <summary>Finds the folder of the Game project.</summary>
  /// <returns>Path.</returns>
  private static string FindGameFolder()
  {
    DirectoryInfo? root = new(AppContext.BaseDirectory);
    while (root != null && !File.Exists(Path.Combine(root.FullName, SolutionFile))) root = root.Parent;
    return Path.Combine(root?.FullName ?? throw new InvalidOperationException("The repository was not found."), "LostInLimbo.LevelEditor.Game");
  }
}
