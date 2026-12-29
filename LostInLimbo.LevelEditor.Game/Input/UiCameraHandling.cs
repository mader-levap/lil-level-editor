using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using Stride.Core.Diagnostics;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Input;

/// <summary>
/// Keeps the main camera pose between editor sessions: finds the main camera once it exists, moves it to the pose
/// saved by the last session, and captures its pose for saving.
/// </summary>
/// <remarks>
/// Created by <c>UiMain</c> once the settings are loaded; <see cref="Update"/> is called every frame until the camera
/// is found. The pose conversion itself is <see cref="CameraPoseSettings"/> (engine-free, tested).
/// </remarks>
public sealed class UiCameraHandling
{
  /// <summary>Logger for this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(UiCameraHandling));

  /// <summary>Scene system whose graphics compositor holds the main camera.</summary>
  private readonly SceneSystem _sceneSystem;

  /// <summary>Machinima playback flag: a scripted shot is not saved as the user's view.</summary>
  private readonly MchPlaybackState _machinima;

  /// <summary>Pose saved by the last session, applied once the camera is found.</summary>
  private readonly DatCameraPose _savedPose;

  /// <summary>
  /// Main camera transform, found once it is available (see <see cref="Update"/>); null until then.
  /// Kept so the pose can be saved on shutdown, when the compositor's camera slot may already be empty.
  /// </summary>
  private TransformComponent? _mainCamera;

  /// <summary>
  /// Creates the camera handling.
  /// </summary>
  /// <param name="sceneSystem">Scene system whose graphics compositor holds the main camera.</param>
  /// <param name="machinima">Machinima playback flag.</param>
  /// <param name="savedPose">Pose saved by the last session.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public UiCameraHandling(SceneSystem sceneSystem, MchPlaybackState machinima, DatCameraPose savedPose)
  {
    _sceneSystem = sceneSystem ?? throw new ArgumentNullException(nameof(sceneSystem));
    _machinima = machinima ?? throw new ArgumentNullException(nameof(machinima));
    _savedPose = savedPose ?? throw new ArgumentNullException(nameof(savedPose));
  }

  /// <summary>
  /// Finds the main camera once it is available (it may not be in the compositor's slot yet when the UI is built),
  /// remembers it for saving, and then moves it to the pose saved by the last session. Cheap once the camera was found.
  /// Call every frame.
  /// </summary>
  /// <remarks>
  /// Generation frames the camera only when the user starts a run, and the map loaded at startup doesn't frame it
  /// (<c>IMapImportTarget.Restore</c>), so nothing moves it away again at startup.
  /// </remarks>
  public void Update()
  {
    if (_mainCamera != null) return; // already resolved
    TransformComponent? camera = FindMainCamera();
    if (camera == null) return; // retry next frame
    _mainCamera = camera;
    RestorePose(camera, _savedPose);
  }

  /// <summary>
  /// Captures the main camera pose for saving.
  /// </summary>
  /// <param name="fallback">Pose to keep when the current one is not saved (the last saved pose).</param>
  /// <returns>
  /// The current pose; <paramref name="fallback"/> while a machinima plays (a scripted shot is not the user's view) or
  /// when there is no camera.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="fallback"/> is null.</exception>
  public DatCameraPose CapturePose(DatCameraPose fallback)
  {
    ArgumentNullException.ThrowIfNull(fallback);
    if (_machinima.IsPlaying) return fallback;

    // The transform found while running: on shutdown the compositor's camera slot may already be empty.
    TransformComponent? camera = _mainCamera ?? FindMainCamera();
    if (camera == null)
    {
      Log.Warning("Settings: No main camera was found; the camera pose of the last session is kept.");
      return fallback;
    }
    return CameraPoseSettings.Capture(camera.Position, camera.Rotation);
  }

  /// <summary>
  /// Moves the main camera to the saved pose; does nothing when none was saved or it is unusable.
  /// </summary>
  /// <param name="camera">Main camera transform.</param>
  /// <param name="pose">Saved pose.</param>
  private static void RestorePose(TransformComponent camera, DatCameraPose pose)
  {
    if (!CameraPoseSettings.TryRestore(pose, out Vector3 position, out Quaternion rotation))
    {
      if (pose.HasPose) Log.Warning("Settings: The saved camera pose is not usable; the camera keeps its scene pose.");
      return;
    }

    camera.Position = position;
    camera.Rotation = rotation;
  }

  /// <summary>
  /// Finds the transform of the main camera.
  /// </summary>
  /// <returns>The transform, or null when the compositor has no camera.</returns>
  private TransformComponent? FindMainCamera()
  {
    // Same lookup as LevelRealService.MoveCameraToFrame, WorldLabelsScript and MchPlayerScript: the compositor's first camera slot.
    var compositor = _sceneSystem.GraphicsCompositor;
    CameraComponent? camera = compositor?.Cameras.Count > 0 ? compositor.Cameras[0].Camera : null;
    return camera?.Entity?.Transform;
  }
}
