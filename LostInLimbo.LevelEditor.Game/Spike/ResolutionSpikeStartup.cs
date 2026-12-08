using System;
using Stride.Games;

namespace LostInLimbo.LevelEditor.Spike;

/// <summary>
/// TEMPORARY research spike (see <c>Docs/STRIDE-OPT-GRAPHICS.md</c> §6, question 6): applies a fixed back buffer size
/// before the window is created, to check that the window opens at that size without a visible resize.
/// </summary>
/// <remarks>Set <see cref="Enabled"/> to true, rebuild and start the app. Delete with the rest of <c>Spike/</c>.</remarks>
public static class ResolutionSpikeStartup
{
  /// <summary>Width applied at startup, in pixels.</summary>
  private const int StartupWidth = 1280;

  /// <summary>Height applied at startup, in pixels.</summary>
  private const int StartupHeight = 720;

  /// <summary>Whether the startup size is applied. A property, not a constant, so the disabled branch is not reported as unreachable code.</summary>
  public static bool Enabled { get; } = false;

  /// <summary>
  /// Sets the preferred back buffer size when <see cref="Enabled"/>. Call right after <c>base.PrepareContext()</c>.
  /// </summary>
  /// <param name="deviceManager">Game's graphics device manager.</param>
  /// <exception cref="ArgumentNullException"><paramref name="deviceManager"/> is null.</exception>
  public static void Apply(GraphicsDeviceManager deviceManager)
  {
    ArgumentNullException.ThrowIfNull(deviceManager);
    if (!Enabled) return;

    deviceManager.PreferredBackBufferWidth = StartupWidth;
    deviceManager.PreferredBackBufferHeight = StartupHeight;
  }
}
