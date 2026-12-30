using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Input;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the view after a generation depends on.
/// </summary>
/// <param name="Bounds">Extent of the level, Stride coordinates, finite.</param>
/// <param name="HeightLimit">Height in cells from which on the level is hidden; null when all of it is shown.</param>
/// <param name="Door">Door to look at; null when none leads outside.</param>
/// <param name="Lens">What the camera takes in.</param>
/// <param name="Obstacles">
/// Everything shown. What belongs to <paramref name="Door"/> has <see cref="GenerationView.DoorOwner"/>. Asked for only when it is needed.
/// </param>
/// <param name="IsOutside">Tells whether a position, Stride coordinates, is outside the rooms of the level.</param>
public sealed record GenerationViewRequest(
  BoundingBox Bounds, int? HeightLimit, OutsideDoor? Door, ViewLens Lens, Func<IReadOnlyList<ViewObstacle>> Obstacles, Func<Vector3, bool> IsOutside);

/// <summary>
/// The view chosen.
/// </summary>
/// <param name="Placement">Camera placement.</param>
/// <param name="IsFree">Whether the camera is clear of walls, furniture and closed rooms; false when no such place was found.</param>
public sealed record GenerationViewResult(CameraPlacement Placement, bool IsFree);

/// <summary>
/// Chooses where the camera goes when a new level is shown: before a door that leads outside; above the level when the top of it is
/// hidden; otherwise the usual view. Engine-free and deterministic.
/// </summary>
/// <remarks>
/// The camera never goes farther than <see cref="MaximumDistance"/> from the map's origin. A view that isn't cut short by that lies
/// outside the sphere around the level, so only shortened ones may end up inside something and are checked.
/// </remarks>
public static class GenerationView
{
  /// <summary>Largest distance of the camera from the map's origin, meters.</summary>
  public const float MaximumDistance = 50.0f;

  /// <summary>Owner of the obstacles that belong to the door (see <see cref="ViewObstacle.Owner"/>), and of all others.</summary>
  public const int DoorOwner = 1, OtherOwner = 0;

  /// <summary>Directions to look at the door from, degrees from straight ahead, best first.</summary>
  private static readonly float[] DoorAnglesDegrees = [35, -35, 20, -20, 55, -55];

  /// <summary>Pitches to look at the door with, degrees, best first.</summary>
  private static readonly float[] DoorPitchesDegrees = [-25, -35];

  /// <summary>Turns from the usual yaw to try for the other views, degrees.</summary>
  private static readonly float[] TurnsDegrees = [0, 45, -45, 90, -90, 135, -135, 180];

  /// <summary>Pitch of the view from above, degrees: steep enough that walls hide little of the floor.</summary>
  private const float AbovePitchDegrees = -75.0f;

  /// <summary>Pitches of the usual view to try, degrees, after its own.</summary>
  private static readonly float[] SteeperPitchesDegrees = [-55, AbovePitchDegrees];

  /// <summary>Share of the door that has to be visible for a view to be taken at once.</summary>
  private const float GoodShare = 0.5f;

  /// <summary>Smallest visible share of the door for which its view is worth taking.</summary>
  private const float SmallestShare = 0.05f;

  /// <summary>Smallest distance of a shortened view from what it looks at, and the step between distances tried, meters.</summary>
  private const float SmallestDistance = 3.0f, DistanceStep = 1.0f;

  /// <summary>
  /// Chooses the view.
  /// </summary>
  /// <param name="request">What it depends on.</param>
  /// <returns>The view.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The bounds or a number of the lens can't be used.</exception>
  public static GenerationViewResult Choose(GenerationViewRequest request)
  {
    ArgumentNullException.ThrowIfNull(request);
    var search = new Search(request);
    if (request.HeightLimit is { } limit)
    {
      return search.Around(search.ShownBelow(limit), [MathUtil.DegreesToRadians(AbovePitchDegrees)]);
    }
    return search.BeforeDoor() ?? search.Around(request.Bounds, [CameraFraming.PitchRadians, .. SteeperPitchesDegrees.Select(MathUtil.DegreesToRadians)]);
  }

  /// <summary>
  /// One search for a view.
  /// </summary>
  /// <param name="request">What the view depends on.</param>
  private sealed class Search(GenerationViewRequest request)
  {
    /// <summary>Everything shown.</summary>
    private readonly Lazy<IReadOnlyList<ViewObstacle>> _obstacles = new(request.Obstacles);

    /// <summary>The same boxes, prepared; made when the first shortened view is checked.</summary>
    private SightBox[]? _boxes;

    /// <summary>First place tried, for when none is free.</summary>
    private CameraPlacement? _first;

    /// <summary>
    /// Cuts off what is hidden above a height. What starts below it is shown whole, so a door may still stand out above.
    /// </summary>
    /// <param name="limit">Height in cells.</param>
    /// <returns>Extent of what is left.</returns>
    public BoundingBox ShownBelow(int limit)
    {
      float top = limit * LevelCoordinates.CellSize;
      foreach (ViewObstacle obstacle in _obstacles.Value) top = MathF.Max(top, new SightBox(obstacle.Box).Top);
      BoundingBox shown = request.Bounds;
      shown.Maximum.Y = Math.Clamp(top, shown.Minimum.Y, shown.Maximum.Y);
      return shown;
    }

    /// <summary>
    /// Looks for a view of the door.
    /// </summary>
    /// <returns>The first that shows it well, otherwise the one that shows most of it; null when it can't be seen or there is none.</returns>
    public GenerationViewResult? BeforeDoor()
    {
      if (request.Door is not { Target: { Front: { } outward } target }) return null;
      ViewObstacle[] inTheWay = _obstacles.Value.Where(obstacle => obstacle.Owner != DoorOwner).ToArray();
      float straight = CameraLookMath.AnglesOf(-outward, 0.0f).Yaw;
      CameraPlacement? best = null;
      float bestShare = SmallestShare;
      foreach (float pitchDegrees in DoorPitchesDegrees)
      {
        foreach (float angleDegrees in DoorAnglesDegrees)
        {
          float yaw = straight + MathUtil.DegreesToRadians(angleDegrees), pitch = MathUtil.DegreesToRadians(pitchDegrees);
          if (Find(request.Bounds, target.Box.Center, yaw, pitch) is not { } placement) continue;
          (float usedYaw, float usedPitch) = CameraLookMath.AnglesOf(placement.Rotation);
          float share = ViewFinder.VisibleShare(target, inTheWay, request.Lens, placement.Position, usedYaw, usedPitch);
          if (share < bestShare) continue;
          if (share >= GoodShare) return new GenerationViewResult(placement, true);
          if (best == null || share > bestShare) (best, bestShare) = (placement, share);
        }
      }
      return best == null ? null : new GenerationViewResult(best, true);
    }

    /// <summary>
    /// Looks for a view of a box, from the usual direction if possible.
    /// </summary>
    /// <param name="bounds">Box.</param>
    /// <param name="pitches">Pitches to try, radians, best first.</param>
    /// <returns>The first free view; without one, the very first place that was tried.</returns>
    public GenerationViewResult Around(BoundingBox bounds, IReadOnlyList<float> pitches)
    {
      foreach (float pitch in pitches)
      {
        foreach (float turn in TurnsDegrees)
        {
          if (Find(bounds, bounds.Center, CameraFraming.YawRadians + MathUtil.DegreesToRadians(turn), pitch) is { } placement)
            return new GenerationViewResult(placement, true);
        }
      }
      return new GenerationViewResult(_first!, false); // set by the first call of Find
    }

    /// <summary>
    /// Finds a free place for one direction: where all of a box fits the picture, or closer when that is too far from the origin.
    /// </summary>
    /// <param name="bounds">Box that should fit the picture.</param>
    /// <param name="closeTarget">What to look at when it doesn't fit.</param>
    /// <param name="yaw">Yaw, radians.</param>
    /// <param name="pitch">Pitch, radians.</param>
    /// <returns>The farthest free place; null when there is none.</returns>
    private CameraPlacement? Find(BoundingBox bounds, Vector3 closeTarget, float yaw, float pitch)
    {
      CameraPlacement whole = CameraFraming.Frame(bounds, request.Lens.VerticalFieldOfView, request.Lens.AspectRatio, yaw, pitch);
      if (whole.Position.Length() <= MaximumDistance)
      {
        _first ??= whole;
        return whole;
      }

      float wanted = Vector3.Distance(whole.Position, bounds.Center);
      float reach = whole.RequiredFarPlane - wanted + Vector3.Distance(bounds.Center, closeTarget); // of the box around the target
      Vector3 forward = Vector3.Transform(-Vector3.UnitZ, whole.Rotation);
      if (CameraFraming.DistancesWithin(closeTarget, forward, MaximumDistance) is not var (nearest, farthest) || farthest < SmallestDistance)
      {
        CameraPlacement aside = CameraFraming.OnSphere(closeTarget - forward * wanted, closeTarget, MaximumDistance, reach);
        _first ??= aside;
        return IsFree(aside.Position) ? aside : null;
      }

      nearest = MathF.Max(nearest, SmallestDistance);
      for (float distance = Math.Clamp(wanted, nearest, farthest); distance >= nearest; distance -= DistanceStep)
      {
        var placement = new CameraPlacement(closeTarget - forward * distance, whole.Rotation, distance + reach);
        _first ??= placement;
        if (IsFree(placement.Position)) return placement;
      }
      return null;
    }

    /// <summary>Whether the camera may be at a position: outside the rooms and not touching anything.</summary>
    private bool IsFree(Vector3 position)
    {
      if (!request.IsOutside(position)) return false;
      _boxes ??= _obstacles.Value.Select(obstacle => new SightBox(obstacle.Box)).ToArray();
      float clearance = ViewFinder.ClearanceOf(request.Lens);
      return Array.TrueForAll(_boxes, box => box.DistanceTo(position) >= clearance);
    }
  }
}
