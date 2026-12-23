using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;
using LostInLimbo.LevelEditor.Extra.Machinima.Library;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Input;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Playback;

/// <summary>
/// Plays machinima animations: the one selected in the library (<see cref="MchLibrary"/>) on F12, or one asked for
/// through <see cref="MchPlaybackState.RequestPlay"/> (Machinima panel, world inspection). Moves the animated objects
/// every frame and puts them back where they were when playback ends.
/// </summary>
/// <remarks>
/// <para>Add it in Game Studio to the <c>Machinima</c> entity of <c>MapScene</c>.</para>
/// <para>
/// Keys (raw, not gated by keyboard capture: they type nothing): F12 starts the selected animation or stops the one
/// playing; Ctrl+F12 logs the main camera's pose as a JSON waypoint line. Both are ignored while the main menu or a
/// dialog is open.
/// Esc during playback stops it too; that is routed by <c>UiMain</c> through <see cref="MchPlaybackState.RequestStop"/>.
/// </para>
/// <para>While playing, <see cref="MchPlaybackState.IsPlaying"/> is set: the camera controller ignores input and the UI hides.</para>
/// <para>
/// Poses are world poses, but are written to the transform as they are. So an animated entity must be a root entity, or
/// have only parents that don't move, turn or scale it.
/// </para>
/// </remarks>
public sealed class MchPlayerScript : SyncScript
{
  /// <summary>Key that starts or stops playback.</summary>
  private const Keys PlayKey = Keys.F12;

  /// <summary>Playback clock.</summary>
  private readonly MchPlayback _playback = new();

  /// <summary>Resolved target transform per track of the playing animation; null for tracks whose target was not found.</summary>
  private readonly List<TransformComponent?> _targets = [];

  /// <summary>Poses of the animated objects before playback, restored on stop.</summary>
  private readonly List<(TransformComponent Transform, Vector3 Position, Quaternion Rotation)> _savedPoses = [];

  /// <summary>Shared playback flag resolved from the service registry in <see cref="Start"/>.</summary>
  private MchPlaybackState _state = default!;

  /// <summary>Modal UI flag resolved from the service registry in <see cref="Start"/>; keys are ignored while it is set.</summary>
  private UiModalState _modalState = default!;

  /// <summary>Animation library resolved from the service registry in <see cref="Start"/>; F12 plays its selection.</summary>
  private MchLibrary _library = default!;

  /// <inheritdoc />
  public override void Start()
  {
    _state = Game.Services.GetService<MchPlaybackState>()
      ?? throw new InvalidOperationException("MchPlaybackState is not registered; register it in LostInLimboEditor.PrepareContext.");
    _modalState = Game.Services.GetService<UiModalState>()
      ?? throw new InvalidOperationException("UiModalState is not registered; register it in LostInLimboEditor.PrepareContext.");
    _library = Game.Services.GetService<MchLibrary>()
      ?? throw new InvalidOperationException("MchLibrary is not registered; register it in LostInLimboEditor.PrepareContext.");
  }

  /// <inheritdoc />
  public override void Cancel()
  {
    // Script removed or game shutting down: never leave the flag set or objects displaced.
    if (_playback.IsPlaying) StopPlayback();
  }

  /// <inheritdoc />
  public override void Update()
  {
    HandleKeys();

    // A play request (Machinima panel, world inspection) replaces whatever plays.
    if (_state.TryTakePlayRequest(out MchAnimation? requested))
    {
      if (_playback.IsPlaying) StopPlayback();
      StartPlayback(requested);
    }

    if (!_playback.IsPlaying) return;
    if (_state.IsStopRequested)
    {
      StopPlayback();
      return;
    }

    _playback.Advance((float)Game.UpdateTime.Elapsed.TotalSeconds);
    ApplyPoses();
    if (_playback.IsFinished) StopPlayback();
  }

  /// <summary>
  /// Handles F12 (start/stop) and Ctrl+F12 (log camera pose). Ignored while the main menu or a dialog is open.
  /// </summary>
  private void HandleKeys()
  {
    if (_modalState.IsOpen || !Input.HasKeyboard || !Input.IsKeyPressed(PlayKey)) return;

    if (Input.IsKeyDown(Keys.LeftCtrl) || Input.IsKeyDown(Keys.RightCtrl))
    {
      LogCameraPose();
      return;
    }

    if (_playback.IsPlaying) StopPlayback();
    else if (_library.TryGetSelected(out MchAnimation? selected)) StartPlayback(selected);
    else if (_library.SelectedEntry is { } invalid) Log.Warning($"Machinima: \"{invalid.FileName}\" is not a usable animation - {invalid.Error}");
    else Log.Warning("Machinima: no animation is selected; select one in the Machinima panel.");
  }

  /// <summary>
  /// Resolves the targets of an animation, saves their poses and starts playing it.
  /// </summary>
  /// <param name="animation">Animation to play.</param>
  private void StartPlayback(MchAnimation animation)
  {
    _targets.Clear();
    _savedPoses.Clear();
    var saved = new HashSet<TransformComponent>();
    foreach (MchTrack track in animation.Tracks)
    {
      TransformComponent? transform = ResolveTarget(track.Target);
      if (transform == null) Log.Warning($"Machinima: {track.Target} of track '{track.Name}' was not found; the track is skipped.");
      else if (saved.Add(transform)) _savedPoses.Add((transform, transform.Position, transform.Rotation));
      _targets.Add(transform);
    }

    _playback.Start(animation);
    _state.SetPlaying(true);
    // First pose right away, so the frame rendered now already shows the animation.
    ApplyPoses();
    string length = animation.Loop
      ? $"loops every {animation.MotionSeconds:0.##} s"
      : $"{animation.DurationSeconds:0.##} s";
    Log.Debug($"Machinima: playing '{animation.Name}' ({length}). F12 or Esc stops it.");
  }

  /// <summary>
  /// Stops playback and puts the animated objects back where they were before it.
  /// </summary>
  private void StopPlayback()
  {
    _playback.Stop();
    foreach ((TransformComponent transform, Vector3 position, Quaternion rotation) in _savedPoses)
    {
      transform.Position = position;
      transform.Rotation = rotation;
    }
    _savedPoses.Clear();
    _targets.Clear();
    _state.SetPlaying(false);
    Log.Debug("Machinima: stopped.");
  }

  /// <summary>
  /// Writes the current pose of every track to its target.
  /// </summary>
  private void ApplyPoses()
  {
    for (int i = 0; i < _targets.Count; i++)
    {
      TransformComponent? transform = _targets[i];
      if (transform == null) continue;

      MchPose pose = _playback.SampleTrack(i);
      transform.Position = pose.Position;
      transform.Rotation = pose.Rotation;
    }
  }

  /// <summary>
  /// Logs the main camera's pose as a ready-to-paste JSON waypoint line.
  /// </summary>
  private void LogCameraPose()
  {
    TransformComponent? camera = ResolveTarget(MchTarget.MainCamera);
    if (camera == null)
    {
      Log.Warning("Machinima: no main camera; nothing to log.");
      return;
    }
    Log.Debug($"Machinima waypoint: {MchWaypointJsonFormatter.Format(camera.Position, camera.Rotation)}");
  }

  /// <summary>
  /// Finds the transform of a track target in the running scene.
  /// </summary>
  /// <param name="target">Target description.</param>
  /// <returns>The transform, or null when not found.</returns>
  private TransformComponent? ResolveTarget(MchTarget target)
  {
    switch (target.Kind)
    {
      case EnMchTargetKind.MainCamera:
        // Same lookup as LevelRealService.FrameCamera and WorldLabelsScript: the compositor's first camera slot.
        var compositor = SceneSystem.GraphicsCompositor;
        CameraComponent? camera = compositor?.Cameras.Count > 0 ? compositor.Cameras[0].Camera : null;
        return camera?.Entity?.Transform;

      case EnMchTargetKind.EntityByName:
        if (SceneSystem.SceneInstance == null) return null;
        foreach (Entity entity in SceneSystem.SceneInstance)
        {
          if (entity.Name == target.EntityName) return entity.Transform;
        }
        return null;

      default:
        return null;
    }
  }
}
