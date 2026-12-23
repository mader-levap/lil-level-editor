namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// How a requested camera framing is applied.
/// </summary>
public enum EnCameraFraming
{
  /// <summary>Always move the camera to the framed view (Start button, F5, map import).</summary>
  Always,
  /// <summary>Move only when the framed view is farther from the level than the camera is (loop generation).</summary>
  ZoomOutOnly,
}

/// <summary>
/// A camera framing asked for by a generation command.
/// </summary>
/// <param name="Mode">How to apply it.</param>
/// <param name="Version">Command version of the Start or import that asked for it (<c>ILevelGenService.CommandVersion</c>).</param>
public sealed record FramingRequest(EnCameraFraming Mode, long Version);

/// <summary>
/// What a draw does with a pending framing request.
/// </summary>
public enum EnFramingDecision
{
  /// <summary>Keep the request: the draw is not yet from its run.</summary>
  Wait,
  /// <summary>Frame now and drop the request: the draw shows the requesting run's world.</summary>
  Frame,
  /// <summary>Drop the request: a newer command (for example a Step) already replaced its run.</summary>
  Discard,
}

/// <summary>
/// Matches a framing request to the draw of the run that asked for it. Engine-free.
/// </summary>
public static class FramingRequestCheck
{
  /// <summary>
  /// Decides what a draw does with a pending request.
  /// </summary>
  /// <param name="request">Pending request; null when there is none.</param>
  /// <param name="drawnVersion">Command version the drawn world belongs to.</param>
  /// <returns>The decision.</returns>
  public static EnFramingDecision Decide(FramingRequest? request, long drawnVersion)
  {
    if (request == null || drawnVersion < request.Version) return EnFramingDecision.Wait;
    return drawnVersion == request.Version ? EnFramingDecision.Frame : EnFramingDecision.Discard;
  }
}
