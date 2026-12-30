using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Images;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Darkens corners and narrow gaps (screen-space ambient occlusion) before glass is drawn.
/// </summary>
/// <remarks>
/// Stride does this at the very end, from the depth of what is behind the glass. That drew sharp corners over frosted glass, and too
/// dark ones over clear glass.
/// </remarks>
/// <param name="transparentStage">Stage that draws transparent things.</param>
public sealed class OcclusionFeature(RenderStage transparentStage) : BeforeGlassFeature(transparentStage)
{
  /// <summary>Stride's effect with its settings. Off until something switches it on.</summary>
  public AmbientOcclusion Effect { get; } = new() { Enabled = false };

  /// <inheritdoc />
  protected override void InitializeCore()
  {
    base.InitializeCore();
    Effect.Initialize(Context);
  }

  /// <inheritdoc />
  protected override bool IsNeeded(RenderViewStage stage) => Effect.Enabled;

  /// <inheritdoc />
  protected override void Work(RenderDrawContext context, RenderView view, RenderViewStage stage, Texture image, Texture depth)
  {
    // The effect can't read the image it writes.
    Texture copy = context.GraphicsContext.Allocator.GetTemporaryTexture2D(image.Description);
    context.CommandList.Copy(image, copy);
    Effect.SetColorDepthInput(copy, depth);
    Effect.SetOutput(image);
    Effect.Draw(context, "Occlusion before glass");
    context.GraphicsContext.Allocator.ReleaseReference(copy);
  }

  /// <inheritdoc />
  protected override void Destroy()
  {
    Effect.Dispose();
    base.Destroy();
  }
}
