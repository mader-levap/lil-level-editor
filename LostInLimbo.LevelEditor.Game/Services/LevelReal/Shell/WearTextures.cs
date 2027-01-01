using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// The three textures of a <see cref="WearSet"/>.
/// </summary>
/// <param name="Mask">Red: when a pixel is lost; green: when something settles on it; blue: roughness of what is beneath.</param>
/// <param name="Color">Color of what is beneath.</param>
/// <param name="Normal">Its relief, green up.</param>
public sealed record WearImages(Texture Mask, Texture Color, Texture Normal);

/// <summary>
/// Textures of wear sets, each loaded when it is first needed.
/// </summary>
/// <remarks>Owns the textures and disposes them.</remarks>
/// <param name="graphicsDevice">Graphics device.</param>
/// <param name="content">Content manager.</param>
/// <param name="warn">Called once for each image that is missing.</param>
public sealed class WearTextures(GraphicsDevice graphicsDevice, ContentManager content, Action<string> warn) : IDisposable
{
  /// <summary>Names of the images of every set.</summary>
  public const string Mask = "mask", Color = "color", Normal = "normal";

  /// <summary>Folder with one folder for each set.</summary>
  private const string Folder = "Wear";

  /// <summary>Stands in for a mask: nothing is ever reached.</summary>
  private static readonly Color NoMask = new(255, 255, 255);

  /// <summary>Stands in for a color: a medium gray, linear.</summary>
  private static readonly Color NoColor = new(55, 55, 55);

  /// <summary>Stands in for a relief: a flat one.</summary>
  private static readonly Color NoNormal = new(128, 128, 255);

  /// <summary>
  /// Stands for the mask of a mere picture (<see cref="WearSet.Picture"/>): it is seen everywhere, nothing settles on it, and it is rough, so that
  /// reflections don't hide it.
  /// </summary>
  private static readonly Color PictureMask = new(0, 255, 200);

  /// <summary>The textures.</summary>
  private readonly TextureAssets _assets = new(graphicsDevice, content, warn);

  /// <summary>
  /// Gets the file of an image of a set.
  /// </summary>
  /// <param name="set">The set.</param>
  /// <param name="image">Which image: <see cref="Mask"/>, <see cref="Color"/> or <see cref="Normal"/>.</param>
  /// <returns>File in <c>Resources/Game/</c>, with <c>/</c>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
  public static string FileOf(WearSet set, string image)
  {
    ArgumentNullException.ThrowIfNull(set);
    return $"{Folder}/{set.Name}/{set.Name}_{image}.png";
  }

  /// <summary>
  /// Gets the images of a set.
  /// </summary>
  /// <param name="set">The set.</param>
  /// <returns>Shared textures; neutral ones for images that are missing.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="set"/> is null.</exception>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public WearImages Get(WearSet set)
  {
    ArgumentNullException.ThrowIfNull(set);
    if (set.Picture is { } picture) return new WearImages(_assets.Even(PictureMask), _assets.GetAsset(picture) ?? _assets.Even(NoColor), _assets.Even(NoNormal));
    return new WearImages(_assets.Get(FileOf(set, Mask), NoMask), _assets.Get(FileOf(set, Color), NoColor), _assets.Get(FileOf(set, Normal), NoNormal));
  }

  /// <summary>
  /// Disposes the textures. Nothing drawn may use them any more.
  /// </summary>
  public void Dispose() => _assets.Dispose();
}
