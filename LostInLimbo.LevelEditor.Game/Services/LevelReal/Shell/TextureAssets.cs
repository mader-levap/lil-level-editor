using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Textures of the images that are drawn on surfaces, most of them in <c>Resources/Game/</c>. Each is loaded once, when it is first needed.
/// </summary>
/// <remarks>
/// Stride reads a small version at once and brings the full one in the background, also when nothing draws it yet. The asset tool makes
/// the assets (command <c>assets</c>). Owns the textures and unloads them.
/// </remarks>
/// <param name="graphicsDevice">Graphics device.</param>
/// <param name="content">Content manager.</param>
/// <param name="warn">Called once for each image that is no asset.</param>
public sealed class TextureAssets(GraphicsDevice graphicsDevice, ContentManager content, Action<string> warn) : IDisposable
{
  /// <summary>Folder of all assets that mirror <c>Resources/Game/</c>.</summary>
  private const string RootUrl = "Game/";

  /// <summary>Graphics device.</summary>
  private readonly GraphicsDevice _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));

  /// <summary>Content manager.</summary>
  private readonly ContentManager _content = content ?? throw new ArgumentNullException(nameof(content));

  /// <summary>Gets told about each image that is no asset.</summary>
  private readonly Action<string> _warn = warn ?? throw new ArgumentNullException(nameof(warn));

  /// <summary>Loaded textures by URL; null for one that is no asset.</summary>
  private readonly Dictionary<string, Texture?> _loaded = new(StringComparer.Ordinal);

  /// <summary>Textures of one pixel by its color.</summary>
  private readonly Dictionary<Color, Texture> _standIns = [];

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <summary>
  /// URL of the asset that is made from an image.
  /// </summary>
  /// <param name="file">Image in <c>Resources/Game/</c> with <c>/</c>, for example <c>Home/Geometry/Tile/TileSmall.png</c>.</param>
  /// <returns>URL, for example <c>Game/Home/Geometry/Tile/TileSmall</c>.</returns>
  /// <exception cref="ArgumentException"><paramref name="file"/> is null, empty or whitespace.</exception>
  public static string UrlOf(string file)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(file);
    return RootUrl + file[..^Path.GetExtension(file).Length];
  }

  /// <summary>
  /// Gets the texture of an image.
  /// </summary>
  /// <param name="file">Image, as in <see cref="UrlOf"/>.</param>
  /// <param name="isOptional">Whether it may be missing without a warning.</param>
  /// <returns>The shared texture; null when the image is no asset.</returns>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Texture? Get(string file, bool isOptional = false) => GetAsset(UrlOf(file), isOptional);

  /// <summary>
  /// Gets a texture by the URL of its asset, also one that isn't made from an image in <c>Resources/Game/</c>.
  /// </summary>
  /// <param name="url">URL of the asset.</param>
  /// <param name="isOptional">Whether it may be missing without a warning.</param>
  /// <returns>The shared texture; null when there is no such asset.</returns>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Texture? GetAsset(string url, bool isOptional = false)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (_loaded.TryGetValue(url, out Texture? texture)) return texture;
    if (_content.Exists(url)) texture = _content.Load<Texture>(url);
    else if (!isOptional) _warn($"there is no texture asset {url}.");
    return _loaded[url] = texture;
  }

  /// <summary>
  /// Gets the texture of an image, or an even one when the image is no asset.
  /// </summary>
  /// <param name="file">Image, as in <see cref="UrlOf"/>.</param>
  /// <param name="standIn">What every pixel is then, as the shader reads it: plain numbers, no sRGB.</param>
  /// <returns>The shared texture.</returns>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Texture Get(string file, Color standIn) => Get(file) ?? Even(standIn);

  /// <summary>
  /// Gets an even texture.
  /// </summary>
  /// <param name="standIn">What every pixel is, as the shader reads it: plain numbers, no sRGB.</param>
  /// <returns>The shared texture.</returns>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Texture Even(Color standIn)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (_standIns.TryGetValue(standIn, out Texture? even)) return even;
    return _standIns[standIn] = Texture.New2D(_graphicsDevice, 1, 1, PixelFormat.R8G8B8A8_UNorm, new[] { standIn });
  }

  /// <summary>
  /// Unloads the textures. Nothing drawn may use them any more.
  /// </summary>
  public void Dispose()
  {
    if (_disposed) return;
    _disposed = true;
    foreach (Texture texture in _loaded.Values.OfType<Texture>()) _content.Unload(texture);
    foreach (Texture texture in _standIns.Values) texture.Dispose();
    _loaded.Clear();
    _standIns.Clear();
  }
}
