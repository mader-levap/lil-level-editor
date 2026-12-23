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

  /// <summary>Loaded textures by file name; null for an image that can't be used, so it is reported only once.</summary>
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
  /// Gets the texture of an image.
  /// </summary>
  /// <param name="file">File name, for example <c>Plain.png</c>.</param>
  /// <returns>The shared texture; null when the image can't be used.</returns>
  /// <exception cref="ObjectDisposedException">The set was disposed.</exception>
  public Texture? Get(string file)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (_textures.TryGetValue(file, out Texture? texture)) return texture;

    if (PatternImages.TryRead(PatternImages.ResolvePath(file), out IReadOnlyList<MipmapLevel>? levels, out string? problem))
      texture = Create(levels);
    else _warn(problem);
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
  /// <param name="levels">Levels from <see cref="MipmapChain"/>.</param>
  /// <returns>The texture.</returns>
  private Texture Create(IReadOnlyList<MipmapLevel> levels)
  {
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
      return Texture.New2D(_graphicsDevice, levels[0].Width, levels[0].Height, boxes.Length, PixelFormat.R8G8B8A8_UNorm_SRgb, boxes,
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
