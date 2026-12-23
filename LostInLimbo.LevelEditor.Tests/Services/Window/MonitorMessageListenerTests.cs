using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="MonitorMessageListener"/>: only the choice of messages; no window is created.
/// </summary>
public sealed class MonitorMessageListenerTests
{
  /// <summary>Messages about the window's place, the monitors, the display scale and the taskbar count; others do not.</summary>
  /// <param name="message">Message number.</param>
  /// <param name="wParam">First parameter of the message.</param>
  /// <param name="expected">Whether the monitor must be read again.</param>
  [Theory]
  [InlineData(MonitorMessageListener.WindowPositionChanged, 0, true)]
  [InlineData(MonitorMessageListener.DisplayChange, 32, true)] // wParam: bits per pixel
  [InlineData(MonitorMessageListener.DpiChanged, 0x00900090, true)] // wParam: 144 DPI in both directions
  [InlineData(MonitorMessageListener.SettingChange, MonitorMessageListener.SetWorkArea, true)]
  [InlineData(MonitorMessageListener.SettingChange, 0, false)] // another setting, for example a color theme
  [InlineData(0x0200, 0, false)] // WM_MOUSEMOVE
  [InlineData(0x000F, 0, false)] // WM_PAINT
  public void IsMonitorMessage_KnownMessages_Expected(int message, int wParam, bool expected)
  {
    // Act
    bool isMonitorMessage = MonitorMessageListener.IsMonitorMessage(message, wParam);

    // Assert: Only messages that can change the monitor count.
    Assert.Equal(expected, isMonitorMessage);
  }
}
