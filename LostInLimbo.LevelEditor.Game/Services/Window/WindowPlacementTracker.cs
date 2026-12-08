using System;
using LostInLimbo.LevelEditor.Services.Settings.Data;

namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Keeps the last trustworthy placement of the framed window, for saving. Engine-free part of
/// <see cref="WindowService.CapturePlacement"/>.
/// </summary>
/// <remarks>
/// Stride destroys the window before the scripts that save the settings are cancelled; after that, its position reads
/// (0, 0). A minimized window reports a far off-screen position. So the placement is captured while the window can
/// still answer (and when it closes), and these unreliable readings are ignored.
/// </remarks>
public sealed class WindowPlacementTracker
{
  /// <summary>
  /// Creates the tracker.
  /// </summary>
  /// <param name="initial">Placement to report until a real one is captured (the one saved by the last session).</param>
  /// <exception cref="ArgumentNullException"><paramref name="initial"/> is null.</exception>
  public WindowPlacementTracker(DatWindowPlacement initial)
  {
    Last = initial ?? throw new ArgumentNullException(nameof(initial));
  }

  /// <summary>Last trustworthy placement.</summary>
  public DatWindowPlacement Last { get; private set; }

  /// <summary>Whether the window has closed; no further readings are taken.</summary>
  public bool IsClosed { get; private set; }

  /// <summary>
  /// Takes a reading of the framed window's position and returns the placement to save.
  /// </summary>
  /// <param name="isMinimized">Whether the window is minimized (its position is then meaningless).</param>
  /// <param name="x">Framed window's left edge (client area), in desktop pixels.</param>
  /// <param name="y">Framed window's top edge (client area), in desktop pixels.</param>
  /// <returns>The new placement, or <see cref="Last"/> when the reading cannot be trusted.</returns>
  public DatWindowPlacement Capture(bool isMinimized, int x, int y)
  {
    if (IsClosed || isMinimized) return Last;

    Last = new DatWindowPlacement { X = x, Y = y };
    return Last;
  }

  /// <summary>
  /// Marks the window as closed: from now on <see cref="Capture"/> keeps returning <see cref="Last"/>.
  /// </summary>
  public void MarkClosed()
  {
    IsClosed = true;
  }
}
