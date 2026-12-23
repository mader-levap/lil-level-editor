using System;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Overlay;
using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Ui.Main;

/// <summary>
/// Keeps the debug overlay's world labels in step with the level realization and the camera: refreshes them when
/// the labels change, shows them while the overlay and its areas part are visible, and places them every frame.
/// </summary>
/// <remarks>
/// Added in code by <see cref="UiMain"/> (not in the scene) with a priority above the camera controller's default 0,
/// so it runs after the camera moved. It builds the view-projection from the camera's current transform: the
/// camera's own <c>ViewProjectionMatrix</c> is only updated at render time and would trail by one frame
/// (<c>Docs/Stride/STRIDE-RENDERING.md</c>, section 5).
/// </remarks>
public sealed class WorldLabelsScript : SyncScript
{
  /// <summary>Script priority that runs this script after scripts of default priority 0 (the camera controller).</summary>
  public const int AfterCameraPriority = 1;

  /// <summary>Level realization providing the labels; null until <see cref="Initialize"/>.</summary>
  private ILevelRealService? _levelReal;

  /// <summary>Gum labels to drive; null until <see cref="Initialize"/>.</summary>
  private GumWorldLabels? _labels;

  /// <summary>Label version shown; −1 before the first refresh.</summary>
  private int _shownVersion = -1;

  /// <summary>
  /// Gives the script what it drives. Call once, right after creating it.
  /// </summary>
  /// <param name="levelReal">Level realization providing the labels.</param>
  /// <param name="labels">Gum labels to drive.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public void Initialize(ILevelRealService levelReal, GumWorldLabels labels)
  {
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
    _labels = labels ?? throw new ArgumentNullException(nameof(labels));
  }

  /// <inheritdoc />
  public override void Update()
  {
    if (_levelReal == null || _labels == null) return;

    if (_levelReal.OverlayLabelsVersion != _shownVersion)
    {
      _labels.SetLabels(OverlayLabelAdapter.ToWorldLabels(_levelReal.OverlayLabels));
      _shownVersion = _levelReal.OverlayLabelsVersion;
    }

    // Labels are area tags: they follow the overlay's areas part.
    bool visible = _levelReal.DebugOverlayVisible && _levelReal.DebugOverlayParts.Areas && _levelReal.OverlayLabels.Count > 0;
    _labels.IsVisible = visible;
    if (!visible) return;

    if (TryGetViewProjection(out Matrix viewProjection)) _labels.Update(viewProjection);
  }

  /// <summary>
  /// Computes the current view-projection of the compositor's first camera from its transform as it is now.
  /// </summary>
  /// <param name="viewProjection">The matrix when a camera exists; otherwise identity.</param>
  /// <returns>True when a camera was found.</returns>
  private bool TryGetViewProjection(out Matrix viewProjection)
  {
    viewProjection = Matrix.Identity;
    var compositor = SceneSystem.GraphicsCompositor;
    CameraComponent? camera = compositor?.Cameras.Count > 0 ? compositor.Cameras[0].Camera : null;
    if (camera?.Entity == null) return false;

    TransformComponent transform = camera.Entity.Transform;
    transform.UpdateWorldMatrix();
    viewProjection = Matrix.Invert(transform.WorldMatrix) * camera.ProjectionMatrix;
    return true;
  }
}
