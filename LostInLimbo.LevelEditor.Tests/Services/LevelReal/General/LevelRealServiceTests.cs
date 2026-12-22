using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;
using Stride.Core;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.General;

/// <summary>
/// Headless tests for the engine-free state of <see cref="LevelRealService"/>. Nothing here touches
/// the scene or the graphics device, which the service only resolves on first use: generation is faked and never
/// publishes a world, so nothing is drawn.
/// </summary>
public sealed class LevelRealServiceTests
{
  /// <summary>
  /// Verifies that the debug overlay is hidden when the service is created.
  /// </summary>
  [Fact]
  public void DebugOverlayVisible_NewService_IsFalse()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: The overlay starts hidden.
    Assert.False(service.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that the debug overlay flag keeps the value it was last set to.
  /// </summary>
  [Fact]
  public void DebugOverlayVisible_Set_KeepsValue()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act: Show the overlay.
    service.DebugOverlayVisible = true;

    // Assert: The overlay is shown.
    Assert.True(service.DebugOverlayVisible);

    // Act: Hide it again.
    service.DebugOverlayVisible = false;

    // Assert: The overlay is hidden.
    Assert.False(service.DebugOverlayVisible);
  }

  /// <summary>
  /// Verifies that every debug overlay part is shown when the service is created.
  /// </summary>
  [Fact]
  public void DebugOverlayParts_NewService_AllShown()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: Every part shown.
    Assert.Equal(DebugOverlayParts.All, service.DebugOverlayParts);
  }

  /// <summary>
  /// Verifies that the debug overlay parts keep the value they were last set to, also before anything was built.
  /// </summary>
  [Fact]
  public void DebugOverlayParts_Set_KeepsValue()
  {
    // Arrange: A service with an empty registry (no engine systems), and parts with areas hidden.
    using var service = new LevelRealService(new ServiceRegistry());
    var parts = new DebugOverlayParts { Areas = false };

    // Act: Set the parts.
    service.DebugOverlayParts = parts;

    // Assert: The parts are kept.
    Assert.Equal(parts, service.DebugOverlayParts);
  }

  /// <summary>
  /// Verifies that null debug overlay parts are refused.
  /// </summary>
  [Fact]
  public void DebugOverlayParts_SetNull_Throws()
  {
    // Arrange: A service with an empty registry (no engine systems).
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert: Null is refused (null! on purpose: the guard is what is tested).
    Assert.Throws<ArgumentNullException>(() => service.DebugOverlayParts = null!);
  }

  /// <summary>
  /// Creates a service whose registry holds only a fake generation service.
  /// </summary>
  /// <param name="levelGen">The fake generation service.</param>
  /// <returns>The service.</returns>
  private static LevelRealService ServiceWith(FakeLevelGenService levelGen)
  {
    var registry = new ServiceRegistry();
    registry.AddService<ILevelGenService>(levelGen);
    return new LevelRealService(registry);
  }

  /// <summary>
  /// Clearing a service that never drew anything is safe and leaves no labels.
  /// </summary>
  [Fact]
  public void Clear_NewService_NoLabelsNoThrow()
  {
    // Arrange
    using var service = new LevelRealService(new ServiceRegistry());

    // Act
    service.Clear();
    service.Clear();

    // Assert: Still empty; the labels did not change, so their version did not move.
    Assert.Empty(service.OverlayLabels);
    Assert.Equal(0, service.OverlayLabelsVersion);
  }

  /// <summary>
  /// The service is not in sync before its first Sync, is after it, and falls out of sync when generation moves on.
  /// </summary>
  [Fact]
  public void IsInSync_FollowsGenerationState()
  {
    // Arrange: Generation with nothing published.
    var levelGen = new FakeLevelGenService();
    using var service = ServiceWith(levelGen);

    // Assert: Nothing handled yet.
    Assert.False(service.IsInSync);

    // Act + Assert: Sync handles the state (no world: the level is cleared).
    service.Sync();
    Assert.True(service.IsInSync);

    // Act + Assert: A new command, a new result or new run inputs each make it stale until the next Sync.
    levelGen.CommandVersion++;
    Assert.False(service.IsInSync);
    service.Sync();
    Assert.True(service.IsInSync);

    levelGen.SetResult(EnGenResult.Paused);
    Assert.False(service.IsInSync);
    service.Sync();
    Assert.True(service.IsInSync);

    levelGen.CurrentRunInputs = new LevelGenRunInputs(PropMain.Default, CnfLevelGeneration.Default);
    Assert.False(service.IsInSync);
    service.Sync();
    Assert.True(service.IsInSync);
  }

  /// <summary>
  /// Without a registered generation service, the members that need it say so.
  /// </summary>
  [Fact]
  public void GenerationMembers_NoGenerationService_Throw()
  {
    // Arrange
    using var service = new LevelRealService(new ServiceRegistry());

    // Act + Assert
    Assert.Throws<InvalidOperationException>(() => service.Sync());
    Assert.Throws<InvalidOperationException>(() => service.RequestFraming(EnCameraFraming.Always));
  }

  /// <summary>
  /// A disposed service refuses to sync; disposing twice is safe.
  /// </summary>
  [Fact]
  public void Sync_AfterDispose_Throws()
  {
    // Arrange
    var service = ServiceWith(new FakeLevelGenService());

    // Act
    service.Dispose();
    service.Dispose();

    // Assert
    Assert.Throws<ObjectDisposedException>(() => service.Sync());
  }
}
