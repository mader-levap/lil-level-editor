using System;
using System.Globalization;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// The height slider without its visuals: when it is there, its positions, and what they mean for the level. Engine-free.
/// </summary>
/// <remarks>
/// The positions are the height limits of the level shown, and one above them for "All". It keeps nothing itself but reads the service each
/// time, so it follows changes by tools.
/// </remarks>
public sealed class HeightSliderModel
{
  /// <summary>Text of the highest position, which hides nothing.</summary>
  public const string AllText = "All";

  /// <summary>Level realization, which has the limit.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>Open overlay.</summary>
  private readonly OverlaySwitcher _overlays;

  /// <summary>Open menu and dialogs.</summary>
  private readonly UiModalState _modals;

  /// <summary>Machinima playback.</summary>
  private readonly MchPlaybackState _machinima;

  /// <summary>
  /// Creates the model.
  /// </summary>
  /// <param name="levelReal">Level realization.</param>
  /// <param name="overlays">Tells whether an overlay is open.</param>
  /// <param name="modals">Tells whether the menu or a dialog is open.</param>
  /// <param name="machinima">Tells whether a machinima plays.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public HeightSliderModel(ILevelRealService levelReal, OverlaySwitcher overlays, UiModalState modals, MchPlaybackState machinima)
  {
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
    _overlays = overlays ?? throw new ArgumentNullException(nameof(overlays));
    _modals = modals ?? throw new ArgumentNullException(nameof(modals));
    _machinima = machinima ?? throw new ArgumentNullException(nameof(machinima));
  }

  /// <summary>Whether the slider is there: only with a level that nothing lies over. Hiding it doesn't change the limit.</summary>
  public bool IsVisible => _levelReal.Heights != null && _overlays.Current == EnOverlay.None && !_modals.IsOpen && !_machinima.IsPlaying;

  /// <summary>Lowest position; 0 without a level.</summary>
  public int Minimum => _levelReal.Heights?.LowestLimit ?? 0;

  /// <summary>Highest position, which means "All"; 0 without a level.</summary>
  public int Maximum => _levelReal.Heights is { } heights ? AllOf(heights) : 0;

  /// <summary>Current position: what is in effect for this level, which may differ from the number chosen for an earlier one.</summary>
  public int Value => _levelReal.ShownHeightLimit ?? Maximum;

  /// <summary>
  /// Moves the slider. Does nothing while it isn't there, or when it already is at that position: then a number chosen for another level
  /// stays as well.
  /// </summary>
  /// <param name="value">Position; one beyond the ends counts as the end.</param>
  public void MoveTo(int value)
  {
    if (!IsVisible || _levelReal.Heights is not { } heights) return;
    int position = Math.Clamp(value, heights.LowestLimit, AllOf(heights));
    if (position != Value) _levelReal.HeightLimit = position == AllOf(heights) ? null : position;
  }

  /// <summary>
  /// Gets the text of a position.
  /// </summary>
  /// <param name="value">Position.</param>
  /// <returns>The height, or "All".</returns>
  public string TextOf(int value) => value >= Maximum ? AllText : value.ToString(CultureInfo.InvariantCulture);

  /// <summary>Position that means "All".</summary>
  private static int AllOf(LevelHeights heights) => heights.HighestLimit + 1;
}
