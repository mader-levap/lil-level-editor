using System;
using System.Linq;
using System.Runtime.InteropServices;
using Stride.Rendering;
using Stride.Rendering.Compositing;
using Stride.Rendering.Shadows;

namespace LostInLimbo.LevelEditor.Services.Lighting;

/// <summary>
/// Tells the shaders of see-through materials whether a shadow map is drawn or the image (shader <c>SeeThroughShadow</c>). They run for both,
/// but frosted glass, for example, is opaque in the image, as it shows what is behind it by itself, and must let light through in a shadow map.
/// </summary>
public sealed class SeeThroughShadowFeature : SubRenderFeature
{
  /// <summary>Place of the value among those that each view has.</summary>
  private ConstantBufferOffsetReference _drawsShadowMap;

  /// <summary>
  /// Adds this to what draws the level.
  /// </summary>
  /// <param name="compositor">The compositor.</param>
  /// <returns>Whether there was something to add it to, without one already.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="compositor"/> is null.</exception>
  public static bool AddTo(GraphicsCompositor compositor)
  {
    ArgumentNullException.ThrowIfNull(compositor);
    MeshRenderFeature? meshes = compositor.RenderFeatures.OfType<MeshRenderFeature>().FirstOrDefault();
    if (meshes == null || meshes.RenderFeatures.OfType<SeeThroughShadowFeature>().Any()) return false;
    meshes.RenderFeatures.Add(new SeeThroughShadowFeature());
    return true;
  }

  /// <inheritdoc />
  protected override void InitializeCore()
  {
    base.InitializeCore();
    _drawsShadowMap = ((RootEffectRenderFeature)RootRenderFeature).CreateViewCBufferOffsetSlot(SeeThroughShadowKeys.DrawsShadowMap.Name);
  }

  /// <inheritdoc />
  public override void Prepare(RenderDrawContext context)
  {
    foreach (RenderView view in RenderSystem.Views)
    {
      int drawsShadowMap = BitConverter.SingleToInt32Bits(view is ShadowMapRenderView ? 1f : 0f);
      foreach (ViewResourceGroupLayout layout in view.Features[RootRenderFeature.Index].Layouts)
      {
        // Only shaders that ask for the value have a place for it.
        int offset = layout.GetConstantBufferOffset(_drawsShadowMap);
        if (offset < 0) continue;
        Marshal.WriteInt32(layout.Entries[view.Index].Resources.ConstantBuffer.Data, offset, drawsShadowMap);
      }
    }
  }
}
