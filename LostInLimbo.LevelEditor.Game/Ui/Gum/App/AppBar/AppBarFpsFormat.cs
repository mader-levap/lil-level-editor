using System;
using System.Globalization;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;

/// <summary>
/// Display format of the frame rate shown in the app bar.
/// </summary>
public static class AppBarFpsFormat
{
  /// <summary>Text shown before the first measurement arrives, or for an invalid measurement.</summary>
  public const string Placeholder = "-- FPS";

  /// <summary>
  /// Formats a frame rate and the average frame time.
  /// </summary>
  /// <param name="framesPerSecond">Frames per second; rounded to a whole number.</param>
  /// <param name="timePerFrame">Average frame time; shown in milliseconds with one decimal.</param>
  /// <returns>For example <c>60 FPS (16.7 ms)</c>; <see cref="Placeholder"/> when <paramref name="framesPerSecond"/>
  /// is negative or not finite, or <paramref name="timePerFrame"/> is negative. A display value must not throw
  /// and stop the UI loop.</returns>
  public static string Format(float framesPerSecond, TimeSpan timePerFrame)
  {
    if (!float.IsFinite(framesPerSecond) || framesPerSecond < 0 || timePerFrame < TimeSpan.Zero) return Placeholder;

    string fps = framesPerSecond.ToString("F0", CultureInfo.InvariantCulture);
    string milliseconds = timePerFrame.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture);
    return $"{fps} FPS ({milliseconds} ms)";
  }
}
