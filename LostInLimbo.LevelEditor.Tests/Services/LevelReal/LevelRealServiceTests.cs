using LostInLimbo.LevelEditor.Services.LevelReal;
using Stride.Core;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal;

/// <summary>
/// Headless tests for the engine-free state of <see cref="LevelRealService"/>. Nothing here touches
/// the scene or the graphics device, which the service only resolves on first use.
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
}
