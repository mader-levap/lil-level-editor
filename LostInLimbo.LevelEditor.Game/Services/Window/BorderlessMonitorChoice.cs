namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Decides which monitor area a borderless window should cover. Engine-free part of <see cref="WindowService.Update"/>.
/// </summary>
/// <remarks>
/// The monitor the window is on is not enough: when a monitor gets a lower resolution, the window that covered it can overlap
/// the neighbouring monitor more than its own, and would jump there.
/// </remarks>
public static class BorderlessMonitorChoice
{
  /// <summary>
  /// Chooses the area to cover.
  /// </summary>
  /// <param name="covered">Monitor and area the window was made to cover.</param>
  /// <param name="coveredNow">The same monitor as it is now; null when it is gone.</param>
  /// <param name="current">Monitor the window is on now.</param>
  /// <returns>
  /// The covered monitor's new area when it changed; otherwise the monitor the window is on, which differs from the covered
  /// one after the window was moved (Win+Shift+arrow) or its monitor was disconnected.
  /// </returns>
  public static MonitorArea Choose(MonitorArea covered, MonitorArea? coveredNow, MonitorArea current) =>
    coveredNow is { } now && now != covered ? now : current;
}
