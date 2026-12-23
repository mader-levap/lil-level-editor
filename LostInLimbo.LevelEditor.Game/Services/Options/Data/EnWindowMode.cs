namespace LostInLimbo.LevelEditor.Services.Options.Data;

/// <summary>
/// How the editor window is shown (Options panel, Graphics tab).
/// </summary>
/// <remarks>No exclusive fullscreen: it does not work in Stride 4.4.3 on Direct3D 12 (see <c>Docs/Stride/STRIDE-OPT-GRAPHICS.md</c>, section 5).</remarks>
public enum EnWindowMode
{
  /// <summary>Framed window of a chosen size.</summary>
  Windowed,

  /// <summary>Frameless window covering the whole monitor it is on, at the monitor's desktop resolution.</summary>
  Borderless,
}
