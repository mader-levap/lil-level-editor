using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="BorderlessMonitorChoice"/>.
/// </summary>
public sealed class BorderlessMonitorChoiceTests
{
  /// <summary>4K monitor the window covers.</summary>
  private static readonly MonitorArea Main = new(11, new ScreenRect(0, 0, 3840, 2160));

  /// <summary>1440p monitor to the right of <see cref="Main"/>.</summary>
  private static readonly MonitorArea Side = new(22, new ScreenRect(3840, 0, 2560, 1440));

  /// <summary>Nothing changed: the covered monitor stays.</summary>
  [Fact]
  public void Choose_NothingChanged_CoveredMonitor()
  {
    // Act
    MonitorArea chosen = BorderlessMonitorChoice.Choose(Main, Main, Main);

    // Assert: The covered monitor.
    Assert.Equal(Main, chosen);
  }

  /// <summary>
  /// The covered monitor got a lower resolution, and the old window now overlaps the neighbor most: the window still
  /// follows its own monitor.
  /// </summary>
  [Fact]
  public void Choose_CoveredMonitorShrank_StaysOnIt()
  {
    // Arrange: Main shrinks to 1080p, the side monitor moves next to it.
    MonitorArea shrunk = Main with { Bounds = new ScreenRect(0, 0, 1920, 1080) };
    MonitorArea neighbour = Side with { Bounds = new ScreenRect(1920, 0, 2560, 1440) };

    // Act: Windows says that the window is on the neighbor.
    MonitorArea chosen = BorderlessMonitorChoice.Choose(Main, shrunk, neighbour);

    // Assert: The shrunk monitor.
    Assert.Equal(shrunk, chosen);
  }

  /// <summary>The covered monitor has another place on the desktop: the window follows it.</summary>
  [Fact]
  public void Choose_CoveredMonitorMoved_NewPlace()
  {
    // Arrange: The main monitor got smaller, so the side monitor moved left, to its new right edge.
    MonitorArea moved = Side with { Bounds = new ScreenRect(1920, 0, 2560, 1440) };

    // Act
    MonitorArea chosen = BorderlessMonitorChoice.Choose(Side, moved, moved);

    // Assert: The side monitor at its new place.
    Assert.Equal(moved, chosen);
  }

  /// <summary>The covered monitor got a new handle but is otherwise the same: the new handle is taken over.</summary>
  [Fact]
  public void Choose_NewHandle_TakenOver()
  {
    // Arrange
    MonitorArea renewed = Main with { Handle = 33 };

    // Act
    MonitorArea chosen = BorderlessMonitorChoice.Choose(Main, renewed, renewed);

    // Assert: The monitor with the new handle.
    Assert.Equal(renewed, chosen);
  }

  /// <summary>The covered monitor is gone: the window covers the one Windows moved it to.</summary>
  [Fact]
  public void Choose_CoveredMonitorGone_CurrentMonitor()
  {
    // Act
    MonitorArea chosen = BorderlessMonitorChoice.Choose(Side, null, Main);

    // Assert: The monitor the window is on now.
    Assert.Equal(Main, chosen);
  }

  /// <summary>The window was moved to another monitor (Win+Shift+arrow): it covers that one.</summary>
  [Fact]
  public void Choose_WindowMoved_CurrentMonitor()
  {
    // Act
    MonitorArea chosen = BorderlessMonitorChoice.Choose(Main, Main, Side);

    // Assert: The monitor the window was moved to.
    Assert.Equal(Side, chosen);
  }
}
