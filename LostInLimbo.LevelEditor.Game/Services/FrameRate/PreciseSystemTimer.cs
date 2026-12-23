using System;
using System.Runtime.InteropServices;

namespace LostInLimbo.LevelEditor.Services.FrameRate;

/// <summary>
/// Lets this process wait to about a millisecond until disposed. Normally Windows ends waits (<c>Thread.Sleep</c>) only every
/// 15.6 ms, so frame rates are uneven, and caps above about 75 are not reached.
/// </summary>
/// <remarks><c>DllImport</c>, not <c>LibraryImport</c>: the project does not allow unsafe code.</remarks>
internal sealed class PreciseSystemTimer : IDisposable
{
  /// <summary>Requested timer step, in milliseconds.</summary>
  private const uint StepMilliseconds = 1;

  /// <summary>TIMERR_NOERROR: the call succeeded.</summary>
  private const uint NoError = 0;

  /// <summary>Whether Windows granted the step and it has to be given back.</summary>
  private bool _isActive = TimeBeginPeriod(StepMilliseconds) == NoError;

  /// <summary>
  /// Gives the precise step back; does nothing the second time.
  /// </summary>
  public void Dispose()
  {
    if (!_isActive) return;
    _isActive = false;
    _ = TimeEndPeriod(StepMilliseconds);
  }

  /// <summary>
  /// Requests a timer step for this process. Every successful call needs one <see cref="TimeEndPeriod"/> with the same step.
  /// </summary>
  /// <param name="milliseconds">Step, in milliseconds.</param>
  /// <returns><see cref="NoError"/>, or an error code when the step is not supported.</returns>
  [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod", ExactSpelling = true)]
  private static extern uint TimeBeginPeriod(uint milliseconds);

  /// <summary>
  /// Gives a timer step back.
  /// </summary>
  /// <param name="milliseconds">Step given to <see cref="TimeBeginPeriod"/>.</param>
  /// <returns><see cref="NoError"/>, or an error code.</returns>
  [DllImport("winmm.dll", EntryPoint = "timeEndPeriod", ExactSpelling = true)]
  private static extern uint TimeEndPeriod(uint milliseconds);
}
