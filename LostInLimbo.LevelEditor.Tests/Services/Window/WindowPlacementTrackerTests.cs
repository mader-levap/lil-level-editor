using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="WindowPlacementTracker"/>.
/// </summary>
public sealed class WindowPlacementTrackerTests
{
  /// <summary>Placement saved by the last session.</summary>
  private static readonly DatWindowPlacement Saved = new() { X = 300, Y = 200 };

  /// <summary>Before any reading, the saved placement is reported.</summary>
  [Fact]
  public void Last_NoReading_IsInitial()
  {
    // Arrange: New tracker.
    var tracker = new WindowPlacementTracker(Saved);

    // Assert: Initial placement.
    Assert.Equal(Saved, tracker.Last);
  }

  /// <summary>A normal reading becomes the placement.</summary>
  [Fact]
  public void Capture_Normal_Updates()
  {
    // Arrange: New tracker.
    var tracker = new WindowPlacementTracker(Saved);

    // Act: Read (500, 400).
    DatWindowPlacement result = tracker.Capture(isMinimized: false, 500, 400);

    // Assert: New position.
    Assert.Equal(new DatWindowPlacement { X = 500, Y = 400 }, result);
    Assert.Equal(result, tracker.Last);
  }

  /// <summary>
  /// The bug: on exit the window is already destroyed and reads (0, 0); after it closed, that reading must not replace
  /// the position captured while it was open.
  /// </summary>
  [Fact]
  public void Capture_AfterClosed_KeepsPositionFromBeforeClosing()
  {
    // Arrange: Position read while open, then the window closes.
    var tracker = new WindowPlacementTracker(Saved);
    tracker.Capture(isMinimized: false, 500, 400);
    tracker.MarkClosed();

    // Act: Read the destroyed window's (0, 0).
    DatWindowPlacement result = tracker.Capture(isMinimized: false, 0, 0);

    // Assert: Position from before closing.
    Assert.Equal(new DatWindowPlacement { X = 500, Y = 400 }, result);
  }

  /// <summary>A minimized window's far off-screen position is ignored.</summary>
  [Fact]
  public void Capture_Minimized_KeepsLast()
  {
    // Arrange: New tracker.
    var tracker = new WindowPlacementTracker(Saved);

    // Act: Read the minimized position.
    DatWindowPlacement result = tracker.Capture(isMinimized: true, -32000, -32000);

    // Assert: Saved placement kept.
    Assert.Equal(Saved, result);
  }
}
