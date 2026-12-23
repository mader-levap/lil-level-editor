using System.Globalization;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// Texts of the choices in the FPS cap box.
/// </summary>
public static class FpsCapText
{
  /// <summary>
  /// Text of a cap.
  /// </summary>
  /// <param name="fpsCap">Cap in frames per second; <see cref="DatGraphicsOptions.NoFpsCap"/> for none.</param>
  /// <returns>"No cap", or for example "60 fps".</returns>
  public static string Label(int fpsCap) => fpsCap == DatGraphicsOptions.NoFpsCap
    ? "No cap"
    : fpsCap.ToString(CultureInfo.InvariantCulture) + " fps";
}
