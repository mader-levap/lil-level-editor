using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Stride.Graphics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// One image of a pattern, as read from disk.
/// </summary>
/// <param name="File">Its file, from the folder of all patterns.</param>
/// <param name="Map">Which of the pattern's images it is.</param>
/// <param name="Levels">The image with its mipmaps, or its stand-in; null for a color or metalness image that can't be used.</param>
public sealed record PatternImage(string File, EnPatternMap Map, IReadOnlyList<MipmapLevel>? Levels);

/// <summary>
/// Textures of the pattern images (<see cref="PatternImages"/>), those of a pattern loaded once, on first use.
/// </summary>
/// <remarks>Owns the textures and disposes them.</remarks>
public sealed class PatternTextures : IDisposable
{
  /// <summary>All images a pattern can have.</summary>
  private static readonly EnPatternMap[] Maps = Enum.GetValues<EnPatternMap>();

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
    if (!_textures.ContainsKey(file)) Load([colorFile]);
    return _textures[file];
  }

  /// <summary>
  /// Loads all images of the patterns that aren't loaded yet. Many at once take much less time than one after another.
  /// </summary>
  /// <param name="colorFiles">Files of the patterns' color images; the same one may come more than once.</param>
  /// <exception cref="ArgumentNullException"><paramref name="colorFiles"/> is null.</exception>
  /// <exception cref="ObjectDisposedException">The set was disposed.</exception>
  public void Load(IEnumerable<string> colorFiles)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    ArgumentNullException.ThrowIfNull(colorFiles);
    string[] missing = [.. colorFiles.Distinct(StringComparer.Ordinal).Where(file => !_textures.ContainsKey(PatternMaps.FileOf(file, EnPatternMap.Color)))];
    if (missing.Length == 0) return;

    (IReadOnlyList<PatternImage> images, IReadOnlyList<string> problems) = Read(missing);
    foreach (string problem in problems) _warn(problem);
    foreach (PatternImage image in images)
      _textures[image.File] = image.Levels == null ? null : Create(_graphicsDevice, image.Levels, PatternMaps.KindOf(image.Map));
  }

  /// <summary>
  /// Reads all images of patterns from disk, several at the same time. Needs no graphics device.
  /// </summary>
  /// <param name="colorFiles">Files of the patterns' color images.</param>
  /// <returns>
  /// The images of the first pattern in the order of <see cref="EnPatternMap"/>, then those of the next. And why images can't be used,
  /// in the same order.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="colorFiles"/> is null.</exception>
  public static (IReadOnlyList<PatternImage> Images, IReadOnlyList<string> Problems) Read(IReadOnlyList<string> colorFiles)
  {
    ArgumentNullException.ThrowIfNull(colorFiles);
    var images = new PatternImage[colorFiles.Count * Maps.Length];
    var problems = new string?[images.Length];
    Parallel.For(0, images.Length, index =>
    {
      EnPatternMap map = Maps[index % Maps.Length];
      string file = PatternMaps.FileOf(colorFiles[index / Maps.Length], map);
      images[index] = new PatternImage(file, map, PatternImages.ReadMap(PatternImages.ResolvePath(file), map, problem => problems[index] = problem));
    });
    return (images, [.. problems.OfType<string>()]);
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
