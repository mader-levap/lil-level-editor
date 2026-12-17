using System.Globalization;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;

/// <summary>
/// Inline styling for dialog messages, written as Gum's BBCode tags.
/// </summary>
public static class DialogMarkup
{
  /// <summary>Tag starting bold text.</summary>
  public const string BoldOpen = "[IsBold=true]";

  /// <summary>Tag ending bold text.</summary>
  public const string BoldClose = "[/IsBold]";

  /// <summary>
  /// Marks text as bold.
  /// </summary>
  /// <param name="text">Text.</param>
  /// <returns>Text wrapped in bold tags.</returns>
  public static string Bold(string text) => BoldOpen + text + BoldClose;

  /// <summary>
  /// Colors text (opaque; the alpha of <paramref name="color"/> is ignored).
  /// </summary>
  /// <param name="text">Text.</param>
  /// <param name="color">Color.</param>
  /// <returns>Text wrapped in color tags.</returns>
  public static string Colored(string text, UiRgba color) =>
    string.Create(CultureInfo.InvariantCulture, $"[Color=0x{color.Red:X2}{color.Green:X2}{color.Blue:X2}]{text}[/Color]");
}
