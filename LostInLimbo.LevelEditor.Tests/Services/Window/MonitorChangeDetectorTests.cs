using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="MonitorChangeDetector"/>.
/// </summary>
public sealed class MonitorChangeDetectorTests
{
  /// <summary>4K monitor at 150 % display scale with a 60 px taskbar.</summary>
  private static readonly MonitorState Main = new(new MonitorArea(11, new ScreenRect(0, 0, 3840, 2160)), new ScreenRect(0, 0, 3840, 2100), 144);

  /// <summary>1440p monitor to the right of <see cref="Main"/>, at 100 %.</summary>
  private static readonly MonitorState Side = new(new MonitorArea(22, new ScreenRect(3840, 0, 2560, 1440)), new ScreenRect(3840, 0, 2560, 1440), 96);

  /// <summary>Readings that differ from <see cref="Main"/>, with a name for the test list.</summary>
  public static TheoryData<string, MonitorState> OtherReadings => new()
  {
    { "other monitor", Side },
    { "other resolution", Main with { Area = Main.Area with { Bounds = new ScreenRect(0, 0, 1920, 1080) } } },
    { "other place on the desktop", Main with { Area = Main.Area with { Bounds = new ScreenRect(-3840, 0, 3840, 2160) } } },
    { "taskbar moved", Main with { WorkArea = new ScreenRect(0, 60, 3840, 2100) } },
    { "other display scale", Main with { Dpi = 192 } },
  };

  /// <summary>The first reading only records the monitor.</summary>
  [Fact]
  public void Update_FirstReading_NoChange()
  {
    // Arrange: New detector.
    var detector = new MonitorChangeDetector();

    // Act: First reading.
    bool changed = detector.Update(Main);

    // Assert: Recorded, no change.
    Assert.False(changed);
    Assert.Equal(Main, detector.Current);
  }

  /// <summary>The same monitor without any difference is no change.</summary>
  [Fact]
  public void Update_SameMonitor_NoChange()
  {
    // Arrange: On the main monitor.
    var detector = new MonitorChangeDetector();
    detector.Update(Main);

    // Act: An equal reading.
    bool changed = detector.Update(Main with { });

    // Assert: No change.
    Assert.False(changed);
  }

  /// <summary>
  /// Another monitor is a change, and so is the same monitor with another resolution, place, work area or display scale
  /// (BUG-06: only the move to another monitor was noticed).
  /// </summary>
  /// <param name="name">Name of the case.</param>
  /// <param name="reading">New reading.</param>
  [Theory]
  [MemberData(nameof(OtherReadings))]
  public void Update_DifferentReading_ChangeOnce(string name, MonitorState reading)
  {
    // Arrange: On the main monitor.
    var detector = new MonitorChangeDetector();
    detector.Update(Main);

    // Act: The new reading, twice.
    bool changed = detector.Update(reading);
    bool changedAgain = detector.Update(reading);

    // Assert: Reported once, and recorded.
    Assert.True(changed, name);
    Assert.False(changedAgain, name);
    Assert.Equal(reading, detector.Current);
  }

  /// <summary>A failed reading is ignored; reading the same monitor afterwards is then no change.</summary>
  [Fact]
  public void Update_FailedReadingThenSame_NoChange()
  {
    // Arrange: On the side monitor.
    var detector = new MonitorChangeDetector();
    detector.Update(Side);

    // Act: No answer, then the side monitor again.
    bool failed = detector.Update(null);
    bool back = detector.Update(Side);

    // Assert: Neither is a change, and the monitor was not forgotten.
    Assert.False(failed);
    Assert.False(back);
    Assert.Equal(Side, detector.Current);
  }
}
