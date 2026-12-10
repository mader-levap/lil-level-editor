using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Animations;

/// <summary>
/// The hardcoded animations, and which one F12 plays.
/// </summary>
/// <remarks>To play another animation, change <see cref="Selected"/> and rebuild.</remarks>
public static class MchAnimationCatalog
{
  /// <summary>The animation F12 plays.</summary>
  public const EnMchAnimationId Selected = EnMchAnimationId.RoomCircleLoop;

  /// <summary>
  /// Builds the selected animation.
  /// </summary>
  /// <returns>A new animation.</returns>
  public static MchAnimation BuildSelected() => Build(Selected);

  /// <summary>
  /// Builds an animation by id.
  /// </summary>
  /// <param name="id">Animation id.</param>
  /// <returns>A new animation.</returns>
  /// <exception cref="ArgumentOutOfRangeException">The id is unknown.</exception>
  public static MchAnimation Build(EnMchAnimationId id) => id switch
  {
    EnMchAnimationId.RoomCirclingAround => MchRoomCirclingAround.Build(),
    EnMchAnimationId.RoomSneakPeek => MchRoomSneakPeek.Build(),
    EnMchAnimationId.RoomCircleLoop => MchRoomCircleLoop.Build(),
    _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unknown animation."),
  };
}
