using System.Threading;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Extra.Screenshot;

/// <summary>
/// Order of the color channels in memory; each takes one byte.
/// </summary>
public enum EnPixelOrder
{
  /// <summary>Red, green, blue, alpha.</summary>
  Rgba,

  /// <summary>Blue, green, red, alpha.</summary>
  Bgra,
}

/// <summary>
/// A drawn frame as it was in the graphics memory.
/// </summary>
/// <param name="Width">Width in pixels.</param>
/// <param name="Height">Height in pixels.</param>
/// <param name="RowBytes">Bytes from one row to the next.</param>
/// <param name="Order">Order of the color channels. Alpha is meaningless: the frame holds leftovers of drawing there.</param>
/// <param name="Pixels">Rows from top to bottom.</param>
public sealed record FramePixels(int Width, int Height, int RowBytes, EnPixelOrder Order, byte[] Pixels);

/// <summary>
/// Takes pictures of what the editor draws. Game thread only.
/// </summary>
public interface IScreenshotSource
{
  /// <summary>Gets whether the window is minimized; nothing is drawn then, so there is no picture either.</summary>
  bool IsMinimized { get; }

  /// <summary>
  /// Copies the next frame that is drawn.
  /// </summary>
  /// <param name="withUi">True for the whole window, false for the 3D view as it is before the UI is drawn over it.</param>
  /// <param name="cancellationToken">Gives up.</param>
  /// <returns>Task with the frame; it ends a few frames later, when the graphics card is done.</returns>
  Task<FramePixels> CaptureAsync(bool withUi, CancellationToken cancellationToken);
}
