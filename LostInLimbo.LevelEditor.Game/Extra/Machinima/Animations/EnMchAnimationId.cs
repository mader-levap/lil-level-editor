namespace LostInLimbo.LevelEditor.Extra.Machinima.Animations;

/// <summary>
/// Hardcoded animations known to <see cref="MchAnimationCatalog"/>. Add a value per new animation class.
/// </summary>
public enum EnMchAnimationId
{
  /// <summary>Circling around a generated room (<see cref="MchRoomCirclingAround"/>).</summary>
  RoomCirclingAround = 0,
  /// <summary>Short camera flyby of a generated room (<see cref="MchRoomSneakPeek"/>).</summary>
  RoomSneakPeek = 1,
  /// <summary>Endless circle around a generated room (<see cref="MchRoomCircleLoop"/>).</summary>
  RoomCircleLoop = 2,
}
