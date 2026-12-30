using System;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Textures of the patterns of walls, floors and the like (<see cref="PatternMaps"/>).
/// </summary>
/// <remarks>Owns the textures and disposes them.</remarks>
/// <param name="graphicsDevice">Graphics device.</param>
/// <param name="content">Content manager.</param>
/// <param name="warn">Called once for each image that is missing.</param>
public sealed class PatternTextures(GraphicsDevice graphicsDevice, ContentManager content, Action<string> warn) : IDisposable
{
  /// <summary>The textures.</summary>
  private readonly TextureAssets _assets = new(graphicsDevice, content, warn);

  /// <summary>
  /// Gets the texture of one image of a pattern.
  /// </summary>
  /// <param name="colorFile">File of the pattern's color image, for example <c>AdvPlaceholder/Geometry/Plain.png</c>.</param>
  /// <param name="map">Which of the pattern's images.</param>
  /// <returns>
  /// The shared texture, or a neutral one when the image is missing; null for a missing color or metalness image. Only metalness may be
  /// missing without a warning.
  /// </returns>
  /// <exception cref="ObjectDisposedException">The set was disposed.</exception>
  public Texture? Get(string colorFile, EnPatternMap map)
  {
    string file = PatternMaps.FileOf(colorFile, map);
    return PatternMaps.NeutralOf(map) is { } neutral ? _assets.Get(file, neutral) : _assets.Get(file, isOptional: map == EnPatternMap.Metalness);
  }

  /// <summary>
  /// Disposes the textures. Nothing drawn may use them any more.
  /// </summary>
  public void Dispose() => _assets.Dispose();
}
