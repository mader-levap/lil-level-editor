using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Input;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Something to look at.
/// </summary>
/// <param name="Box">Its box, Stride coordinates; it may be turned and flat.</param>
/// <param name="Front">Level direction its front looks in, unit length; null when it has no front.</param>
public sealed record ViewTarget(LevelBox Box, Vector3? Front);

/// <summary>
/// What a camera takes in.
/// </summary>
/// <param name="VerticalFieldOfView">Vertical field of view, radians, in (0, π).</param>
/// <param name="AspectRatio">Width / height of the picture, above 0.</param>
/// <param name="NearPlane">Distance below which nothing is drawn, meters.</param>
public sealed record ViewLens(float VerticalFieldOfView, float AspectRatio, float NearPlane);

/// <summary>
/// A box that hides what is behind it.
/// </summary>
/// <param name="Box">Box, Stride coordinates.</param>
/// <param name="Owner">Number of what it belongs to, chosen by the caller; boxes may share one.</param>
public readonly record struct ViewObstacle(LevelBox Box, int Owner);

/// <summary>
/// From where something is seen, relative to its front.
/// </summary>
public enum EnViewSide
{
  /// <summary>Its front.</summary>
  Front,

  /// <summary>Its back.</summary>
  Back,

  /// <summary>Its own left side: on the right in a picture of its front.</summary>
  Left,

  /// <summary>Its own right side: on the left in a picture of its front.</summary>
  Right,

  /// <summary>Steeply from above.</summary>
  Above,

  /// <summary>Steeply from below.</summary>
  Below,
}

/// <summary>
/// How much of the target something hides.
/// </summary>
/// <param name="Owner">What hides it, see <see cref="ViewObstacle.Owner"/>.</param>
/// <param name="Share">Hidden share, 0 to 1.</param>
public readonly record struct ViewHiding(int Owner, float Share);

/// <summary>
/// A place to look at the target from.
/// </summary>
/// <param name="Position">Camera position, Stride coordinates.</param>
/// <param name="Yaw">Yaw of the camera, radians, as <see cref="CameraLookMath.RotationOf"/> takes it.</param>
/// <param name="Pitch">Pitch of the camera, radians.</param>
/// <param name="Side">Side seen; null when the target has no front.</param>
/// <param name="Visible">
/// Share of the target that is in the picture and not hidden, 0 to 1. The whole is what this camera would see of it if nothing was in
/// the way and the picture was large enough.
/// </param>
/// <param name="PictureHeight">Height of the target in the picture, as a share of the picture's height; at most 1.</param>
/// <param name="HiddenBy">What hides the rest, most first; without what lies outside the picture.</param>
public sealed record ObjectView(
  Vector3 Position, float Yaw, float Pitch, EnViewSide? Side, float Visible, float PictureHeight, IReadOnlyList<ViewHiding> HiddenBy);

/// <summary>
/// Result of a search for views.
/// </summary>
/// <param name="Views">Views, best first; empty when the target can't be seen from anywhere.</param>
/// <param name="HiddenBy">Without a view: what is in the way, over all places tried, most first. Otherwise empty.</param>
public sealed record ViewSearch(IReadOnlyList<ObjectView> Views, IReadOnlyList<ViewHiding> HiddenBy);

/// <summary>
/// Finds places from which something can be seen without walls or furniture in between. Engine-free and deterministic.
/// </summary>
/// <remarks>
/// It tries cameras all around the target, at several heights and distances, and looks from each one at a grid of points on the
/// sides that face it. What fills more of the picture counts more.
/// </remarks>
public static class ViewFinder
{
  #region Places to try

  /// <summary>Number of directions around the target.</summary>
  private const int YawCount = 16;

  /// <summary>Pitches to look with, degrees; negative looks down. Those that look up are for what hangs under a ceiling.</summary>
  private static readonly float[] PitchesDegrees = [-60, -35, -20, -5, 25, 55];

  /// <summary>Distances, as shares of the one from which the target fits the picture. Rooms are often too small for that one.</summary>
  private static readonly float[] DistanceFactors = [1.0f, 0.8f, 0.64f, 0.5f];

  /// <summary>Smallest radius that is framed, meters: a book fills the picture, but the camera doesn't touch it.</summary>
  private const float MinimumTargetRadius = 0.2f;

  /// <summary>
  /// Smallest distance of the camera from any box, as a multiple of the near plane's: the corners of the picture's near plane are
  /// farther away than its middle.
  /// </summary>
  private const float ClearanceFactor = 1.5f;

  #endregion

  #region What is seen

  /// <summary>Points looked at along each edge of a side.</summary>
  private const int PointsPerEdge = 6;

  /// <summary>
  /// Usable part of the picture. The points lie a little inside the edges of the target, so this keeps the edges themselves in the
  /// picture, with some space around them.
  /// </summary>
  private const float UsablePicture = 0.85f;

  /// <summary>Distance before a point at which its line of sight ends, meters, so that what the target touches doesn't hide it.</summary>
  private const float TouchTolerance = 0.005f;

  /// <summary>Smallest share that counts, for a view as well as for something that hides the target.</summary>
  private const float MinimumShare = 0.01f;

  #endregion

  #region Order

  /// <summary>Points for seeing the front; none for the back, half of them for a side. Everything visible gives 1.</summary>
  private const float FrontWeight = 0.12f;

  /// <summary>Points for looking with <see cref="NaturalPitchDegrees"/>; none for looking straight up or farther off.</summary>
  private const float PitchWeight = 0.1f;

  /// <summary>Points for the view in which the target is largest.</summary>
  private const float SizeWeight = 0.08f;

  /// <summary>Pitch of someone who stands and looks at furniture, degrees.</summary>
  private const float NaturalPitchDegrees = -20.0f;

  /// <summary>Pitch that is steep, degrees: from there on, the target is seen from above or below.</summary>
  private const float SteepPitchDegrees = 45.0f;

  /// <summary>Tolerance for telling a front from a side: exactly between both, it is the front (or back).</summary>
  private const float DiagonalTolerance = 1e-3f;

  /// <summary>Smallest difference in yaw between two views of an answer, degrees.</summary>
  private const float MinimumYawDifferenceDegrees = 45.0f;

  /// <summary>Tolerance for comparing yaws, degrees.</summary>
  private const float YawToleranceDegrees = 0.1f;

  #endregion

  /// <summary>
  /// A point on the target.
  /// </summary>
  /// <param name="Position">Position.</param>
  /// <param name="Normal">Direction its side faces, unit length.</param>
  /// <param name="Area">Part of the side it stands for, square meters.</param>
  private readonly record struct TargetPoint(Vector3 Position, Vector3 Normal, float Area);

  /// <summary>
  /// An obstacle, prepared.
  /// </summary>
  /// <param name="Box">Box.</param>
  /// <param name="Owner">What it belongs to.</param>
  private readonly record struct Blocker(SightBox Box, int Owner);

  /// <summary>
  /// A view with what the order needs.
  /// </summary>
  /// <param name="View">View.</param>
  /// <param name="Size">Seen part of the target in the picture, as a solid angle.</param>
  private readonly record struct Candidate(ObjectView View, float Size);

  /// <summary>
  /// Finds the best views.
  /// </summary>
  /// <param name="target">What to look at.</param>
  /// <param name="obstacles">What may hide it, without the target itself; those far away are ignored.</param>
  /// <param name="lens">What the camera takes in.</param>
  /// <param name="limit">Largest number of views, at least 1.</param>
  /// <returns>Views from different directions, best first.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is below 1, or a number of the lens or the target's box can't
  /// be used.</exception>
  public static ViewSearch Find(ViewTarget target, IReadOnlyList<ViewObstacle> obstacles, ViewLens lens, int limit)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(obstacles);
    ArgumentNullException.ThrowIfNull(lens);
    ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

    // Only its sphere matters for the distance, so the box needn't be turned.
    var bounds = new BoundingBox(target.Box.Center - target.Box.Scale / 2.0f, target.Box.Center + target.Box.Scale / 2.0f);
    CameraPlacement whole = CameraFraming.Frame(bounds, lens.VerticalFieldOfView, lens.AspectRatio, 0.0f, 0.0f, MinimumTargetRadius);
    float distance = Vector3.Distance(whole.Position, target.Box.Center);

    float clearance = ClearanceOf(lens);
    var ownBox = new SightBox(target.Box);
    TargetPoint[] points = PointsOn(target.Box).ToArray();
    Blocker[] blockers = obstacles.Select(obstacle => new Blocker(new SightBox(obstacle.Box), obstacle.Owner))
      .Where(blocker => Vector3.Distance(blocker.Box.Center, ownBox.Center) <= distance + clearance + blocker.Box.Radius).ToArray();

    var candidates = new List<Candidate>();
    var hiding = new Dictionary<int, float>();
    int tried = 0;
    float firstYaw = target.Front is { } front ? CameraLookMath.AnglesOf(-front, 0.0f).Yaw : 0.0f;
    for (int turn = 0; turn < YawCount; turn++)
    {
      float yaw = firstYaw + turn * MathUtil.TwoPi / YawCount;
      foreach (float pitchDegrees in PitchesDegrees)
      {
        float pitch = MathUtil.DegreesToRadians(pitchDegrees);
        foreach (float factor in DistanceFactors)
        {
          tried++;
          Quaternion rotation = CameraLookMath.RotationOf(yaw, pitch);
          Vector3 position = target.Box.Center - Vector3.Transform(-Vector3.UnitZ, rotation) * (distance * factor);
          if (ownBox.DistanceTo(position) < clearance) continue;
          if (FindContact(blockers, position, clearance) is { } contact)
          {
            hiding[contact] = hiding.GetValueOrDefault(contact) + 1.0f;
            continue;
          }

          Candidate candidate = Look(target, points, blockers, lens, position, yaw, pitch);
          foreach (ViewHiding part in candidate.View.HiddenBy) hiding[part.Owner] = hiding.GetValueOrDefault(part.Owner) + part.Share;
          if (candidate.View.Visible >= MinimumShare) candidates.Add(candidate);
        }
      }
    }

    IReadOnlyList<ObjectView> views = Pick(candidates, target.Front, limit);
    return new ViewSearch(views, views.Count > 0 ? [] : Order(hiding, tried));
  }

  /// <summary>
  /// Measures how much of a target a camera at a given place sees.
  /// </summary>
  /// <param name="target">What to look at.</param>
  /// <param name="obstacles">What may hide it, without the target itself.</param>
  /// <param name="lens">What the camera takes in.</param>
  /// <param name="position">Camera position, not on the target.</param>
  /// <param name="yaw">Yaw, radians.</param>
  /// <param name="pitch">Pitch, radians.</param>
  /// <returns>Share that is in the picture and not hidden, 0 to 1 (see <see cref="ObjectView.Visible"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static float VisibleShare(ViewTarget target, IReadOnlyList<ViewObstacle> obstacles, ViewLens lens, Vector3 position, float yaw, float pitch)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(obstacles);
    ArgumentNullException.ThrowIfNull(lens);
    Blocker[] blockers = obstacles.Select(obstacle => new Blocker(new SightBox(obstacle.Box), obstacle.Owner)).ToArray();
    return Look(target, PointsOn(target.Box).ToArray(), blockers, lens, position, yaw, pitch).View.Visible;
  }

  /// <summary>
  /// Tells how far a camera has to stay away from everything, so that it doesn't look into it.
  /// </summary>
  /// <param name="lens">What the camera takes in.</param>
  /// <returns>Distance, meters.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="lens"/> is null.</exception>
  public static float ClearanceOf(ViewLens lens)
  {
    ArgumentNullException.ThrowIfNull(lens);
    return lens.NearPlane * ClearanceFactor;
  }

  /// <summary>
  /// Finds a box that is too close to a camera.
  /// </summary>
  /// <param name="blockers">Boxes.</param>
  /// <param name="position">Camera position.</param>
  /// <param name="clearance">Smallest distance allowed.</param>
  /// <returns>What the first one belongs to; null when there is none.</returns>
  private static int? FindContact(Blocker[] blockers, Vector3 position, float clearance)
  {
    foreach (Blocker blocker in blockers)
    {
      if (blocker.Box.DistanceTo(position) < clearance) return blocker.Owner;
    }
    return null;
  }

  /// <summary>
  /// Puts a grid of points on every side of a box.
  /// </summary>
  /// <param name="box">Box.</param>
  /// <returns>Points; none on a side without an area.</returns>
  private static IEnumerable<TargetPoint> PointsOn(LevelBox box)
  {
    Vector3[] axes = [Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ];
    for (int normalAxis = 0; normalAxis < axes.Length; normalAxis++)
    {
      int acrossAxis = (normalAxis + 1) % axes.Length, upAxis = (normalAxis + 2) % axes.Length;
      float area = box.Scale[acrossAxis] * box.Scale[upAxis] / (PointsPerEdge * PointsPerEdge);
      if (!(area > 0.0f)) continue;
      foreach (float sign in (float[])[-1.0f, 1.0f])
      {
        Vector3 normal = Vector3.Transform(axes[normalAxis] * sign, box.Rotation);
        for (int index = 0; index < PointsPerEdge * PointsPerEdge; index++)
        {
          Vector3 local = axes[normalAxis] * (sign * box.Scale[normalAxis] / 2.0f)
            + axes[acrossAxis] * (OffsetOf(index % PointsPerEdge) * box.Scale[acrossAxis])
            + axes[upAxis] * (OffsetOf(index / PointsPerEdge) * box.Scale[upAxis]);
          yield return new TargetPoint(box.Center + Vector3.Transform(local, box.Rotation), normal, area);
        }
      }
    }
  }

  /// <summary>Place of a point along an edge, as a share of its length from the middle.</summary>
  private static float OffsetOf(int index) => (index + 0.5f) / PointsPerEdge - 0.5f;

  /// <summary>
  /// Looks at the target from a place.
  /// </summary>
  /// <param name="target">Target.</param>
  /// <param name="points">Points on it.</param>
  /// <param name="blockers">What may hide it.</param>
  /// <param name="lens">What the camera takes in.</param>
  /// <param name="position">Camera position.</param>
  /// <param name="yaw">Yaw, radians.</param>
  /// <param name="pitch">Pitch, radians.</param>
  /// <returns>What is seen.</returns>
  private static Candidate Look(ViewTarget target, TargetPoint[] points, Blocker[] blockers, ViewLens lens, Vector3 position, float yaw, float pitch)
  {
    // Only boxes close to the lines of sight, which all lie within the target's sphere along the way.
    Vector3 center = target.Box.Center;
    float targetRadius = target.Box.Scale.Length() / 2.0f;
    var near = new List<Blocker>();
    foreach (Blocker blocker in blockers)
    {
      if (DistanceToLine(blocker.Box.Center, position, center) <= blocker.Box.Radius + targetRadius) near.Add(blocker);
    }

    Quaternion toCamera = Quaternion.Conjugate(CameraLookMath.RotationOf(yaw, pitch));
    float tanVertical = MathF.Tan(lens.VerticalFieldOfView / 2.0f), tanHorizontal = tanVertical * lens.AspectRatio;
    var hidden = new Dictionary<int, float>();
    float whole = 0.0f, seen = 0.0f;
    foreach (TargetPoint point in points)
    {
      Vector3 toPoint = point.Position - position;
      float distance = toPoint.Length();
      // Size in the picture: smaller when far away or seen at a flat angle.
      float size = -Vector3.Dot(point.Normal, toPoint) / distance * point.Area / (distance * distance);
      if (!(size > 0.0f)) continue; // the side faces away
      whole += size;

      Vector3 inCamera = Vector3.Transform(toPoint, toCamera);
      float depth = -inCamera.Z * UsablePicture;
      if (depth < lens.NearPlane || MathF.Abs(inCamera.X) > depth * tanHorizontal || MathF.Abs(inCamera.Y) > depth * tanVertical) continue;

      if (FindFirst(near, position, point.Position - toPoint * (TouchTolerance / distance)) is { } owner)
        hidden[owner] = hidden.GetValueOrDefault(owner) + size;
      else
        seen += size;
    }

    var view = new ObjectView(position, yaw, pitch, SideOf(target.Front, yaw, pitch), whole > 0.0f ? seen / whole : 0.0f,
                              PictureHeightOf(target.Box, position, toCamera, tanVertical, lens.NearPlane), Order(hidden, whole));
    return new Candidate(view, seen);
  }

  /// <summary>
  /// Finds the first box on a line of sight.
  /// </summary>
  /// <param name="blockers">Boxes.</param>
  /// <param name="start">Camera.</param>
  /// <param name="end">Point looked at.</param>
  /// <returns>What it belongs to; null when the line is free.</returns>
  private static int? FindFirst(List<Blocker> blockers, Vector3 start, Vector3 end)
  {
    int? owner = null;
    float first = float.PositiveInfinity;
    foreach (Blocker blocker in blockers)
    {
      if (blocker.Box.EntryOf(start, end) is not { } entry || entry >= first) continue;
      first = entry;
      owner = blocker.Owner;
    }
    return owner;
  }

  /// <summary>
  /// Measures how far a point is from a line that ends on both sides.
  /// </summary>
  /// <param name="point">Point.</param>
  /// <param name="start">Start of the line.</param>
  /// <param name="end">End of the line; not the start.</param>
  /// <returns>Distance.</returns>
  private static float DistanceToLine(Vector3 point, Vector3 start, Vector3 end)
  {
    Vector3 along = end - start;
    float share = Math.Clamp(Vector3.Dot(point - start, along) / along.LengthSquared(), 0.0f, 1.0f);
    return Vector3.Distance(point, start + along * share);
  }

  /// <summary>
  /// Tells which side a camera sees.
  /// </summary>
  /// <param name="front">Direction of the target's front; null for none.</param>
  /// <param name="yaw">Yaw of the camera, radians.</param>
  /// <param name="pitch">Pitch of the camera, radians.</param>
  /// <returns>Side; null when the target has no front.</returns>
  private static EnViewSide? SideOf(Vector3? front, float yaw, float pitch)
  {
    if (front is not { } facing) return null;
    float steep = MathUtil.DegreesToRadians(SteepPitchDegrees);
    if (pitch <= -steep) return EnViewSide.Above;
    if (pitch >= steep) return EnViewSide.Below;

    Vector3 toCamera = ToCamera(yaw);
    float forward = Vector3.Dot(toCamera, facing), right = Vector3.Dot(toCamera, Vector3.Cross(facing, Vector3.UnitY));
    if (MathF.Abs(forward) >= MathF.Abs(right) - DiagonalTolerance) return forward > 0.0f ? EnViewSide.Front : EnViewSide.Back;
    return right > 0.0f ? EnViewSide.Right : EnViewSide.Left;
  }

  /// <summary>Level direction from the target to a camera with this yaw.</summary>
  private static Vector3 ToCamera(float yaw) => Vector3.Transform(Vector3.UnitZ, CameraLookMath.RotationOf(yaw, 0.0f));

  /// <summary>
  /// Measures how high a box is in the picture.
  /// </summary>
  /// <param name="box">Box.</param>
  /// <param name="position">Camera position.</param>
  /// <param name="toCamera">Rotation into the camera's own axes.</param>
  /// <param name="tanVertical">Tangent of half the vertical field of view.</param>
  /// <param name="nearPlane">Distance below which nothing is drawn.</param>
  /// <returns>Share of the picture's height; at most 1.</returns>
  private static float PictureHeightOf(LevelBox box, Vector3 position, Quaternion toCamera, float tanVertical, float nearPlane)
  {
    float lowest = 1.0f, highest = -1.0f; // the edges of the picture are -1 and 1
    for (int corner = 0; corner < 8; corner++)
    {
      var local = new Vector3((corner & 1) == 0 ? -0.5f : 0.5f, (corner & 2) == 0 ? -0.5f : 0.5f, (corner & 4) == 0 ? -0.5f : 0.5f);
      Vector3 inCamera = Vector3.Transform(box.Center + Vector3.Transform(local * box.Scale, box.Rotation) - position, toCamera);
      if (-inCamera.Z < nearPlane) return 1.0f; // it reaches past the camera
      float height = Math.Clamp(inCamera.Y / (-inCamera.Z * tanVertical), -1.0f, 1.0f);
      lowest = MathF.Min(lowest, height);
      highest = MathF.Max(highest, height);
    }
    return MathF.Max(highest - lowest, 0.0f) / 2.0f;
  }

  /// <summary>
  /// Lists what hides the target.
  /// </summary>
  /// <param name="amounts">Hidden amounts by owner.</param>
  /// <param name="whole">Amount that is everything.</param>
  /// <returns>Shares that count, most first.</returns>
  private static IReadOnlyList<ViewHiding> Order(Dictionary<int, float> amounts, float whole) =>
    amounts.Select(pair => new ViewHiding(pair.Key, pair.Value / whole)).Where(part => part.Share >= MinimumShare)
      .OrderByDescending(part => part.Share).ThenBy(part => part.Owner).ToArray();

  /// <summary>
  /// Picks the best views that look from different directions.
  /// </summary>
  /// <param name="candidates">Views, in the order they were tried; it decides between equal ones.</param>
  /// <param name="front">Direction of the target's front; null for none.</param>
  /// <param name="limit">Largest number of views.</param>
  /// <returns>Views, best first.</returns>
  private static IReadOnlyList<ObjectView> Pick(List<Candidate> candidates, Vector3? front, int limit)
  {
    float largest = candidates.Count > 0 ? candidates.Max(candidate => candidate.Size) : 1.0f;
    float minimumDifference = MathUtil.DegreesToRadians(MinimumYawDifferenceDegrees - YawToleranceDegrees);
    var picked = new List<ObjectView>();
    foreach (Candidate candidate in candidates.OrderByDescending(candidate => ScoreOf(candidate, front, largest)))
    {
      if (picked.Count == limit) break;
      if (picked.TrueForAll(other => MathF.Abs(MathF.IEEERemainder(candidate.View.Yaw - other.Yaw, MathUtil.TwoPi)) >= minimumDifference))
        picked.Add(candidate.View);
    }
    return picked;
  }

  /// <summary>
  /// Rates a view.
  /// </summary>
  /// <param name="candidate">View.</param>
  /// <param name="front">Direction of the target's front; null for none.</param>
  /// <param name="largest">Size of the target in the view that shows it largest.</param>
  /// <returns>Points; more is better.</returns>
  private static float ScoreOf(Candidate candidate, Vector3? front, float largest)
  {
    ObjectView view = candidate.View;
    float frontShare = front is { } facing ? (1.0f + Vector3.Dot(ToCamera(view.Yaw), facing)) / 2.0f : 0.0f;
    float pitchShare = 1.0f - MathF.Min(MathF.Abs(MathUtil.RadiansToDegrees(view.Pitch) - NaturalPitchDegrees) / 90.0f, 1.0f);
    // The root turns areas into lengths; otherwise the closest view would always win.
    float sizeShare = MathF.Sqrt(candidate.Size / largest);
    return view.Visible + FrontWeight * frontShare + PitchWeight * pitchShare + SizeWeight * sizeShare;
  }
}
