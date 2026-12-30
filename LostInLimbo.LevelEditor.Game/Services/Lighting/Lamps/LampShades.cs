using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Stride.Core.Diagnostics;
using Stride.Graphics;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Services.Lighting.Lamps;

/// <summary>
/// The shades through which lamps shine, with the texture from which the shaders read their pictures. Belongs to a <see cref="LampProfiles"/>.
/// </summary>
/// <remarks>
/// Like a profile, a shade is kept next to its light. A lamp with a shade doesn't need its profile: the picture says more.
/// Game thread only, except for <see cref="Attach"/> and <see cref="Of"/>.
/// </remarks>
public sealed class LampShades : IDisposable
{
  /// <summary>Largest number of different pictures. Each takes 1 MB on the graphics card.</summary>
  public const int Capacity = 64;

  /// <summary>Place of a lamp without a picture.</summary>
  public const int None = -1;

  /// <summary>Log of this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(LampShades));

  /// <summary>Shade of each light that has one. It forgets a light that nobody uses any more.</summary>
  private static readonly ConditionalWeakTable<ILight, LampShade> Attached = [];

  /// <summary>Pictures in the texture, in the order of their places.</summary>
  private readonly List<LampPicture> _pictures = [];

  /// <summary>Whether <see cref="Texture"/> lacks a picture.</summary>
  private bool _isTextureOld;

  /// <summary>Whether it was reported that there are too many pictures.</summary>
  private bool _isFullReported;

  /// <summary>All pictures, one above the other; null before the first frame. Never empty, or the shader had nothing to read from.</summary>
  public Texture? Texture { get; private set; }

  /// <summary>
  /// Lets a light that shines in all directions shine through a shade, instead of the one it had. Shows in the next frame.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="shade">The shade.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void Attach(LightPoint light, LampShade shade)
  {
    ArgumentNullException.ThrowIfNull(light);
    ArgumentNullException.ThrowIfNull(shade);
    Attached.AddOrUpdate(light, shade);
  }

  /// <summary>
  /// Finds the shade of a light.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <returns>Its shade; null when it has none.</returns>
  public static LampShade? Of(ILight light) => Attached.TryGetValue(light, out LampShade? shade) ? shade : null;

  /// <summary>
  /// Finds the place of a light's picture in the texture, and makes one if needed.
  /// </summary>
  /// <param name="light">The light.</param>
  /// <param name="shade">Its shade; null when it shines as without one.</param>
  /// <returns>The place; <see cref="None"/> without a shade.</returns>
  public int PlaceOf(ILight light, out LampShade? shade)
  {
    shade = Of(light);
    if (shade == null) return None;
    int place = _pictures.IndexOf(shade.Picture);
    if (place >= 0) return place;
    if (_pictures.Count < Capacity)
    {
      _pictures.Add(shade.Picture);
      _isTextureOld = true;
      return _pictures.Count - 1;
    }

    if (!_isFullReported) Log.Warning($"There are more than {Capacity} different pictures of light. Lamps with further ones shine as without a shade.");
    _isFullReported = true;
    shade = null;
    return None;
  }

  /// <summary>
  /// Makes the texture, if there is none or pictures were added.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  public void UpdateTexture(GraphicsDevice device)
  {
    if (Texture != null && !_isTextureOld) return;
    Texture?.Dispose();
    Texture = Make(device);
    _isTextureOld = false;
  }

  /// <inheritdoc />
  public void Dispose()
  {
    Texture?.Dispose();
    Texture = null;
  }

  /// <summary>
  /// Makes a texture of all pictures.
  /// </summary>
  /// <param name="device">Graphics device.</param>
  /// <returns>The texture; a single white pixel without any picture.</returns>
  private Texture Make(GraphicsDevice device)
  {
    int width = _pictures.Count > 0 ? LampPicture.Width : 1, height = _pictures.Count > 0 ? LampPicture.Height : 1;
    int rowBytes = width * LampPicture.Channels * Marshal.SizeOf<Half>();
    Half[][] pictures = _pictures.Count > 0 ? [.. _pictures.ConvertAll(picture => (Half[])[.. picture.Values])] : [[Half.One, Half.One, Half.One, Half.One]];
    GCHandle[] pinned = Array.ConvertAll(pictures, values => GCHandle.Alloc(values, GCHandleType.Pinned));
    try
    {
      DataBox[] data = Array.ConvertAll(pinned, values => new DataBox(values.AddrOfPinnedObject(), rowBytes, rowBytes * height));
      // One more than needed when there is only one: Stride makes a plain texture of a single picture, which the shader can't read as several.
      if (data.Length == 1) data = [data[0], data[0]];
      return Texture.New2D(device, width, height, 1, PixelFormat.R16G16B16A16_Float, data, arraySize: data.Length);
    }
    finally
    {
      foreach (GCHandle values in pinned) values.Free();
    }
  }
}
