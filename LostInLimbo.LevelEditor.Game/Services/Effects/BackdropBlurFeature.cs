using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using Stride.Core.Mathematics;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Makes the blurred images of the level that frosted glass shows (<see cref="FrostFeature"/>): several, each half as large and twice as
/// blurred as the one before. Costs nothing while no such glass is in view.
/// </summary>
/// <remarks>
/// Alpha of the images is the distance from the camera, blurred like the colors: outlines of near things would show otherwise.
/// See section 11 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// </remarks>
/// <param name="transparentStage">Stage that draws transparent things.</param>
public sealed class BackdropBlurFeature(RenderStage transparentStage) : BeforeGlassFeature(transparentStage)
{
  /// <summary>Name of the resource group in the shader <c>FrostedGlass</c>.</summary>
  private const string BackdropGroup = "Backdrop";

  /// <summary>Distance from which on nothing gets blurrier, meters.</summary>
  private const float FarthestDistance = 30f;

  /// <summary>Format of the images: colors aren't tone mapped yet, and alpha is a distance.</summary>
  private const PixelFormat Format = PixelFormat.R16G16B16A16_Float;

  /// <summary>Makes the first image.</summary>
  private readonly ImageEffectShader _start = new("BackdropStart");

  /// <summary>Makes the others.</summary>
  private readonly ImageEffectShader _blur = new("BackdropBlur");

  /// <summary>The images, as the levels of one texture; null before the first frosted glass.</summary>
  private Chain? _images;

  /// <summary>Images that are blurred along one axis only. The first is as large as the second of <see cref="_images"/>.</summary>
  private Chain? _halfBlurred;

  /// <inheritdoc />
  protected override void InitializeCore()
  {
    base.InitializeCore();
    _start.Initialize(Context);
    _blur.Initialize(Context);
  }

  /// <inheritdoc />
  protected override void Destroy()
  {
    _start.Dispose();
    _blur.Dispose();
    _images?.Dispose();
    _halfBlurred?.Dispose();
    base.Destroy();
  }

  /// <summary>
  /// Looks for frosted glass among the transparent things in view.
  /// </summary>
  /// <param name="stage">The stage with what it draws.</param>
  /// <returns>True when there is some.</returns>
  protected override bool IsNeeded(RenderViewStage stage)
  {
    foreach (RenderNodeFeatureReference node in stage.RenderNodes)
      if (node.RenderObject is RenderMesh { MaterialPass: { } pass } && FrostFeature.IsIn(pass)) return true;
    return false;
  }

  /// <inheritdoc />
  protected override void Work(RenderDrawContext context, RenderView view, Texture image, Texture depth)
  {
    Size2 size = BackdropLevels.FirstSize(new Size2(image.ViewWidth, image.ViewHeight));
    int count = BackdropLevels.Count(size);
    Chain images = Chain.Fit(ref _images, context.GraphicsDevice, size, count);
    Chain halfBlurred = Chain.Fit(ref _halfBlurred, context.GraphicsDevice, BackdropLevels.FirstSize(size), Math.Max(count - 1, 1));

    _start.Parameters.Set(BackdropStartKeys.DepthToMeters, CameraKeys.ZProjectionACalculate(view.NearClipPlane, view.FarClipPlane));
    _start.Parameters.Set(BackdropStartKeys.FarthestDistance, FarthestDistance);
    _start.SetInput(0, image);
    _start.SetInput(1, depth);
    _start.SetOutput(images.Levels[0]);
    _start.Draw(context, "Backdrop start");
    for (int level = 1; level < count; level++)
    {
      Texture from = images.Levels[level - 1], between = halfBlurred.Levels[level - 1], to = images.Levels[level];
      // Both steps are one pixel of the larger image, so both axes get blurred alike.
      Blur(context, from, between, new Vector2(1f / from.ViewWidth, 0f));
      Blur(context, between, to, new Vector2(0f, 1f / from.ViewHeight));
    }

    context.CommandList.ResourceBarrierTransition(images.Texture, BarrierLayout.ShaderResource);
    foreach (RootRenderFeature feature in RenderSystem.RenderFeatures)
      if (feature != this) feature.BindPerViewShaderResource(BackdropGroup, view, images.Texture);
  }

  /// <summary>
  /// Blurs an image along one axis into another one.
  /// </summary>
  /// <param name="context">Draw context.</param>
  /// <param name="from">Image.</param>
  /// <param name="to">Gets the result; may be smaller.</param>
  /// <param name="step">From one sample to the next, in texture coordinates.</param>
  private void Blur(RenderDrawContext context, Texture from, Texture to, Vector2 step)
  {
    _blur.Parameters.Set(BackdropBlurKeys.Step, step);
    _blur.SetInput(0, from);
    _blur.SetOutput(to);
    _blur.Draw(context, "Backdrop blur");
  }

  /// <summary>
  /// A texture with several levels, and a view of each to draw into.
  /// </summary>
  private sealed class Chain : IDisposable
  {
    /// <summary>
    /// Creates it.
    /// </summary>
    /// <param name="device">Graphics device.</param>
    /// <param name="size">Size of the first level, pixels.</param>
    /// <param name="count">Number of levels.</param>
    private Chain(GraphicsDevice device, Size2 size, int count)
    {
      Texture = Texture.New2D(device, size.Width, size.Height, count, Format, TextureFlags.ShaderResource | TextureFlags.RenderTarget);
      Levels = new Texture[count];
      for (int level = 0; level < count; level++) Levels[level] = Texture.ToTextureView(ViewType.Single, 0, level);
    }

    /// <summary>The texture.</summary>
    public Texture Texture { get; }

    /// <summary>Its levels, the largest first.</summary>
    public Texture[] Levels { get; }

    /// <summary>
    /// Replaces a texture that doesn't have the right size, for example after the window was resized.
    /// </summary>
    /// <param name="chain">Texture so far; null for none.</param>
    /// <param name="device">Graphics device.</param>
    /// <param name="size">Size of the first level, pixels.</param>
    /// <param name="count">Number of levels.</param>
    /// <returns>Texture of this size.</returns>
    public static Chain Fit(ref Chain? chain, GraphicsDevice device, Size2 size, int count)
    {
      if (chain != null && chain.Texture.Width == size.Width && chain.Texture.Height == size.Height && chain.Levels.Length == count) return chain;
      chain?.Dispose();
      return chain = new Chain(device, size, count);
    }

    /// <inheritdoc />
    public void Dispose()
    {
      foreach (Texture level in Levels) level.Dispose();
      Texture.Dispose();
    }
  }
}
