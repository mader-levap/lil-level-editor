using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Lets other threads do something on the game thread: any thread hands in work with <see cref="Run{T}"/>, the game
/// thread does the waiting work once per frame with <see cref="Pump"/>.
/// </summary>
/// <remarks>
/// Level generation must be read and operated on the game thread; the HTTP listener runs on pool threads. Keep the work
/// short: it takes its time from the frame.
/// </remarks>
public sealed class GameThreadQueue
{
  /// <summary>Work waiting for the next <see cref="Pump"/>.</summary>
  private readonly ConcurrentQueue<WorkItem> _pending = new();

  /// <summary>Whether <see cref="Close"/> was called.</summary>
  private volatile bool _closed;

  /// <summary>
  /// Has something done on the game thread. Any other thread.
  /// </summary>
  /// <typeparam name="T">Result type.</typeparam>
  /// <param name="work">Work; its exceptions reach the caller.</param>
  /// <param name="timeout">Longest wait for the game thread to begin.</param>
  /// <returns>Result of the work.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="work"/> is null.</exception>
  /// <exception cref="TimeoutException">The game thread did not begin in time; the work is not done later either.</exception>
  /// <exception cref="ObjectDisposedException">The queue is closed.</exception>
  public async Task<T> Run<T>(Func<T> work, TimeSpan timeout)
  {
    ArgumentNullException.ThrowIfNull(work);

    var item = new WorkItem<T>(work);
    _pending.Enqueue(item);
    // Close may have drained the queue just before the enqueue; fail the work instead of leaving it waiting.
    if (_closed) FailPending();

    try
    {
      return await item.Result.WaitAsync(timeout).ConfigureAwait(false);
    }
    catch (TimeoutException) when (item.TryClaim())
    {
      // Claimed here, so the game thread skips it: a command must not be carried out after its sender gave up.
      throw;
    }
    catch (TimeoutException)
    {
      // The game thread has begun meanwhile (or the work itself threw this).
      return await item.Result.ConfigureAwait(false);
    }
  }

  /// <summary>
  /// Does the work that waits now; work handed in meanwhile waits for the next call. Call on the game thread, every
  /// frame. Nothing happens when no work waits.
  /// </summary>
  public void Pump()
  {
    for (int remaining = _pending.Count; remaining > 0 && _pending.TryDequeue(out WorkItem? item); remaining--)
    {
      if (item.TryClaim()) item.Do();
    }
  }

  /// <summary>
  /// Fails all waiting and future work. Call on shutdown.
  /// </summary>
  public void Close()
  {
    _closed = true;
    FailPending();
  }

  /// <summary>
  /// Fails all waiting work because the queue is closed.
  /// </summary>
  private void FailPending()
  {
    while (_pending.TryDequeue(out WorkItem? item))
    {
      if (item.TryClaim()) item.Fail(new ObjectDisposedException(nameof(GameThreadQueue), "The editor is shutting down."));
    }
  }

  /// <summary>
  /// Work with a claim, so that either the game thread does it or its sender gives up, never both.
  /// </summary>
  private abstract class WorkItem
  {
    /// <summary>1 once claimed.</summary>
    private int _claimed;

    /// <summary>
    /// Claims the item.
    /// </summary>
    /// <returns>True for the first caller only.</returns>
    public bool TryClaim() => Interlocked.Exchange(ref _claimed, 1) == 0;

    /// <summary>Does the work and publishes its result or exception; never throws.</summary>
    public abstract void Do();

    /// <summary>
    /// Publishes an exception instead of doing the work.
    /// </summary>
    /// <param name="exception">Exception.</param>
    public abstract void Fail(Exception exception);
  }

  /// <summary>
  /// Work with a result.
  /// </summary>
  /// <typeparam name="T">Result type.</typeparam>
  /// <param name="work">Work.</param>
  private sealed class WorkItem<T>(Func<T> work) : WorkItem
  {
    /// <summary>Completes the result. Continuations run off the game thread, so a slow request never stalls a frame.</summary>
    private readonly TaskCompletionSource<T> _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>Gets the result of the work.</summary>
    public Task<T> Result => _completion.Task;

    /// <inheritdoc />
    public override void Do()
    {
      try
      {
        _completion.SetResult(work());
      }
      catch (Exception exception)
      {
        // Whoever handed in the work gets the failure; the game keeps running.
        _completion.SetException(exception);
      }
    }

    /// <inheritdoc />
    public override void Fail(Exception exception) => _completion.SetException(exception);
  }
}
