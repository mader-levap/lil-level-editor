namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Tells when the window has moved to another monitor, from the monitor index read each time the window moved.
/// Engine-free part of <see cref="WindowService.Update"/>.
/// </summary>
public sealed class MonitorChangeDetector
{
  /// <summary>Monitor index that means "on no monitor" (see <see cref="WindowSizeMath.FindScreenIndex"/>).</summary>
  private const int NoScreen = -1;

  /// <summary>Monitor the window was last on; <see cref="NoScreen"/> before the first reading.</summary>
  private int _lastScreenIndex = NoScreen;

  /// <summary>
  /// Takes a reading of the monitor the window is on.
  /// </summary>
  /// <param name="screenIndex">Index of the monitor containing the window's centre; -1 when on none.</param>
  /// <returns>
  /// True when the window is now on a different monitor than at the last reading. The first reading only records the
  /// monitor. A reading of no monitor is ignored (the window still counts as on its last monitor).
  /// </returns>
  public bool Update(int screenIndex)
  {
    if (screenIndex == NoScreen) return false;

    bool hadReading = _lastScreenIndex != NoScreen;
    bool changed = hadReading && screenIndex != _lastScreenIndex;
    _lastScreenIndex = screenIndex;
    return changed;
  }

  /// <summary>
  /// Forgets the last monitor: the next reading only records the monitor again. Used when tracking resumes, so a move
  /// made while it was off is not reported late.
  /// </summary>
  public void Reset()
  {
    _lastScreenIndex = NoScreen;
  }
}
