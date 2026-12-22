using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Services.Window;

/// <summary>
/// Size of a window or screen, in pixels.
/// </summary>
/// <param name="Width">Width, in pixels.</param>
/// <param name="Height">Height, in pixels.</param>
public readonly record struct WindowSize(int Width, int Height)
{
  /// <summary>Number of pixels.</summary>
  public long PixelCount => (long)Width * Height;

  /// <inheritdoc />
  public override string ToString() => $"{Width} × {Height}";
}

/// <summary>
/// Rectangle of a screen (monitor) in desktop coordinates, in pixels.
/// </summary>
/// <param name="X">Left edge.</param>
/// <param name="Y">Top edge.</param>
/// <param name="Width">Width.</param>
/// <param name="Height">Height.</param>
public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
  /// <summary>Size of the rectangle.</summary>
  public WindowSize Size => new(Width, Height);

  /// <summary>
  /// Whether a point lies inside the rectangle (left and top edges inclusive, right and bottom exclusive).
  /// </summary>
  /// <param name="pointX">Point X.</param>
  /// <param name="pointY">Point Y.</param>
  /// <returns>True when inside.</returns>
  public bool Contains(int pointX, int pointY) =>
    pointX >= X && pointX < X + Width && pointY >= Y && pointY < Y + Height;
}

/// <summary>
/// Engine-free window size and placement rules of the Graphics options: which windowed sizes are offered, how a saved
/// size is fitted to the monitor, and which monitor a window is on.
/// </summary>
public static class WindowSizeMath
{
  /// <summary>
  /// Window frame (border and title bar) of a standard window at 100 % display scale; used when the real frame cannot
  /// be read.
  /// </summary>
  public static readonly WindowSize FallbackFrameSize = new(16, 39);

  /// <summary>
  /// Computes the largest client size a framed window can have on a monitor: the work area (monitor minus taskbar)
  /// minus the window frame, never below the minimum window size.
  /// </summary>
  /// <param name="workArea">Size of the monitor's work area.</param>
  /// <param name="frame">Size the frame adds to the client area (outer minus client); negative parts count as 0.</param>
  /// <returns>Largest client size that fits.</returns>
  public static WindowSize UsableClientSize(WindowSize workArea, WindowSize frame) => new(
    Math.Max(DatGraphicsOptions.MinWindowWidth, workArea.Width - Math.Max(0, frame.Width)),
    Math.Max(DatGraphicsOptions.MinWindowHeight, workArea.Height - Math.Max(0, frame.Height)));

  /// <summary>
  /// Builds the windowed sizes offered for a monitor from its display modes: distinct sizes that are at least the
  /// minimum window size and fit the usable client area in both dimensions, sorted by pixel count, then width.
  /// </summary>
  /// <remarks>
  /// The monitor's own size never fits with the frame; borderless mode covers it.
  /// </remarks>
  /// <param name="modeSizes">Sizes of the monitor's display modes (duplicates allowed).</param>
  /// <param name="usable">Largest client size that fits the monitor (see <see cref="UsableClientSize"/>).</param>
  /// <returns>Offered sizes, smallest first; empty when none fits.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="modeSizes"/> is null.</exception>
  public static IReadOnlyList<WindowSize> BuildSizeChoices(IEnumerable<WindowSize> modeSizes, WindowSize usable)
  {
    ArgumentNullException.ThrowIfNull(modeSizes);

    return modeSizes
      .Where(size => size.Width >= DatGraphicsOptions.MinWindowWidth && size.Height >= DatGraphicsOptions.MinWindowHeight)
      .Where(size => size.Width <= usable.Width && size.Height <= usable.Height)
      .Distinct()
      .OrderBy(size => size.PixelCount)
      .ThenBy(size => size.Width)
      .ToArray();
  }

  /// <summary>
  /// Returns the offered sizes with one more size included, in the same order (pixel count, then width). Used so the
  /// Graphics tab can show a size that is not offered for the current monitor (for example one saved on another
  /// monitor).
  /// </summary>
  /// <param name="choices">Offered sizes.</param>
  /// <param name="size">Size to include.</param>
  /// <returns><paramref name="choices"/> unchanged when it already holds <paramref name="size"/>, otherwise a sorted copy with it.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="choices"/> is null.</exception>
  public static IReadOnlyList<WindowSize> IncludeSize(IReadOnlyList<WindowSize> choices, WindowSize size)
  {
    ArgumentNullException.ThrowIfNull(choices);
    if (choices.Contains(size)) return choices;

    return choices
      .Append(size)
      .OrderBy(choice => choice.PixelCount)
      .ThenBy(choice => choice.Width)
      .ToArray();
  }

  /// <summary>
  /// Fits a requested windowed size to a monitor: the requested size when it fits the usable client area, otherwise the
  /// largest offered size (for example a size saved on a bigger monitor), otherwise the minimum window size.
  /// </summary>
  /// <param name="requested">Requested size.</param>
  /// <param name="usable">Largest client size that fits the monitor (see <see cref="UsableClientSize"/>).</param>
  /// <param name="choices">Sizes offered for the monitor (see <see cref="BuildSizeChoices"/>), smallest first.</param>
  /// <returns>Size to use.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="choices"/> is null.</exception>
  public static WindowSize FitToDesktop(WindowSize requested, WindowSize usable, IReadOnlyList<WindowSize> choices)
  {
    ArgumentNullException.ThrowIfNull(choices);

    if (requested.Width <= usable.Width && requested.Height <= usable.Height) return requested;
    if (choices.Count > 0) return choices[^1];
    return new WindowSize(DatGraphicsOptions.MinWindowWidth, DatGraphicsOptions.MinWindowHeight);
  }

  /// <summary>
  /// Fits a requested windowed size to a monitor (see <see cref="FitToDesktop"/>): the one rule for the size of a framed
  /// window, used both when a size is applied and when the window is checked afterwards.
  /// </summary>
  /// <param name="requested">Requested size.</param>
  /// <param name="workArea">Size of the monitor's work area.</param>
  /// <param name="frame">Size the frame adds to the client area.</param>
  /// <param name="readModeSizes">
  /// Reads the sizes of the monitor's display modes. Slow, so called only when the requested size does not fit.
  /// </param>
  /// <returns>Size to use.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="readModeSizes"/> is null.</exception>
  public static WindowSize FitToMonitor(
    WindowSize requested, WindowSize workArea, WindowSize frame, Func<IEnumerable<WindowSize>> readModeSizes)
  {
    ArgumentNullException.ThrowIfNull(readModeSizes);

    WindowSize usable = UsableClientSize(workArea, frame);
    bool fits = requested.Width <= usable.Width && requested.Height <= usable.Height;
    return FitToDesktop(requested, usable, fits ? [] : BuildSizeChoices(readModeSizes(), usable));
  }

  /// <summary>
  /// Position for a framed window that returns to where it was: the remembered position, or the middle of the work area when
  /// the window would be on no screen there (its monitor was disconnected or got a lower resolution).
  /// </summary>
  /// <param name="remembered">Client area the window had; its size is the size it gets now.</param>
  /// <param name="screens">Screens, in desktop coordinates.</param>
  /// <param name="workArea">Work area to centre the window in.</param>
  /// <param name="frame">Size the frame adds to the client area; nearly all of its height is the title bar on top.</param>
  /// <returns>Left and top edge of the client area.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="screens"/> is null.</exception>
  public static (int X, int Y) PlaceFramedWindow(
    ScreenRect remembered, IReadOnlyList<ScreenRect> screens, ScreenRect workArea, WindowSize frame)
  {
    if (FindWindowScreenIndex(screens, remembered.X, remembered.Y, remembered.Size) >= 0) return (remembered.X, remembered.Y);

    // Never above or left of the work area, so the title bar can always be reached.
    int left = Math.Max(0, (workArea.Width - remembered.Width) / 2);
    int top = Math.Max(0, (workArea.Height - remembered.Height - frame.Height) / 2) + frame.Height;
    return (workArea.X + left, workArea.Y + top);
  }

  /// <summary>
  /// Finds the screen that contains a point.
  /// </summary>
  /// <param name="screens">Screens, in desktop coordinates.</param>
  /// <param name="pointX">Point X.</param>
  /// <param name="pointY">Point Y.</param>
  /// <returns>Index of the first screen containing the point; -1 when none does.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="screens"/> is null.</exception>
  public static int FindScreenIndex(IReadOnlyList<ScreenRect> screens, int pointX, int pointY)
  {
    ArgumentNullException.ThrowIfNull(screens);

    for (int index = 0; index < screens.Count; index++)
    {
      if (screens[index].Contains(pointX, pointY)) return index;
    }

    return -1;
  }

  /// <summary>
  /// Finds the screen a window is on: the one containing the window's centre.
  /// </summary>
  /// <param name="screens">Screens, in desktop coordinates.</param>
  /// <param name="windowX">Window left edge.</param>
  /// <param name="windowY">Window top edge.</param>
  /// <param name="windowSize">Window client size.</param>
  /// <returns>Index of the screen; -1 when the centre is on no screen.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="screens"/> is null.</exception>
  public static int FindWindowScreenIndex(IReadOnlyList<ScreenRect> screens, int windowX, int windowY, WindowSize windowSize) =>
    FindScreenIndex(screens, windowX + windowSize.Width / 2, windowY + windowSize.Height / 2);
}
