using System;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.View;
using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;
using LostInLimbo.LevelEditor.Ui.Main;
using Gum;
using Stride.Core.Diagnostics;

namespace LostInLimbo.LevelEditor.Extra.Machinima;

/// <summary>
/// Machinima side of the Gum UI: restores and captures the selected animation (settings file), and hides the UI while
/// a machinima plays (clean frames for recording).
/// </summary>
/// <remarks>
/// Created by <c>UiMain</c> once the settings are loaded. <see cref="RestoreSelection"/> runs before the machinima
/// panel is built; <see cref="AttachUi"/> once the view toolbar and the world labels exist. Dispose it on shutdown.
/// </remarks>
public sealed class UiMachinimaHandler : IDisposable
{
  /// <summary>Logger for this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(UiMachinimaHandler));

  /// <summary>Machinima playback flag; the UI hides while a machinima plays.</summary>
  private readonly MchPlaybackState _playback;

  /// <summary>Machinima animation files and selection; its selection is saved.</summary>
  private readonly MchLibrary _library;

  /// <summary>Hides the UI during machinima playback, except the world labels.</summary>
  private readonly PlaybackUiHider<GraphicalUiElement> _playbackHider = new();

  /// <summary>View toolbar (its dropdown closes when playback starts); null until <see cref="AttachUi"/>.</summary>
  private GumViewToolbar? _viewToolbar;

  /// <summary>Debug overlay labels, kept visible during playback; null until <see cref="AttachUi"/>.</summary>
  private GumWorldLabels? _worldLabels;

  /// <summary>Whether <see cref="OnPlayingChanged"/> is subscribed to the playback flag.</summary>
  private bool _subscribed;

  /// <summary>
  /// Creates the handler.
  /// </summary>
  /// <param name="playback">Machinima playback flag.</param>
  /// <param name="library">Machinima animation files and selection.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public UiMachinimaHandler(MchPlaybackState playback, MchLibrary library)
  {
    _playback = playback ?? throw new ArgumentNullException(nameof(playback));
    _library = library ?? throw new ArgumentNullException(nameof(library));
  }

  /// <summary>
  /// Scans the machinima folder and selects the animation saved by the last session; a file that is gone is reported
  /// and leaves nothing selected.
  /// </summary>
  /// <param name="settings">Saved machinima section.</param>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public void RestoreSelection(DatMachinimaSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    _library.Rescan();
    if (string.IsNullOrWhiteSpace(settings.SelectedAnimation)) return;
    if (!_library.Select(settings.SelectedAnimation))
      Log.Warning($"Settings: The selected machinima animation \"{settings.SelectedAnimation}\" was not found in \"{_library.FolderPath}\".");
  }

  /// <summary>
  /// Captures the machinima section for saving.
  /// </summary>
  /// <returns>The section holding the currently selected animation.</returns>
  public DatMachinimaSettings CaptureSettings()
  {
    return new DatMachinimaSettings { SelectedAnimation = _library.SelectedFileName };
  }

  /// <summary>
  /// Starts hiding the Gum UI during machinima playback. Call once, when the UI parts exist.
  /// </summary>
  /// <param name="viewToolbar">View toolbar; its dropdown closes when playback starts.</param>
  /// <param name="worldLabels">Debug overlay labels; kept visible during playback.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="InvalidOperationException">The UI was already attached.</exception>
  public void AttachUi(GumViewToolbar viewToolbar, GumWorldLabels worldLabels)
  {
    ArgumentNullException.ThrowIfNull(viewToolbar);
    ArgumentNullException.ThrowIfNull(worldLabels);
    if (_subscribed) throw new InvalidOperationException("The UI was already attached to the machinima handler.");

    _viewToolbar = viewToolbar;
    _worldLabels = worldLabels;
    _playback.IsPlayingChanged += OnPlayingChanged;
    _subscribed = true;
  }

  /// <summary>
  /// Stops following the playback flag.
  /// </summary>
  public void Dispose()
  {
    if (!_subscribed) return;
    _playback.IsPlayingChanged -= OnPlayingChanged;
    _subscribed = false;
  }

  /// <summary>
  /// Hides the Gum UI while a machinima plays (clean frames for recording) and shows it again afterwards. The debug
  /// overlay's world labels are kept: they follow the overlay as usual (Ctrl+D), like its 3D geometry.
  /// </summary>
  /// <param name="sender">Playback state.</param>
  /// <param name="isPlaying">Whether a machinima plays now.</param>
  private void OnPlayingChanged(object? sender, bool isPlaying)
  {
    // Per element, not the whole root: hiding the root would hide the world labels too (they are one of its children).
    if (isPlaying)
    {
      _viewToolbar?.CloseDropDown();
      GraphicalUiElement? labels = _worldLabels?.Container;
      _playbackHider.Hide(GumService.Default.Root.Children, element => element.Visible,
        (element, visible) => element.Visible = visible, element => ReferenceEquals(element, labels));
    }
    else
    {
      _playbackHider.Restore((element, visible) => element.Visible = visible);
    }

    GumService.Default.PopupRoot.Visible = !isPlaying;
  }
}
