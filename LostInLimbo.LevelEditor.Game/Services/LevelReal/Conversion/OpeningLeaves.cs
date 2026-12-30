using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using NumVector2 = System.Numerics.Vector2;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Finds out which parts of a door or window turn together: those with the same hinge, such as a leaf and its handle. Engine-free.
/// </summary>
public static class OpeningLeaves
{
  /// <summary>Largest angle that a hinge opens to, degrees either way.</summary>
  private const float LargestAngle = 180.0f;

  /// <summary>
  /// Whether something can turn on a hinge. The catalog of a loaded world may never have been checked.
  /// </summary>
  /// <param name="hinge">The hinge; null for none.</param>
  /// <returns>False when it has no usable angle.</returns>
  public static bool Turns(ThmHinge? hinge) => hinge != null && MathF.Abs(hinge.OpenAngle) is > 0.0f and <= LargestAngle;

  /// <summary>
  /// Tells to which leaf a part belongs.
  /// </summary>
  /// <param name="model">Asset of the opening's own model.</param>
  /// <param name="component">One of its components.</param>
  /// <returns>Number of the leaf from 1, in the order of the components; 0 for a part that doesn't turn.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static int NumberOf(ThmAsset model, ThmOpeningComponent component)
  {
    ArgumentNullException.ThrowIfNull(model);
    ArgumentNullException.ThrowIfNull(component);
    if (!IsOnHinge(component)) return 0;
    List<(EnOpeningPlace, NumVector2?, ThmHinge?)> hinges = [.. model.Components.Where(IsOnHinge).Select(HingeOf).Distinct()];
    return hinges.IndexOf(HingeOf(component)) + 1;
  }

  /// <summary>
  /// Whether a part turns on a hinge.
  /// </summary>
  /// <param name="component">The part.</param>
  /// <returns>True when it does.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="component"/> is null.</exception>
  public static bool IsOnHinge(ThmOpeningComponent component)
  {
    ArgumentNullException.ThrowIfNull(component);
    return component.Moves && Turns(component.Hinge);
  }

  /// <summary>What parts of the same leaf have in common.</summary>
  private static (EnOpeningPlace, NumVector2?, ThmHinge?) HingeOf(ThmOpeningComponent component) => (component.Place, component.Anchor, component.Hinge);
}
