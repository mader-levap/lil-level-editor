using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core.Diagnostics;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Materials;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Loads models, materials and pictures of light that are Stride assets and keeps them until it is disposed, so only the first request reads files.
/// </summary>
/// <param name="content">Content manager.</param>
/// <param name="wear">Damages the copies of materials; not owned.</param>
public sealed class LevelModels(ContentManager content, WearMaterials wear) : ILevelModels, IDisposable
{
  /// <summary>Log of this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(LevelModels));

  /// <summary>Content manager.</summary>
  private readonly ContentManager _content = content ?? throw new ArgumentNullException(nameof(content));

  /// <summary>Damages the copies of materials.</summary>
  private readonly WearMaterials _wear = wear ?? throw new ArgumentNullException(nameof(wear));

  /// <summary>Requested models by URL; null for one that doesn't exist.</summary>
  private readonly Dictionary<string, Model?> _models = [];

  /// <summary>Copies of models whose slots cast other shadows, by URL and what each slot does.</summary>
  private readonly Dictionary<(string Url, string CastsShadow), Model> _otherShadows = [];

  /// <summary>Requested pictures of light by URL; null for one that doesn't exist or can't be used.</summary>
  private readonly Dictionary<string, LampPicture?> _lightPictures = [];

  /// <summary>Requested materials by URL, as they were loaded; null for one that doesn't exist.</summary>
  private readonly Dictionary<string, Material?> _materials = [];

  /// <summary>Names with which Stride begins the parameters for the scale and the offset of a material's images; each image has one of both.</summary>
  private const string TextureScale = "Material.TextureScale", TextureOffset = "Material.TextureOffset";

  /// <summary>Copies of materials by URL, color, wear and the part of their images they show.</summary>
  private readonly Dictionary<(string Url, Color Tint, WearSet? Wear, TextureArea? Picture), Material> _tinted = [];

  /// <summary>Whether the content manager can read the pixels of textures.</summary>
  private bool _readsPixels;

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <inheritdoc />
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Model? GetModel(string url) => Load(_models, url);

  /// <inheritdoc />
  /// <exception cref="ArgumentException">The model has another number of slots.</exception>
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Model? GetModel(string url, IReadOnlyList<bool?> castsShadow)
  {
    ArgumentNullException.ThrowIfNull(castsShadow);
    if (GetModel(url) is not { } model) return null;
    (string, string) key = (url, string.Join(',', castsShadow));
    if (!_otherShadows.TryGetValue(key, out Model? copy)) _otherShadows[key] = copy = ModelShadows.Copy(model, castsShadow);
    return copy;
  }

  /// <inheritdoc />
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public LampPicture? GetLightPicture(string url)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(url);
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!_lightPictures.TryGetValue(url, out LampPicture? picture)) _lightPictures[url] = picture = _content.Exists(url) ? ReadLightPicture(url) : null;
    return picture;
  }

  /// <inheritdoc />
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Material? GetMaterial(string url, Color tint, WearSet? wear, TextureArea? picture)
  {
    if (Load(_materials, url) is not { } material) return null;
    if (_tinted.TryGetValue((url, tint, wear, picture), out Material? copy)) return copy;
    copy = Tint(material, tint);
    if (picture is { } area && !TryShow(copy, area)) Log.Warning($"The material {url} can't show a part of its images: it has none, or they are not scaled by parameters.");
    // Glass can only wear out, not be corrupted. What glows can be corrupted also when it is transparent, but not without a way to wear out, which all of these have so far.
    // A material without the feature for wear has no use for these parameters; the asset tool reports it.
    if (wear != null || !copy.Passes.Any(pass => pass.HasTransparency)) _wear.Add(copy, wear, isWorldTiled: false);
    return _tinted[(url, tint, wear, picture)] = copy;
  }

  /// <summary>
  /// Releases everything. Nothing drawn may use it any more.
  /// </summary>
  public void Dispose()
  {
    if (_disposed) return;
    _disposed = true;
    _lightPictures.Clear();
    _tinted.Clear(); // Their textures belong to the loaded materials.
    _otherShadows.Clear(); // Their meshes belong to the loaded models.
    foreach (Material? material in _materials.Values)
      if (material != null) _content.Unload(material);
    foreach (Model? model in _models.Values)
      if (model != null) _content.Unload(model);
    _materials.Clear();
    _models.Clear();
  }

  /// <summary>
  /// Reads the pixels of a texture as the picture of a light. One that can't be used is reported.
  /// </summary>
  /// <param name="url">URL of the texture, which exists.</param>
  /// <returns>The picture; null when it can't be used.</returns>
  private LampPicture? ReadLightPicture(string url)
  {
    if (!_readsPixels) _content.Serializer.RegisterSerializer(new TexturePixelsSerializer());
    _readsPixels = true;
    TexturePixels pixels = _content.Load<TexturePixels>(url);
    try
    {
      if (pixels.Image is not { } image)
      {
        Log.Warning($"The picture of light {url} can't be used: it is streamed.");
        return null;
      }
      ImageDescription description = image.Description;
      // The asset compiler stores blue first when colors aren't multiplied by the opacity.
      if (description is not { Width: LampPicture.Width, Height: LampPicture.Height, Format: PixelFormat.R8G8B8A8_UNorm_SRgb or PixelFormat.B8G8R8A8_UNorm_SRgb })
      {
        Log.Warning($"The picture of light {url} can't be used: it has {description.Width} x {description.Height} pixels of the format {description.Format}. "
                    + $"It needs {LampPicture.Width} x {LampPicture.Height} of {PixelFormat.R8G8B8A8_UNorm_SRgb} or {PixelFormat.B8G8R8A8_UNorm_SRgb}.");
        return null;
      }
      LampPicture? picture = LampPicture.FromImage(image.GetPixelBuffer(0, 0).GetPixels<byte>(), description.Format == PixelFormat.B8G8R8A8_UNorm_SRgb);
      if (picture == null) Log.Warning($"The picture of light {url} can't be used: it is black.");
      return picture;
    }
    finally
    {
      _content.Unload(pixels);
      pixels.Dispose();
    }
  }

  /// <summary>
  /// Gets an asset, loading it on first request.
  /// </summary>
  /// <typeparam name="T">Its type.</typeparam>
  /// <param name="loaded">Assets requested so far.</param>
  /// <param name="url">URL.</param>
  /// <returns>The asset; null when there is none.</returns>
  private T? Load<T>(Dictionary<string, T?> loaded, string url) where T : class
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(url);
    ObjectDisposedException.ThrowIf(_disposed, this);
    if (!loaded.TryGetValue(url, out T? asset)) loaded[url] = asset = _content.Exists(url) ? _content.Load<T>(url) : null;
    return asset;
  }

  /// <summary>
  /// Makes all images of a material show one part of them. The images of its damage are not meant: they have parameters of their own.
  /// </summary>
  /// <param name="material">A copy of a material, without damage so far.</param>
  /// <param name="area">The part.</param>
  /// <returns>False when nothing changed.</returns>
  private static bool TryShow(Material material, TextureArea area)
  {
    bool isChanged = false;
    foreach (MaterialPass pass in material.Passes)
      foreach (ParameterKeyInfo info in pass.Parameters.ParameterKeyInfos.ToArray())
      {
        if (info.Key is not ValueParameterKey<Vector2> key) continue;
        if (key.Name.StartsWith(TextureScale, StringComparison.Ordinal)) pass.Parameters.Set(key, area.Scale);
        else if (key.Name.StartsWith(TextureOffset, StringComparison.Ordinal)) pass.Parameters.Set(key, area.Offset);
        else continue;
        isChanged = true;
      }
    return isChanged;
  }

  /// <summary>
  /// Copies a material in another color. The loaded one stays as it is, since all its users share it.
  /// </summary>
  /// <param name="material">Material.</param>
  /// <param name="tint">Color (sRGB).</param>
  /// <returns>Copy with the same shaders and textures.</returns>
  private static Material Tint(Material material, Color tint)
  {
    var copy = new Material();
    foreach (MaterialPass pass in material.Passes)
    {
      var parameters = new ParameterCollection(pass.Parameters);
      // Stride converts colors only while it compiles a material; parameters are linear.
      Color4 linear = tint.ToColor4().ToLinear();
      parameters.Set(MaterialKeys.DiffuseValue, linear);
      // What glows does so in its own color. Glow from an image alone has no color to set.
      if (parameters.ContainsKey(MaterialKeys.EmissiveValue)) parameters.Set(MaterialKeys.EmissiveValue, linear);
      copy.Passes.Add(new MaterialPass(parameters)
      {
        CullMode = pass.CullMode,
        DepthFunction = pass.DepthFunction,
        BlendState = pass.BlendState,
        TessellationMethod = pass.TessellationMethod,
        HasTransparency = pass.HasTransparency,
        AlphaToCoverage = pass.AlphaToCoverage,
        IsLightDependent = pass.IsLightDependent,
        PassIndex = pass.PassIndex,
      });
    }
    return copy;
  }
}
