using System;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// Remembers where an entity with a model was spawned. Wear and corruption of a model follow from that place (<see cref="RestPlaceFeature"/>), so
/// they stay as they are however it is moved later: by a door, a drawer, a player or physics.
/// </summary>
/// <remarks>
/// <para>
/// Every model of the level has one (<see cref="LevelEntities"/>). Whatever spawns something again at another place, such as a saved game, or a part
/// that broke off, has to give it the first place, or its damage looks different from then on.
/// </para>
/// <para>Made from code only, so nothing of it is saved in a scene.</para>
/// </remarks>
public sealed class RestPlaceComponent : EntityComponent
{
  /// <summary>Where the entity was at first, in the level, Stride coordinates.</summary>
  [DataMemberIgnore]
  public Vector3 Place { get; init; }
}
