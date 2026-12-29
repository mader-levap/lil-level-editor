using System;
using System.Threading;
using Stride.Core.Threading;

namespace LostInLimbo.LevelEditor.Main;

/// <summary>
/// Sets up the threads that work on a frame, so that Stride can't freeze while they wait for each other.
/// </summary>
/// <remarks>
/// Works around a fault in Stride: before each frame, threads that need the same object wait for each other in an empty loop.
/// The main thread has a lower priority than the workers, so they can keep it from finishing what they wait for: frames of 40 ms,
/// at worst freezes of several seconds. See section 12 of <c>Docs/Stride/STRIDE-RENDERING.md</c>.
/// </remarks>
public static class FrameThreads
{
  /// <summary>Most threads that share the work on a frame. Measured on 16 processors; more didn't make frames shorter there.</summary>
  public const int MostShared = 8;

  /// <summary>Share of the processors that stays free, as a divisor: a half. A thread that was interrupted can go on there.</summary>
  private const int ProcessorsPerThread = 2;

  /// <summary>
  /// Counts the threads that may share the work on a frame.
  /// </summary>
  /// <param name="processors">Logical processors of the computer, at least 1.</param>
  /// <returns>Count, the main thread included: 1 to <see cref="MostShared"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="processors"/> is less than 1.</exception>
  public static int SharedCount(int processors)
  {
    ArgumentOutOfRangeException.ThrowIfLessThan(processors, 1);
    return Math.Clamp(processors / ProcessorsPerThread, 1, MostShared);
  }

  /// <summary>
  /// Applies the workaround. Call it on the main thread, before the first frame.
  /// </summary>
  public static void Apply()
  {
    // As high as Stride's workers, so they can't push it aside.
    Thread.CurrentThread.Priority = ThreadPriority.Highest;
    // A lower limit from outside (environment variable STRIDE_MAX_PARALLELISM) stays.
    Dispatcher.MaxDegreeOfParallelism = Math.Min(Dispatcher.MaxDegreeOfParallelism, SharedCount(Environment.ProcessorCount));
  }
}
