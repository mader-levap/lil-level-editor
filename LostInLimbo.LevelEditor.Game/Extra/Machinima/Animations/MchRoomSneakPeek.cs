using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Animations;

/// <summary>
/// Short, fast camera flyby around a generated room, for the devlog sneak-peek clip.
/// </summary>
/// <remarks>
/// Placeholder path: a half orbit around the world origin, starting at the scene's default camera position.
/// Replace the waypoints with Ctrl+F12 output for the chosen seed and room (see <c>Docs/Extra/MACHINIMA.md</c>).
/// </remarks>
public static class MchRoomSneakPeek
{
  /// <summary>Point the placeholder path looks at.</summary>
  private static readonly Vector3 Focus = new(0f, 1f, 0f);

  /// <summary>
  /// Builds the animation.
  /// </summary>
  /// <returns>A new animation.</returns>
  public static MchAnimation Build()
  {
    var camera = new MchTrack(
      "Camera",
      MchTarget.MainCamera,
      [
        MchWaypoint.FromLookAt(0f, new Vector3(-15f, 1.33f, 27f), Focus),
        MchWaypoint.FromLookAt(2f, new Vector3(27f, 1.33f, -15f), Focus),
        MchWaypoint.FromLookAt(8f, new Vector3(217f, 1.33f, -205f), Focus),
      ],
      EnMchInterpolation.Smooth);

    return new MchAnimation("Room sneak-peek", [camera], 2, 2);
  }
}
