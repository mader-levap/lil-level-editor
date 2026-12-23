using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Stride.Graphics;
using Stride.Rendering;
using Stride.Rendering.Compositing;

namespace LostInLimbo.LevelEditor.Extra.Screenshot;

/// <summary>
/// Scene renderer that draws nothing but copies, on request, what is drawn before it. Its place among the compositor's
/// renderers decides what is in the picture.
/// </summary>
/// <remarks>
/// Never waits for the graphics card: the frame is copied to a staging texture, which is read in a later frame once it is
/// ready. So taking a picture doesn't stop the frame loop. Game thread only.
/// </remarks>
public sealed class ScreenshotRenderer : SceneRendererBase
{
  /// <summary>
  /// A copy on its way from the graphics card.
  /// </summary>
  /// <param name="Staging">Texture the CPU can read.</param>
  /// <param name="Requests">Who waits for it.</param>
  private sealed record Copy(Texture Staging, List<TaskCompletionSource<FramePixels>> Requests);

  /// <summary>Requests for the next frame.</summary>
  private List<TaskCompletionSource<FramePixels>> _waiting = [];

  /// <summary>Copies not read yet.</summary>
  private readonly List<Copy> _copies = [];

  /// <summary>
  /// Asks for a copy of the next frame.
  /// </summary>
  /// <param name="cancellationToken">Gives up.</param>
  /// <returns>Task with the frame.</returns>
  public Task<FramePixels> CaptureAsync(CancellationToken cancellationToken)
  {
    var request = new TaskCompletionSource<FramePixels>(TaskCreationOptions.RunContinuationsAsynchronously);
    CancellationTokenRegistration registration = cancellationToken.Register(() => request.TrySetCanceled(cancellationToken));
    // Not awaited: only releases the registration.
    _ = request.Task.ContinueWith(_ => registration.Dispose(), TaskScheduler.Default);
    _waiting.Add(request);
    return request.Task;
  }

  /// <inheritdoc />
  protected override void DrawCore(RenderContext context, RenderDrawContext drawContext)
  {
    ReadCopies(drawContext.CommandList);

    _waiting.RemoveAll(request => request.Task.IsCompleted); // given up
    if (_waiting.Count == 0) return;

    List<TaskCompletionSource<FramePixels>> requests = _waiting;
    _waiting = [];
    try
    {
      Texture frame = drawContext.GraphicsDevice.Presenter.BackBuffer;
      Texture staging = frame.ToStaging();
      _copies.Add(new Copy(staging, requests));
      drawContext.CommandList.Copy(frame, staging);
    }
    catch (Exception exception)
    {
      // Whoever asked gets the failure; the editor goes on drawing.
      Fail(requests, exception);
    }
  }

  /// <summary>
  /// Reads the copies that are ready.
  /// </summary>
  /// <param name="commandList">Command list.</param>
  private void ReadCopies(CommandList commandList)
  {
    for (int index = _copies.Count - 1; index >= 0; index--)
    {
      Copy copy = _copies[index];
      try
      {
        if (!TryRead(copy.Staging, commandList, out FramePixels? pixels)) continue; // the graphics card is not done
        foreach (TaskCompletionSource<FramePixels> request in copy.Requests) request.TrySetResult(pixels!);
      }
      catch (Exception exception)
      {
        Fail(copy.Requests, exception);
      }
      _copies.RemoveAt(index);
      copy.Staging.Dispose();
    }
  }

  /// <summary>
  /// Reads a copy without waiting for it.
  /// </summary>
  /// <param name="staging">Texture.</param>
  /// <param name="commandList">Command list.</param>
  /// <param name="pixels">Frame; null when it is not ready.</param>
  /// <returns>Whether it was ready.</returns>
  /// <exception cref="NotSupportedException">The window uses a pixel format other than 8 bits per channel.</exception>
  private static bool TryRead(Texture staging, CommandList commandList, out FramePixels? pixels)
  {
    pixels = null;
    EnPixelOrder order = staging.Format switch
    {
      PixelFormat.R8G8B8A8_UNorm or PixelFormat.R8G8B8A8_UNorm_SRgb => EnPixelOrder.Rgba,
      PixelFormat.B8G8R8A8_UNorm or PixelFormat.B8G8R8A8_UNorm_SRgb => EnPixelOrder.Bgra,
      _ => throw new NotSupportedException($"No screenshot of pixel format {staging.Format}."),
    };

    MipMapDescription level = staging.GetMipMapDescription(0);
    var bytes = new byte[level.MipmapSize];
    if (!staging.GetData(commandList, staging, bytes, doNotWait: true)) return false;
    pixels = new FramePixels(staging.Width, staging.Height, level.RowStride, order, bytes);
    return true;
  }

  /// <summary>
  /// Tells requests that they get no picture.
  /// </summary>
  /// <param name="requests">Requests.</param>
  /// <param name="exception">Reason.</param>
  private static void Fail(List<TaskCompletionSource<FramePixels>> requests, Exception exception)
  {
    foreach (TaskCompletionSource<FramePixels> request in requests) request.TrySetException(exception);
  }

  /// <inheritdoc />
  protected override void Destroy()
  {
    var closed = new ObjectDisposedException(nameof(ScreenshotRenderer), "The editor is shutting down.");
    Fail(_waiting, closed);
    _waiting.Clear();
    foreach (Copy copy in _copies)
    {
      Fail(copy.Requests, closed);
      copy.Staging.Dispose();
    }
    _copies.Clear();
    base.Destroy();
  }
}
