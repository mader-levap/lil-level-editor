using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Writes how damaged the level is into all materials that can show it (<see cref="WearFeature"/>). A change shows in the next frame,
/// without a redraw of the level and without another shader.
/// </summary>
/// <remarks>Owns the images of the wear sets and disposes them. They are loaded when the first damage is shown.</remarks>
/// <param name="graphicsDevice">Graphics device.</param>
/// <param name="warn">Called once for each image that can't be used.</param>
public sealed class WearMaterials(GraphicsDevice graphicsDevice, Action<string> warn) : IDisposable
{
  /// <summary>Images of the sets.</summary>
  private readonly WearTextures _textures = new(graphicsDevice, warn);

  /// <summary>
  /// All materials that can be damaged, with their natural wear (null when they have none), and whether their images follow the world position.
  /// </summary>
  private readonly List<(Material Material, WearSet? Wear, bool IsWorldTiled)> _materials = [];

  /// <summary>What the materials show.</summary>
  private LevelWear _wear = LevelWear.None;

  /// <summary>
  /// How damaged the level is shown.
  /// </summary>
  /// <exception cref="ArgumentException">The values set are wrong (<see cref="LevelWear.Problem"/>).</exception>
  public LevelWear Wear
  {
    get => _wear;
    set
    {
      ArgumentNullException.ThrowIfNull(value);
      if (value.Problem() is { } problem) throw new ArgumentException(problem, nameof(value));
      if (_wear == value) return;
      _wear = value;
      if (value.Wear > 0.0f) _textures.Load(_materials.Select(entry => entry.Wear).OfType<WearSet>());
      foreach ((Material material, WearSet? wear, bool isWorldTiled) in _materials) Apply(material, wear, isWorldTiled);
    }
  }

  /// <summary>
  /// Adds a material that shows the damage from now on.
  /// </summary>
  /// <param name="material">Material, which needs a <see cref="WearFeature"/> to show anything; nobody else changes its parameters for wear.</param>
  /// <param name="wear">How it wears out; null when it has no natural wear and can only be corrupted.</param>
  /// <param name="isWorldTiled">Whether its images follow the world position (<see cref="WearFeature.IsWorldTiled"/>).</param>
  /// <exception cref="ArgumentNullException"><paramref name="material"/> is null.</exception>
  public void Add(Material material, WearSet? wear, bool isWorldTiled)
  {
    ArgumentNullException.ThrowIfNull(material);
    _materials.Add((material, wear, isWorldTiled));
    Apply(material, wear, isWorldTiled);
  }

  /// <summary>
  /// Disposes the images. Nothing drawn may use the materials any more.
  /// </summary>
  public void Dispose()
  {
    _materials.Clear();
    _textures.Dispose();
  }

  /// <summary>Writes the current values into one material.</summary>
  private void Apply(Material material, WearSet? wear, bool isWorldTiled)
  {
    float scale = isWorldTiled ? _wear.WallPatternScale : _wear.ModelPatternScale;
    float wearAmount = wear == null ? 0.0f : _wear.Wear;
    foreach (MaterialPass pass in material.Passes)
    {
      ParameterCollection parameters = pass.Parameters;
      parameters.Set(WearSurfaceKeys.WearAmount, wearAmount);
      parameters.Set(WearSurfaceKeys.CorruptionAmount, _wear.Corruption);
      parameters.Set(WearSurfaceKeys.WearUnevenness, _wear.Unevenness);
      if (wear != null && wearAmount > 0.0f)
      {
        WearImages images = _textures.Get(wear);
        parameters.Set(WearSurfaceKeys.WearMask, images.Mask);
        parameters.Set(WearSurfaceKeys.WearColor, images.Color);
        parameters.Set(WearSurfaceKeys.WearNormal, images.Normal);
        parameters.Set(WearSurfaceKeys.WearLoss, LossOf(wear, scale));
        parameters.Set(WearSurfaceKeys.WearDeposit, DepositOf(wear));
        parameters.Set(WearSurfaceKeys.WearDepositLook, Linear(wear.DepositColor, wear.DepositRoughness));
        parameters.Set(WearSurfaceKeys.WearAge, Linear(wear.AgeTint, wear.AgeRoughness));
      }
      // The setter lets only known sets through.
      if (_wear.Corruption > 0.0f && WearSets.FindCorruption(_wear.CorruptionSet) is { } corruption)
      {
        WearImages images = _textures.Get(corruption);
        parameters.Set(WearSurfaceKeys.CorruptionMask, images.Mask);
        parameters.Set(WearSurfaceKeys.CorruptionColor, images.Color);
        parameters.Set(WearSurfaceKeys.CorruptionNormal, images.Normal);
        parameters.Set(WearSurfaceKeys.CorruptionLoss, LossOf(corruption, scale));
        parameters.Set(WearSurfaceKeys.CorruptionDeposit, DepositOf(corruption));
        parameters.Set(WearSurfaceKeys.CorruptionDepositLook, Linear(corruption.DepositColor, corruption.DepositRoughness));
        parameters.Set(WearSurfaceKeys.CorruptionAge, Linear(corruption.AgeTint, corruption.AgeRoughness));
      }
    }
  }

  /// <summary>Numbers of what is lost, in the order of the shader.</summary>
  private static Vector4 LossOf(WearSet set, float scale) => new(set.SizeMetres * scale, set.LossDepth, set.LossStart, set.LossShare);

  /// <summary>Numbers of what settles, in the order of the shader.</summary>
  private static Vector4 DepositOf(WearSet set) => new(set.DepositStart, set.DepositShare, set.DepositSoftness, set.DepositOpacity);

  /// <summary>A color as the shader needs it, linear, with a number in place of its opacity.</summary>
  private static Vector4 Linear(Color color, float number)
  {
    Color4 linear = color.ToColor4().ToLinear();
    return new Vector4(linear.R, linear.G, linear.B, number);
  }
}
