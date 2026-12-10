using LostInLimbo.LevelEditor.Extra.Inspect;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="InspectSnapshotPump"/>: requests wait for the game thread's pump and share one snapshot.
/// </summary>
public sealed class InspectSnapshotPumpTests
{
  /// <summary>
  /// Creates a snapshot without a world.
  /// </summary>
  /// <param name="commandVersion">Command version, to tell snapshots apart.</param>
  /// <returns>Snapshot.</returns>
  private static InspectSnapshot Snapshot(long commandVersion) => new(GenerationStatus.Default, null, null, commandVersion);

  [Fact]
  public async Task Pump_AnswersAllWaitingRequestsWithOneSnapshot()
  {
    // Arrange: Two waiting requests.
    var pump = new InspectSnapshotPump();
    Task<InspectSnapshot> first = pump.Request();
    Task<InspectSnapshot> second = pump.Request();
    int taken = 0;

    // Act: One pump.
    Assert.False(first.IsCompleted);
    pump.Pump(() => Snapshot(++taken));

    // Assert: One snapshot taken, both requests got it.
    Assert.Equal(1, taken);
    Assert.Same(await first, await second);
  }

  [Fact]
  public void Pump_WithoutRequests_TakesNoSnapshot()
  {
    // Arrange: Nothing waits.
    var pump = new InspectSnapshotPump();
    bool taken = false;

    // Act: Pump.
    pump.Pump(() => { taken = true; return Snapshot(0); });

    // Assert: No snapshot taken (the pump is free when idle).
    Assert.False(taken);
  }

  [Fact]
  public async Task Pump_SnapshotFailure_FaultsWaitingRequests()
  {
    // Arrange: A waiting request.
    var pump = new InspectSnapshotPump();
    Task<InspectSnapshot> request = pump.Request();

    // Act: The snapshot throws.
    pump.Pump(() => throw new InvalidOperationException("boom"));

    // Assert: The request reports the failure; the pump itself does not throw.
    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => request);
    Assert.Equal("boom", exception.Message);
  }

  [Fact]
  public async Task Close_FailsWaitingAndLaterRequests()
  {
    // Arrange: A waiting request.
    var pump = new InspectSnapshotPump();
    Task<InspectSnapshot> waiting = pump.Request();

    // Act: Close, then ask again.
    pump.Close();
    Task<InspectSnapshot> later = pump.Request();

    // Assert: Both fail at once instead of waiting forever.
    await Assert.ThrowsAsync<ObjectDisposedException>(() => waiting);
    await Assert.ThrowsAsync<ObjectDisposedException>(() => later);
  }
}
