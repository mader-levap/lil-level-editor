using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Textures of the pattern images (<see cref="PatternImages"/>), each loaded once, on first use.
/// </summary>
/// <remarks>Owns the textures and disposes them.</remarks>
public sealed class PatternTextures : IDisposable
{
  /// <summary>Bytes per pixel.</summary>
  private const int PixelBytes = 4;

  /// <summary>Graphics device the textures are created for.</summary>
  private readonly GraphicsDevice _graphicsDevice;

  /// <summary>Gets told about each image that can't be used.</summary>
  private readonly Action<string> _warn;

  /// <summary>Loaded textures by file name, also stand-ins and null, so an image that can't be used is reported only once.</summary>
  private readonly Dictionary<string, Texture?> _textures = new(StringComparer.Ordinal);

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <summary>
  /// Creates the set; nothing is loaded yet.
  /// </summary>
  /// <param name="graphicsDevice">Graphics device.</param>
  /// <param name="warn">Called once for each image that can't be used.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public PatternTextures(GraphicsDevice graphicsDevice, Action<string> warn)
  {
    _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
    _warn = warn ?? throw new ArgumentNullException(nameof(warn));
  }

  /// <summary>
  /// Gets the texture of one image of a pattern.
  /// </summary>
  /// <param name="colorFile">File name of the pattern's color image, for example <c>Plain.png</c>.</param>
  /// <param name="map">Which of the pattern's images.</param>
  /// <returns>
  /// The shared texture, or a neutral one when the image can't be used; null for a color or metalness image that can't.
  /// </returns>
  /// <exception cref="ObjectDisposedException">The set was disposed.</exception>
  public Texture? Get(string colorFile, EnPatternMap map)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    string file = PatternMaps.FileOf(colorFile, map);
    if (_textures.TryGetValue(file, out Texture? texture)) return texture;

    if (PatternImages.ReadMap(PatternImages.ResolvePath(file), map, _warn) is { } levels) texture = Create(_graphicsDevice, levels, PatternMaps.KindOf(map));
    _textures[file] = texture;
    return texture;
  }

  /// <summary>
  /// Disposes the textures. Nothing drawn may use them any more.
  /// </summary>
  public void Dispose()
  {
    if (_disposed) return;
    _disposed = true;

    foreach (Texture? texture in _textures.Values) texture?.Dispose();
    _textures.Clear();
  }

  /// <summary>
  /// Creates a texture with all its mipmaps.
  /// </summary>
  /// <param name="graphicsDevice">Graphics device.</param>
  /// <param name="levels">Levels from <see cref="MipmapChain"/>.</param>
  /// <param name="kind">What the pixels stand for: only colors are sRGB.</param>
  /// <returns>The texture.</returns>
  internal static Texture Create(GraphicsDevice graphicsDevice, IReadOnlyList<MipmapLevel> levels, EnImageKind kind)
  {
    PixelFormat format = kind == EnImageKind.Color ? PixelFormat.R8G8B8A8_UNorm_SRgb : PixelFormat.R8G8B8A8_UNorm;
    var handles = new GCHandle[levels.Count];
    var boxes = new DataBox[levels.Count];
    try
    {
      for (int index = 0; index < boxes.Length; index++)
      {
        MipmapLevel level = levels[index];
        handles[index] = GCHandle.Alloc(level.Pixels, GCHandleType.Pinned); // Stride reads the pixels through pointers
        boxes[index] = new DataBox(handles[index].AddrOfPinnedObject(), level.Width * PixelBytes, level.Pixels.Length * PixelBytes);
      }
      return Texture.New2D(graphicsDevice, levels[0].Width, levels[0].Height, boxes.Length, format, boxes,
                           TextureFlags.ShaderResource, 1, GraphicsResourceUsage.Immutable);
    }
    finally
    {
      foreach (GCHandle handle in handles)
      {
        if (handle.IsAllocated) handle.Free();
      }
    }
  }
}
