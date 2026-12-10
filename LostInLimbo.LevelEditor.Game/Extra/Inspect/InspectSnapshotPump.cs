using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Hands snapshots from the game thread to other threads: any thread asks with <see cref="Request"/>, the game thread
/// answers every waiting request once per frame with <see cref="Pump"/>.
/// </summary>
/// <remarks>
/// The level generation service must be read on the game thread; the HTTP listener runs on pool threads. One snapshot
/// serves all requests waiting in a frame, so <see cref="Pump"/> stays cheap (nothing at all when no one waits).
/// </remarks>
public sealed class InspectSnapshotPump
{
  /// <summary>Requests waiting for the next <see cref="Pump"/>.</summary>
  private readonly ConcurrentQueue<TaskCompletionSource<InspectSnapshot>> _pending = new();

  /// <summary>Whether <see cref="Close"/> was called.</summary>
  private volatile bool _closed;

  /// <summary>
  /// Asks for a snapshot. Any thread.
  /// </summary>
  /// <returns>Task completed by the next <see cref="Pump"/>; faulted once the pump is closed.</returns>
  public Task<InspectSnapshot> Request()
  {
    // Continuations run off the game thread, so a slow request never stalls a frame.
    var request = new TaskCompletionSource<InspectSnapshot>(TaskCreationOptions.RunContinuationsAsynchronously);
    _pending.Enqueue(request);
    // Close may have drained the queue just before the enqueue; fail the request instead of leaving it waiting.
    if (_closed) FailPending();
    return request.Task;
  }

  /// <summary>
  /// Answers every waiting request with one snapshot. Call on the game thread, every frame.
  /// </summary>
  /// <param name="takeSnapshot">Takes the snapshot; called only when a request waits.</param>
  /// <exception cref="ArgumentNullException"><paramref name="takeSnapshot"/> is null.</exception>
  public void Pump(Func<InspectSnapshot> takeSnapshot)
  {
    ArgumentNullException.ThrowIfNull(takeSnapshot);
    if (_pending.IsEmpty) return;

    InspectSnapshot snapshot;
    try
    {
      snapshot = takeSnapshot();
    }
    catch (Exception exception)
    {
      // The waiting requests report the failure; the game keeps running.
      while (_pending.TryDequeue(out TaskCompletionSource<InspectSnapshot>? request)) request.TrySetException(exception);
      return;
    }

    while (_pending.TryDequeue(out TaskCompletionSource<InspectSnapshot>? request)) request.TrySetResult(snapshot);
  }

  /// <summary>
  /// Fails every waiting and future request. Call on shutdown.
  /// </summary>
  public void Close()
  {
    _closed = true;
    FailPending();
  }

  /// <summary>
  /// Fails every waiting request because the pump is closed.
  /// </summary>
  private void FailPending()
  {
    while (_pending.TryDequeue(out TaskCompletionSource<InspectSnapshot>? request))
      request.TrySetException(new ObjectDisposedException(nameof(InspectSnapshotPump), "The editor is shutting down."));
  }
}
