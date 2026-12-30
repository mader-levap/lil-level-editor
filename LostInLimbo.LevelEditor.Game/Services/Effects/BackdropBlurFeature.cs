using System;
using System.Collections.Generic;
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
/// They are made while the transparent things are drawn, right before the first pane, and again before nearer panes with something
/// transparent behind them (<see cref="BackdropPlan"/>). So such glass shows all that is behind it. Transparent things have no depth, so
/// they get as blurred as what is behind them.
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

  /// <summary>The transparent things in view, the farthest first. Kept, so that no frame needs a new one; may be longer.</summary>
  private TransparentThing[] _things = [];

  /// <summary>Things before which the images are made; see <see cref="BackdropPlan.Fill"/>.</summary>
  private readonly List<int> _moments = [];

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
      if (IsFrosted(node.RenderObject)) return true;
    return false;
  }

  /// <inheritdoc />
  protected override void Work(RenderDrawContext context, RenderView view, RenderViewStage stage, Texture image, Texture depth)
  {
    List<RenderNodeFeatureReference> nodes = stage.SortedRenderNodes;
    int count = stage.RenderNodes.Count;
    if (_things.Length < count) _things = new TransparentThing[count];
    for (int i = 0; i < count; i++) _things[i] = new TransparentThing(IsFrosted(nodes[i].RenderObject), ScreenArea.Of(nodes[i].RenderObject.BoundingBox, view.ViewProjection));
    BackdropPlan.Fill(_things.AsSpan(0, count), _moments);

    // It is the same texture each time, so what was bound to the shaders stays right.
    CommandList commands = context.CommandList;
    Texture target = commands.DepthStencilBuffer;
    int drawn = 0;
    foreach (int moment in _moments)
    {
      DrawThings(context, view, stage, drawn, moment);
      drawn = moment;
      using (context.PushRenderTargetsAndRestore()) MakeImages(context, view, image, depth);
      MakeReadyForGlass(commands, image, target);
    }
    LeaveOut(stage, drawn);
  }

  /// <summary>
  /// Draws a part of the transparent things into the image, as Stride does.
  /// </summary>
  /// <param name="context">Draw context.</param>
  /// <param name="view">The view.</param>
  /// <param name="stage">The stage with the transparent things in view.</param>
  /// <param name="start">Index of the first one.</param>
  /// <param name="end">Index after the last one.</param>
  private static void DrawThings(RenderDrawContext context, RenderView view, RenderViewStage stage, int start, int end)
  {
    for (int next; start < end; start = next)
    {
      RootRenderFeature feature = stage.SortedRenderNodes[start].RootRenderFeature;
      next = start + 1;
      while (next < end && stage.SortedRenderNodes[next].RootRenderFeature == feature) next++;
      feature.Draw(context, view, stage, start, next);
    }
  }

  /// <summary>
  /// Takes the first things out of the stage, because they are drawn already. Stride draws what is left right after this, and fills the
  /// stage anew for each frame.
  /// </summary>
  /// <param name="stage">The stage with the transparent things in view.</param>
  /// <param name="count">How many.</param>
  private static void LeaveOut(RenderViewStage stage, int count)
  {
    if (count == 0) return;
    // Stride takes the number of things from the one list, and the things from the other.
    stage.SortedRenderNodes.RemoveRange(0, count);
    stage.RenderNodes.Clear(false);
    stage.RenderNodes.AddRange(stage.SortedRenderNodes);
    stage.RenderNodes.Close();
  }

  /// <summary>
  /// Whether something transparent is frosted glass.
  /// </summary>
  /// <param name="thing">The thing.</param>
  /// <returns>True when it is.</returns>
  private static bool IsFrosted(RenderObject thing) => thing is RenderMesh { MaterialPass: { } pass } && FrostFeature.IsIn(pass);

  /// <summary>
  /// Makes the blurred images, and hands them to the shaders.
  /// </summary>
  /// <param name="context">Draw context. Its render targets are changed.</param>
  /// <param name="view">The view.</param>
  /// <param name="image">The image as far as it is drawn.</param>
  /// <param name="depth">Depth of everything opaque.</param>
  private void MakeImages(RenderDrawContext context, RenderView view, Texture image, Texture depth)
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
