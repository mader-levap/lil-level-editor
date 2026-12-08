using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="MonitorChangeDetector"/>.
/// </summary>
public sealed class MonitorChangeDetectorTests
{
  /// <summary>The first reading only records the monitor.</summary>
  [Fact]
  public void Update_FirstReading_NoChange()
  {
    // Arrange: New detector.
    var detector = new MonitorChangeDetector();

    // Act: First reading.
    bool changed = detector.Update(1);

    // Assert: No change.
    Assert.False(changed);
  }

  /// <summary>Staying on the same monitor is no change.</summary>
  [Fact]
  public void Update_SameMonitor_NoChange()
  {
    // Arrange: On monitor 0.
    var detector = new MonitorChangeDetector();
    detector.Update(0);

    // Act: Still monitor 0.
    bool changed = detector.Update(0);

    // Assert: No change.
    Assert.False(changed);
  }

  /// <summary>Moving to another monitor is a change.</summary>
  [Fact]
  public void Update_OtherMonitor_Change()
  {
    // Arrange: On monitor 0.
    var detector = new MonitorChangeDetector();
    detector.Update(0);

    // Act: Now monitor 1.
    bool changed = detector.Update(1);

    // Assert: Change.
    Assert.True(changed);
  }

  /// <summary>After a reset, the next reading only records the monitor, even when it differs.</summary>
  [Fact]
  public void Update_AfterReset_NoChange()
  {
    // Arrange: On monitor 0, then reset.
    var detector = new MonitorChangeDetector();
    detector.Update(0);
    detector.Reset();

    // Act: Now monitor 1.
    bool changed = detector.Update(1);

    // Assert: Recorded, not reported.
    Assert.False(changed);
  }

  /// <summary>A reading of no monitor is ignored; coming back to the same monitor is then no change.</summary>
  [Fact]
  public void Update_NoMonitorThenSame_NoChange()
  {
    // Arrange: On monitor 1.
    var detector = new MonitorChangeDetector();
    detector.Update(1);

    // Act: Off all monitors, then back on monitor 1.
    bool offScreen = detector.Update(-1);
    bool back = detector.Update(1);

    // Assert: Neither is a change.
    Assert.False(offScreen);
    Assert.False(back);
  }
}
