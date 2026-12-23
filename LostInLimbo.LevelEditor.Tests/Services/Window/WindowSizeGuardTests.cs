using LostInLimbo.LevelEditor.Services.Window;

namespace LostInLimbo.LevelEditor.Tests.Services.Window;

/// <summary>
/// Headless tests for <see cref="WindowSizeGuard"/>.
/// </summary>
public sealed class WindowSizeGuardTests
{
  /// <summary>Size chosen in the Graphics options.</summary>
  private static readonly WindowSize Wanted = new(1680, 1050);

  /// <summary>Window and back buffer at the wanted size: nothing to do.</summary>
  [Fact]
  public void Decide_AllMatch_None()
  {
    // Arrange: New guard.
    var guard = new WindowSizeGuard();

    // Act: Everything at the wanted size.
    EnWindowSizeAction action = guard.Decide(Wanted, Wanted, Wanted, Wanted);

    // Assert: Nothing to do.
    Assert.Equal(EnWindowSizeAction.None, action);
  }

  /// <summary>Windows resized the window after a DPI change: restore the wanted size.</summary>
  [Fact]
  public void Decide_ClientResizedByWindows_RestoreSize()
  {
    // Arrange: New guard.
    var guard = new WindowSizeGuard();

    // Act: Client and back buffer at the DPI-scaled size (seen in the app: 1680×1050 → 1113×681).
    EnWindowSizeAction action = guard.Decide(new WindowSize(1113, 681), new WindowSize(1113, 681), new WindowSize(1113, 681), Wanted);

    // Assert: Restore.
    Assert.Equal(EnWindowSizeAction.RestoreSize, action);
  }

  /// <summary>
  /// WinForms reports the wanted size, but the real window is smaller (seen in the app: 1674×1033); the window must be
  /// resized through Windows.
  /// </summary>
  [Fact]
  public void Decide_ReportedSizeStale_RestoreSize()
  {
    // Arrange: New guard.
    var guard = new WindowSizeGuard();

    // Act: Real client smaller than reported; back buffer at the reported size.
    EnWindowSizeAction action = guard.Decide(new WindowSize(1674, 1033), Wanted, Wanted, Wanted);

    // Assert: Restore.
    Assert.Equal(EnWindowSizeAction.RestoreSize, action);
  }

  /// <summary>Real size right but WinForms reports another one: restore (refreshes the reported size).</summary>
  [Fact]
  public void Decide_RealRightReportedWrong_RestoreSize()
  {
    // Arrange: New guard.
    var guard = new WindowSizeGuard();

    // Act: Real client at the wanted size, reported stale.
    EnWindowSizeAction action = guard.Decide(Wanted, new WindowSize(1674, 1033), Wanted, Wanted);

    // Assert: Restore.
    Assert.Equal(EnWindowSizeAction.RestoreSize, action);
  }

  /// <summary>Window right but the back buffer kept another size: resync the back buffer.</summary>
  [Fact]
  public void Decide_BackBufferStale_ResyncBackBuffer()
  {
    // Arrange: New guard.
    var guard = new WindowSizeGuard();

    // Act: Back buffer left at the earlier size.
    EnWindowSizeAction action = guard.Decide(Wanted, Wanted, new WindowSize(1113, 681), Wanted);

    // Assert: Resync.
    Assert.Equal(EnWindowSizeAction.ResyncBackBuffer, action);
  }

  /// <summary>A state that the action did not cure is not retried every frame.</summary>
  [Fact]
  public void Decide_SameBadStateAgain_None()
  {
    // Arrange: Restore asked once for a size Windows refuses.
    var guard = new WindowSizeGuard();
    var refused = new WindowSize(1600, 1000);
    guard.Decide(refused, refused, refused, Wanted);

    // Act: Same state next frame.
    EnWindowSizeAction action = guard.Decide(refused, refused, refused, Wanted);

    // Assert: Not retried.
    Assert.Equal(EnWindowSizeAction.None, action);
  }

  /// <summary>
  /// Another wanted size (the monitor got another resolution) is acted on, although the last attempt failed and the window
  /// is still the same.
  /// </summary>
  [Fact]
  public void Decide_SameBadStateOtherWanted_ActsAgain()
  {
    // Arrange: Restore asked once for a size Windows refuses.
    var guard = new WindowSizeGuard();
    var refused = new WindowSize(1600, 1000);
    guard.Decide(refused, refused, refused, Wanted);

    // Act: The same window, but another wanted size.
    EnWindowSizeAction action = guard.Decide(refused, refused, refused, new WindowSize(1280, 720));

    // Assert: Restore.
    Assert.Equal(EnWindowSizeAction.RestoreSize, action);
  }

  /// <summary>After things were fine again, the same bad state is acted on again.</summary>
  [Fact]
  public void Decide_BadStateAfterFine_ActsAgain()
  {
    // Arrange: Bad state handled, then everything fine.
    var guard = new WindowSizeGuard();
    var scaled = new WindowSize(1113, 681);
    guard.Decide(scaled, scaled, scaled, Wanted);
    guard.Decide(Wanted, Wanted, Wanted, Wanted);

    // Act: The same bad state again (moved to the other monitor a second time).
    EnWindowSizeAction action = guard.Decide(scaled, scaled, scaled, Wanted);

    // Assert: Restore again.
    Assert.Equal(EnWindowSizeAction.RestoreSize, action);
  }
}
