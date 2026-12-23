using LostInLimbo.LevelEditor.Extra.Inspect;

namespace LostInLimbo.LevelEditor.Tests.Extra.Inspect;

/// <summary>
/// Tests for <see cref="GameThreadQueue"/>: work waits for the game thread's pump and is done once or not at all.
/// </summary>
public sealed class GameThreadQueueTests
{
  /// <summary>Timeout that is never reached in a passing test.</summary>
  private static readonly TimeSpan Long = TimeSpan.FromSeconds(30);

  /// <summary>Queue under test.</summary>
  private readonly GameThreadQueue _queue = new();

  /// <summary>
  /// All waiting work is done in one pump, in the order it came, on the thread that pumps.
  /// </summary>
  [Fact]
  public async Task Pump_DoesWaitingWorkInOrderOnItsThread()
  {
    // Arrange: Two pieces of work.
    var order = new List<int>();
    var threads = new List<int>();
    Task<string> first = _queue.Run(() => { order.Add(1); threads.Add(Environment.CurrentManagedThreadId); return "a"; }, Long);
    Task<string> second = _queue.Run(() => { order.Add(2); threads.Add(Environment.CurrentManagedThreadId); return "b"; }, Long);
    Assert.Empty(order);

    // Act
    int thread = Environment.CurrentManagedThreadId;
    _queue.Pump();

    // Assert: Both done here, in order, with their own results.
    Assert.Equal([1, 2], order);
    Assert.All(threads, used => Assert.Equal(thread, used));
    Assert.Equal("a", await first);
    Assert.Equal("b", await second);
  }

  /// <summary>
  /// Work handed in by other work waits for the next pump.
  /// </summary>
  [Fact]
  public async Task Pump_WorkHandedInMeanwhile_WaitsForNextPump()
  {
    // Arrange: Work that hands in more work.
    Task<int>? inner = null;
    Task<bool> outer = _queue.Run(() => { inner = _queue.Run(() => 5, Long); return true; }, Long);

    // Act + Assert: One pump does the first only, so a frame cannot be kept busy forever.
    _queue.Pump();
    Assert.True(await outer);
    Assert.False(inner!.IsCompleted);

    // Act + Assert: The next pump does the rest.
    _queue.Pump();
    Assert.Equal(5, await inner);
  }

  /// <summary>
  /// A failure reaches its own caller only: neither the pump nor other work notices.
  /// </summary>
  [Fact]
  public async Task Pump_WorkThrows_CallerGetsItAndOthersGoOn()
  {
    // Arrange: Failing work before good work.
    Task<int> failing = _queue.Run<int>(() => throw new InvalidOperationException("boom"), Long);
    Task<int> good = _queue.Run(() => 1, Long);

    // Act: The pump itself does not throw.
    _queue.Pump();

    // Assert: The first caller gets the exception, the second its result.
    var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => failing);
    Assert.Equal("boom", exception.Message);
    Assert.Equal(1, await good);
  }

  /// <summary>
  /// Work whose caller has given up waiting is not done anymore.
  /// </summary>
  [Fact]
  public async Task Run_Timeout_WorkIsNeverDone()
  {
    // Arrange: Nobody pumps in time.
    bool done = false;
    await Assert.ThrowsAsync<TimeoutException>(() => _queue.Run(() => done = true, TimeSpan.FromMilliseconds(20)));

    // Act: The game thread comes back later.
    _queue.Pump();

    // Assert: A command its sender gave up on is not carried out.
    Assert.False(done);
  }

  /// <summary>
  /// A <see cref="TimeoutException"/> thrown by the work itself is not mistaken for one of the queue.
  /// </summary>
  [Fact]
  public async Task Run_WorkThrowsTimeoutException_IsPassedOn()
  {
    // Arrange
    Task<int> work = _queue.Run<int>(() => throw new TimeoutException("mine"), Long);

    // Act
    _queue.Pump();

    // Assert: The work's own exception, not the queue's.
    Assert.Equal("mine", (await Assert.ThrowsAsync<TimeoutException>(() => work)).Message);
  }

  /// <summary>
  /// Closing ends every wait, also of work handed in later.
  /// </summary>
  [Fact]
  public async Task Close_FailsWaitingAndLaterWork()
  {
    // Arrange: Waiting work.
    bool done = false;
    Task<bool> waiting = _queue.Run(() => done = true, Long);

    // Act: Close, then hand in more.
    _queue.Close();
    Task<bool> later = _queue.Run(() => done = true, Long);
    _queue.Pump();

    // Assert: Both fail at once instead of waiting; nothing is done.
    await Assert.ThrowsAsync<ObjectDisposedException>(() => waiting);
    await Assert.ThrowsAsync<ObjectDisposedException>(() => later);
    Assert.False(done);
  }
}
