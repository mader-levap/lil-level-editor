using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Core.Serialization.Contents;
using Stride.Rendering;
using Stride.Rendering.Materials;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Loads models and materials that are Stride assets and keeps them until it is disposed, so only the first request reads files.
/// </summary>
/// <param name="content">Content manager.</param>
/// <param name="wear">Damages the copies of materials; not owned.</param>
public sealed class LevelModels(ContentManager content, WearMaterials wear) : ILevelModels, IDisposable
{
  /// <summary>Content manager.</summary>
  private readonly ContentManager _content = content ?? throw new ArgumentNullException(nameof(content));

  /// <summary>Damages the copies of materials.</summary>
  private readonly WearMaterials _wear = wear ?? throw new ArgumentNullException(nameof(wear));

  /// <summary>Requested models by URL; null for one that doesn't exist.</summary>
  private readonly Dictionary<string, Model?> _models = [];

  /// <summary>Requested materials by URL, as they were loaded; null for one that doesn't exist.</summary>
  private readonly Dictionary<string, Material?> _materials = [];

  /// <summary>Copies of materials by URL, color and wear.</summary>
  private readonly Dictionary<(string Url, Color Tint, WearSet? Wear), Material> _tinted = [];

  /// <summary>Whether <see cref="Dispose"/> has run.</summary>
  private bool _disposed;

  /// <inheritdoc />
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Model? GetModel(string url) => Load(_models, url);

  /// <inheritdoc />
  /// <exception cref="ObjectDisposedException">This was disposed.</exception>
  public Material? GetMaterial(string url, Color tint, WearSet? wear)
  {
    if (Load(_materials, url) is not { } material) return null;
    if (_tinted.TryGetValue((url, tint, wear), out Material? copy)) return copy;
    copy = Tint(material, tint);
    // Glass can only wear out, not be corrupted. A material without the feature for wear has no use for these parameters; the asset tool reports it.
    if (wear != null || !copy.Passes.Any(pass => pass.HasTransparency)) _wear.Add(copy, wear, isWorldTiled: false);
    return _tinted[(url, tint, wear)] = copy;
  }

  /// <summary>
  /// Releases everything. Nothing drawn may use it any more.
  /// </summary>
  public void Dispose()
  {
    if (_disposed) return;
    _disposed = true;
    _tinted.Clear(); // Their textures belong to the loaded materials.
    foreach (Material? material in _materials.Values)
      if (material != null) _content.Unload(material);
    foreach (Model? model in _models.Values)
      if (model != null) _content.Unload(model);
    _materials.Clear();
    _models.Clear();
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
