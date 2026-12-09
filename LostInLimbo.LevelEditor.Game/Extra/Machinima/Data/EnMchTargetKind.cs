namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// How a track finds the object it animates (see <see cref="MchTarget"/>).
/// </summary>
public enum EnMchTargetKind
{
  /// <summary>The scene's main camera: the camera in the graphics compositor's first camera slot.</summary>
  MainCamera = 0,

  /// <summary>The first entity of the running scene with the given name.</summary>
  EntityByName,
}
