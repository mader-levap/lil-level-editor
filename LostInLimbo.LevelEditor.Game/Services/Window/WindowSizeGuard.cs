namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Keeps the window at the wanted size and the back buffer equal to the window. Engine-free part of
/// <see cref="WindowService.Update"/>.
/// </summary>
/// <remarks>
/// <para>
/// Needed because, when the window crosses to a monitor with another display scale, Windows resizes it by the scale ratio
/// (the launcher is per-monitor DPI aware), and WinForms can miss the last of those resizes: it keeps reporting the old
/// client size, so Stride keeps a back buffer bigger than the real window. Gum reads the mouse in real window pixels, so
/// clicks then land off the drawn controls. See <c>Docs/Stride/STRIDE-OPT-GRAPHICS.md</c>, section 6b.
/// </para>
/// <para>
/// Each mismatching state is acted on once: if the action did not cure it (for example Windows refuses the size), the same
/// state is not retried every frame. A new state (another size, or another wanted size) is acted on again.
/// </para>
/// </remarks>
public sealed class WindowSizeGuard
{
  /// <summary>Sizes acted on last; null when the last state was fine.</summary>
  private (WindowSize Real, WindowSize Reported, WindowSize BackBuffer, WindowSize Wanted)? _handledState;

  /// <summary>
  /// Decides what to do this frame.
  /// </summary>
  /// <param name="realClient">Real client size, from Windows.</param>
  /// <param name="reportedClient">Client size as WinForms/Stride report it (can be stale after a display scale change).</param>
  /// <param name="backBuffer">Back buffer size.</param>
  /// <param name="wanted">Size the window should have (the Graphics option fitted to the monitor, or the monitor in borderless mode).</param>
  /// <returns>Action to take.</returns>
  public EnWindowSizeAction Decide(WindowSize realClient, WindowSize reportedClient, WindowSize backBuffer, WindowSize wanted)
  {
    if (realClient == wanted && reportedClient == realClient && backBuffer == realClient)
    {
      _handledState = null;
      return EnWindowSizeAction.None;
    }

    if (_handledState == (realClient, reportedClient, backBuffer, wanted)) return EnWindowSizeAction.None; // already tried
    _handledState = (realClient, reportedClient, backBuffer, wanted);

    return realClient != wanted || reportedClient != realClient
      ? EnWindowSizeAction.RestoreSize
      : EnWindowSizeAction.ResyncBackBuffer;
  }
}
