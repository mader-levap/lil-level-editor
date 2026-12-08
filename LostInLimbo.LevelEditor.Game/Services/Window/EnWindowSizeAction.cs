namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// What <see cref="WindowSizeGuard"/> asks the window service to do this frame.
/// </summary>
public enum EnWindowSizeAction
{
  /// <summary>Window and back buffer are as they should be, or this state was already handled.</summary>
  None,

  /// <summary>
  /// The window's real client size is not the wanted size (for example Windows resized it after a DPI change), or the
  /// size WinForms/Stride report differs from the real one: resize the window through Windows.
  /// </summary>
  RestoreSize,

  /// <summary>The window has the wanted size but the back buffer does not match it: make Stride resize the back buffer.</summary>
  ResyncBackBuffer,
}
