using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Screenshot;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Shows what the editor draws, as a PNG picture. It only looks, so it works also with an open menu and during a machinima.
/// </summary>
public sealed class InspectScreenshot : IInspectArea
{
  /// <summary>Route that answers with a picture.</summary>
  public const string ScreenshotRoute = "screenshot";

  /// <summary>Largest width when <c>maxWidth</c> is not given: text stays readable, and the picture small enough to send.</summary>
  public const int DefaultMaxWidth = 1600;

  /// <summary>Smallest value of <c>maxWidth</c>.</summary>
  public const int SmallestMaxWidth = 100;

  /// <summary>Largest value of <c>maxWidth</c> (8K).</summary>
  public const int LargestMaxWidth = 7680;

  /// <summary>Longest wait for a frame; long enough for the 15 fps of a window without focus and for a heavy level.</summary>
  private static readonly TimeSpan DefaultFrameTimeout = TimeSpan.FromSeconds(5);

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(ScreenshotRoute,
      "The next frame the editor draws, as a PNG picture. 'ui=false' leaves the UI out, with it the labels in the level. " +
      $"A wider picture is made smaller to 'maxWidth' ({SmallestMaxWidth} to {LargestMaxWidth}, default {DefaultMaxWidth}).",
      "ui", "maxWidth"),
  ];

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>Longest wait for a frame.</summary>
  private readonly TimeSpan _frameTimeout;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <param name="frameTimeout">Longest wait for a frame; null for the usual one.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public InspectScreenshot(InspectGate gate, InspectHost host, TimeSpan? frameTimeout = null)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
    _frameTimeout = frameTimeout ?? DefaultFrameTimeout;
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    bool withUi = request.Bool("ui", true);
    int maxWidth = request.Int("maxWidth", DefaultMaxWidth);
    if (maxWidth is < SmallestMaxWidth or > LargestMaxWidth)
      throw new InspectException($"Parameter 'maxWidth' must be between {SmallestMaxWidth} and {LargestMaxWidth}.");

    using var givingUp = CancellationTokenSource.CreateLinkedTokenSource(stopping);
    try
    {
      Task<FramePixels> capture = await _gate.RunAsync(route.BlockedBy, () =>
      {
        IScreenshotSource source = InspectGate.Require(_host.FindScreenshots());
        if (source.IsMinimized)
          throw new InspectException($"The editor's window is minimized, so nothing is drawn. '{InspectApp.RestoreRoute}' restores it.", InspectResponse.Conflict);
        givingUp.CancelAfter(_frameTimeout);
        return source.CaptureAsync(withUi, givingUp.Token);
      }).ConfigureAwait(false);
      FramePixels frame = await capture.ConfigureAwait(false);
      return new InspectPicture(ScreenshotPng.Encode(frame, maxWidth));
    }
    catch (OperationCanceledException) when (!stopping.IsCancellationRequested)
    {
      throw new InspectException("The editor drew nothing in time. Is its window visible?", InspectResponse.Unavailable);
    }
  }
}
