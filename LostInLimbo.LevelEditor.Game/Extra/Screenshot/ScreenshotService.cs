using System;
using System.Threading;
using System.Threading.Tasks;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Extra.Screenshot;

/// <summary>
/// Takes pictures of the editor with and without its UI, using one <see cref="ScreenshotRenderer"/> before the UI's
/// renderer and one after it. Nothing is hidden for a picture without UI, so the user sees no flicker.
/// </summary>
public sealed class ScreenshotService : IScreenshotSource, IDisposable
{
  /// <summary>Tells whether the window is minimized.</summary>
  private readonly Func<bool> _isMinimized;

  /// <summary>Copies the frame before the UI is drawn.</summary>
  private readonly ScreenshotRenderer _beforeUi = new();

  /// <summary>Copies the finished frame.</summary>
  private readonly ScreenshotRenderer _afterUi = new();

  /// <summary>
  /// Creates the service. It takes pictures once its renderers are added.
  /// </summary>
  /// <param name="isMinimized">Tells whether the window is minimized.</param>
  /// <exception cref="ArgumentNullException"><paramref name="isMinimized"/> is null.</exception>
  public ScreenshotService(Func<bool> isMinimized)
  {
    _isMinimized = isMinimized ?? throw new ArgumentNullException(nameof(isMinimized));
  }

  /// <inheritdoc />
  public bool IsMinimized => _isMinimized();

  /// <summary>
  /// Adds the renderer for pictures without UI. Call before the UI adds its own renderer.
  /// </summary>
  /// <param name="compositor">Compositor that already draws the 3D view.</param>
  public void AddBeforeUi(GraphicsCompositor compositor) => Append(compositor, _beforeUi);

  /// <summary>
  /// Adds the renderer for pictures with UI. Call after the UI added its own renderer.
  /// </summary>
  /// <param name="compositor">Compositor.</param>
  public void AddAfterUi(GraphicsCompositor compositor) => Append(compositor, _afterUi);

  /// <inheritdoc />
  public Task<FramePixels> CaptureAsync(bool withUi, CancellationToken cancellationToken) =>
    (withUi ? _afterUi : _beforeUi).CaptureAsync(cancellationToken);

  /// <summary>
  /// Adds a renderer after whatever the compositor already draws.
  /// </summary>
  /// <param name="compositor">Compositor.</param>
  /// <param name="renderer">Renderer.</param>
  /// <exception cref="ArgumentNullException"><paramref name="compositor"/> is null.</exception>
  private static void Append(GraphicsCompositor compositor, ISceneRenderer renderer)
  {
    ArgumentNullException.ThrowIfNull(compositor);
    if (compositor.Game is not SceneRendererCollection list)
    {
      list = [];
      if (compositor.Game != null) list.Add(compositor.Game);
      compositor.Game = list;
    }
    list.Add(renderer);
  }

  /// <inheritdoc />
  public void Dispose()
  {
    _beforeUi.Dispose();
    _afterUi.Dispose();
  }
}
