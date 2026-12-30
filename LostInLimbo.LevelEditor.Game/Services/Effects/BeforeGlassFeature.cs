using System;
using Stride.Graphics;
using Stride.Rendering;

namespace LostInLimbo.LevelEditor.Services.Effects;

/// <summary>
/// Works on the image of the 3D view after everything opaque is drawn, and before anything transparent is, such as glass.
/// </summary>
/// <remarks>
/// It draws no objects. Stride calls every render feature right before it draws a stage, so this needs no change of the compositor
/// asset. Several run in the order in which they were added. See section 11 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// </remarks>
/// <param name="transparentStage">Stage that draws transparent things.</param>
public abstract class BeforeGlassFeature(RenderStage transparentStage) : RootRenderFeature
{
  /// <summary>Name under which Stride hands out the depth of everything opaque.</summary>
  private const string DepthGroup = "Depth";

  /// <summary>Stage that draws transparent things.</summary>
  private readonly RenderStage _transparentStage = transparentStage ?? throw new ArgumentNullException(nameof(transparentStage));

  /// <summary>Depth of the view that is being drawn.</summary>
  private Texture? _depth;

  /// <summary>Kind of objects this feature draws: none.</summary>
  public override Type SupportedRenderObjectType => typeof(NoObject);

  /// <inheritdoc />
  public override void BindPerViewShaderResource(string logicalGroupName, RenderView renderView, GraphicsResource resource)
  {
    if (logicalGroupName == DepthGroup) _depth = resource as Texture;
  }

  /// <inheritdoc />
  public override void Draw(RenderDrawContext context, RenderView renderView, RenderViewStage renderViewStage)
  {
    if (renderViewStage.Index != _transparentStage.Index || _depth is not { } depth || !IsNeeded(renderViewStage)) return;
    CommandList commands = context.CommandList;
    Texture image = commands.RenderTarget, target = commands.DepthStencilBuffer;
    using (context.PushRenderTargetsAndRestore()) Work(context, renderView, renderViewStage, image, depth);

    MakeReadyForGlass(commands, image, target);
  }

  /// <summary>
  /// Makes the image and its depth ready for drawing transparent things, as Stride left them for that.
  /// </summary>
  /// <param name="commands">Command list. Both have to be its render targets.</param>
  /// <param name="image">The image.</param>
  /// <param name="target">Its depth, as it is bound for drawing.</param>
  protected static void MakeReadyForGlass(CommandList commands, Texture image, Texture target)
  {
    commands.ResourceBarrierTransition(image, BarrierLayout.RenderTarget);
    commands.ResourceBarrierTransition(target, target.IsDepthStencilReadOnly ? BarrierLayout.DepthStencilRead : BarrierLayout.DepthStencilWrite);
  }

  /// <summary>
  /// Tells whether there is anything to do.
  /// </summary>
  /// <param name="stage">The stage with the transparent things in view.</param>
  /// <returns>False to skip this view.</returns>
  protected abstract bool IsNeeded(RenderViewStage stage);

  /// <summary>
  /// Does the work. Render targets may be changed; they are put back.
  /// </summary>
  /// <param name="context">Draw context.</param>
  /// <param name="view">The view.</param>
  /// <param name="stage">The stage with the transparent things in view, which aren't drawn yet.</param>
  /// <param name="image">Image of everything opaque: linear, not tone mapped. The glass is drawn over it.</param>
  /// <param name="depth">Its depth.</param>
  protected abstract void Work(RenderDrawContext context, RenderView view, RenderViewStage stage, Texture image, Texture depth);

  /// <summary>Kind of object that never exists.</summary>
  private sealed class NoObject : RenderObject;
}
