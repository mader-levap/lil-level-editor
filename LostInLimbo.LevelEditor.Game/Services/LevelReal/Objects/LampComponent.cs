using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using Stride.Core;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering.Colors;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// Makes an entity a lamp: its model and its light are its children. Lets the light follow the damage of the shade: what makes the shade
/// darker also takes light away.
/// </summary>
/// <remarks>
/// <para>
/// A lamp with a picture of its light (<see cref="LampShades"/>) only loses the part that comes through the shade, not the one through its open
/// ends. Any other one loses it all over.
/// </para>
/// <para>Made from code only (<see cref="PieceObjects"/>), so nothing of it is saved in a scene.</para>
/// </remarks>
public sealed class LampComponent : EntityComponent
{
  /// <summary>Its light; null only on a component that wasn't made by <see cref="Create"/>.</summary>
  [DataMemberIgnore]
  public LightComponent? Light { get; private init; }

  /// <summary>What its light shines through; null when nothing dims it.</summary>
  [DataMemberIgnore]
  public ShadeMaterial? Shade { get; private init; }

  /// <summary>Share of the light that the damage of the shade lets through, linear red, green and blue; 1 for an undamaged one.</summary>
  [DataMemberIgnore]
  public Color3 Through { get; private set; } = new(1.0f);

  /// <summary>Place of its model in the level, which decides how strong the damage is there. It stays when the lamp is moved.</summary>
  private Vector3 _place;

  /// <summary>Color of the light through an undamaged shade, sRGB.</summary>
  private Color3 _clean;

  /// <summary>
  /// Creates the entity of a lamp, with its light but without its model.
  /// </summary>
  /// <param name="name">Name of the entity.</param>
  /// <param name="light">Entity with its light, in the coordinates of the level; becomes a child.</param>
  /// <param name="shade">What the light shines through; null when nothing dims it.</param>
  /// <param name="position">Pivot of its model, Stride coordinates.</param>
  /// <param name="rotation">Rotation of its model, Stride coordinates.</param>
  /// <returns>The entity.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="light"/> is null.</exception>
  /// <exception cref="ArgumentException">The entity has no light with a color.</exception>
  public static Entity Create(string name, Entity light, ShadeMaterial? shade, Vector3 position, Quaternion rotation)
  {
    ArgumentNullException.ThrowIfNull(light);
    if (light.Get<LightComponent>() is not { Type: IColorLight { Color: ColorRgbProvider color } } component)
      throw new ArgumentException("The entity has no light with a color.", nameof(light));

    var lamp = new Entity(name) { new LampComponent { Light = component, Shade = shade, _place = position, _clean = color.Value } };
    lamp.Transform.Position = position;
    lamp.Transform.Rotation = rotation;
    PieceObjects.MoveUnder(light, lamp);
    return lamp;
  }

  /// <summary>
  /// Makes the light as weak as the damage of the shade says. Takes effect at once.
  /// </summary>
  /// <param name="wear">How damaged the level is shown.</param>
  /// <exception cref="ArgumentNullException"><paramref name="wear"/> is null.</exception>
  public void ShowDamage(LevelWear wear)
  {
    ArgumentNullException.ThrowIfNull(wear);
    if (Light == null || Shade == null) return;
    Color3 through = ShadeLight.Through(Shade, wear, _place);
    if (through == Through) return;
    Through = through;
    if (Light.Type is LightPoint point && LampShades.Of(point) is { } picture) LampShades.Attach(point, picture with { Tint = through });
    else if (Light.Type is IColorLight light) light.Color = new ColorRgbProvider((_clean.ToLinear() * through).ToSRgb());
  }
}
