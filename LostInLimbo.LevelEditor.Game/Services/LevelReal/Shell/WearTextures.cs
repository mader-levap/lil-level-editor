using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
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
/// Loads the images of wear sets, each set once, when it is first needed.
/// </summary>
/// <remarks>
/// They are plain PNG files, not Stride assets: the Game project copies <c>Resources/Game/Wear/</c> to <see cref="ContentFolder"/> in
/// the output folder. Owns the textures and disposes them.
/// </remarks>
/// <param name="graphicsDevice">Graphics device.</param>
/// <param name="warn">Called once for each image that can't be used.</param>
public sealed class WearTextures(GraphicsDevice graphicsDevice, Action<string> warn) : IDisposable
{
  /// <summary>Folder (relative to the application base directory) with one folder for each set.</summary>
  public static readonly string ContentFolder = Path.Combine("LevelContent", "Wear");

  /// <summary>
  /// The images of every set in the order of <see cref="WearImages"/>, and what stands in for one that can't be used: a mask by which
  /// nothing is ever reached, gray, and a flat relief.
  /// </summary>
  private static readonly (string Name, EnImageKind Kind, Color StandIn)[] Images =
  [
    ("mask", EnImageKind.Data, new Color(255, 255, 255)),
    ("color", EnImageKind.Color, new Color(128, 128, 128)),
    ("normal", EnImageKind.Normal, new Color(128, 128, 255)),
  ];

  /// <summary>Graphics device.</summary>
  private readonly GraphicsDevice _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));

  /// <summary>Gets told about each image that can't be used.</summary>
  private readonly Action<string> _warn = warn ?? throw new ArgumentNullException(nameof(warn));

  /// <summary>Loaded sets by name.</summary>
  private readonly Dictionary<string, WearImages> _sets = new(StringComparer.Ordinal);

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <summary>
  /// Gets the path of an image of a set.
  /// </summary>
  /// <param name="set">The set.</param>
  /// <param name="image">Which image: mask, color or normal.</param>
  /// <returns>Path relative to the folder of all sets.</returns>
  public static string FileOf(WearSet set, string image) => Path.Combine(set.Name, $"{set.Name}_{image}.png");

  /// <summary>
  /// Gets the images of a set.
  /// </summary>
  /// <param name="set">The set.</param>
  /// <returns>Shared textures; neutral ones for images that can't be used.</returns>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public WearImages Get(WearSet set)
  {
    ArgumentNullException.ThrowIfNull(set);
    Load([set]);
    return _sets[set.Name];
  }

  /// <summary>
  /// Loads the sets that aren't loaded yet. Many at once take much less time than one after another.
  /// </summary>
  /// <param name="sets">The sets; the same one may come more than once.</param>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public void Load(IEnumerable<WearSet> sets)
  {
    ObjectDisposedException.ThrowIf(_disposed, this);
    ArgumentNullException.ThrowIfNull(sets);
    WearSet[] missing = [.. sets.DistinctBy(set => set.Name).Where(set => !_sets.ContainsKey(set.Name))];
    if (missing.Length == 0) return;

    (IReadOnlyList<MipmapLevel>[] images, IReadOnlyList<string> problems) = Read(missing);
    foreach (string problem in problems) _warn(problem);
    for (int index = 0; index < missing.Length; index++)
    {
      Texture[] textures = [.. Images.Select((image, number) => PatternTextures.Create(_graphicsDevice, images[index * Images.Length + number], image.Kind))];
      _sets[missing[index].Name] = new WearImages(textures[0], textures[1], textures[2]);
    }
  }

  /// <summary>
  /// Reads the images of sets from disk, several at the same time. Needs no graphics device.
  /// </summary>
  /// <param name="sets">The sets.</param>
  /// <returns>
  /// Mask, color and normal of the first set with their mipmaps, then those of the next; one pixel for an image that can't be used. And
  /// why images can't be used.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="sets"/> is null.</exception>
  public static (IReadOnlyList<MipmapLevel>[] Images, IReadOnlyList<string> Problems) Read(IReadOnlyList<WearSet> sets)
  {
    ArgumentNullException.ThrowIfNull(sets);
    var images = new IReadOnlyList<MipmapLevel>[sets.Count * Images.Length];
    var problems = new string?[images.Length];
    Parallel.For(0, images.Length, index =>
    {
      (string name, EnImageKind kind, Color standIn) = Images[index % Images.Length];
      string path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ContentFolder, FileOf(sets[index / Images.Length], name)));
      images[index] = PatternImages.TryRead(path, kind, out IReadOnlyList<MipmapLevel>? levels, out problems[index]) ? levels : [new MipmapLevel(1, 1, [standIn])];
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
    foreach (WearImages images in _sets.Values)
    {
      images.Mask.Dispose();
      images.Color.Dispose();
      images.Normal.Dispose();
    }
    _sets.Clear();
  }
}
