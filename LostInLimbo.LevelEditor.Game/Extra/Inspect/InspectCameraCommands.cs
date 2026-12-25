using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Input;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Moves the main camera: to a pose, or so that it shows the level or a part of it. The user can fly on from there. Also tells from
/// where something can be seen, without moving the camera.
/// </summary>
public sealed class InspectCameraCommands : IInspectArea
{
  /// <summary>Route that puts the camera somewhere.</summary>
  public const string SetRoute = "set-camera";

  /// <summary>Route that shows something as a whole.</summary>
  public const string FrameRoute = "camera/frame";

  /// <summary>Route that tells from where something can be seen.</summary>
  public const string ViewsRoute = "camera/views";

  /// <summary>Coordinates as in the map: Z is up. The default.</summary>
  private const string LevelCoordinatesName = "level";

  /// <summary>Coordinates as in machinima files: Y is up.</summary>
  private const string StrideCoordinatesName = "stride";

  /// <summary>Largest yaw either way, degrees.</summary>
  private const float MaxYaw = 360;

  /// <summary>Largest pitch either way, degrees: straight up or down.</summary>
  private const float MaxPitch = 90;

  /// <summary>Farthest coordinate, meters: many times the size of a level, and still exact to a centimeter.</summary>
  private const float MaxCoordinate = 100_000;

  /// <summary>Shortest distance to the point looked at, meters; the direction would be chance below it.</summary>
  private const float MinLookDistance = 0.001f;

  /// <summary>Kinds of map objects that have a place.</summary>
  private const string KnownKinds = "spaces, areas, openings, features, passages, portals, entities, objectLinks, pieces";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Change(SetRoute,
      "Puts the main camera somewhere. What isn't given stays. 'position' and 'lookAt' are 'x,y,z' in the coordinates of the map, or " +
      $"with 'coordinates={StrideCoordinatesName}' in those of machinima files. 'yaw' and 'pitch' are degrees: yaw 0 looks along +Y of the " +
      "map and grows to the left, pitch is negative for down. Give them or 'lookAt'. Answers like 'camera'.",
      EnInspectBlock.Busy, "position", "lookAt", "yaw", "pitch", "coordinates"),
    InspectRoute.Change(FrameRoute,
      "Moves the main camera so that it shows something as a whole: a map object ('kind' and 'id' as in 'map/object'), a 'box' of cells " +
      "'x,y,z,sizeX,sizeY,sizeZ', or without these the whole level. Looks diagonally from above unless 'yaw' or 'pitch' is given. " +
      $"Kinds: {KnownKinds}. Answers like 'camera'.", EnInspectBlock.Busy, "kind", "id", "box", "yaw", "pitch"),
    InspectRoute.Read(ViewsRoute,
      "From where a map object ('kind' and 'id' as in 'map/object') can be seen without walls or furniture in between: up to 'limit' " +
      $"camera poses for '{SetRoute}' (default {InspectCameraViews.DefaultLimit}, at most {InspectCameraViews.MaxLimit}), best first. " +
      $"Kinds: {InspectCameraViews.KnownKinds}. Doesn't move the camera.", "kind", "id", "limit"),
  ];

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Takes a snapshot of the generation state (game thread).</summary>
  private readonly Func<InspectSnapshot> _takeSnapshot;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="takeSnapshot">Takes a snapshot of the generation state (called on the game thread).</param>
  /// <param name="host">Editor parts.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectCameraCommands(InspectGate gate, Func<InspectSnapshot> takeSnapshot, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _takeSnapshot = takeSnapshot ?? throw new ArgumentNullException(nameof(takeSnapshot));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    if (request.Route == ViewsRoute) return await FindViewsAsync(route, request).ConfigureAwait(false);
    Action action = request.Route == SetRoute ? ParsePose(request) : ParseFrame(request);
    return await _gate.RunAsync(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi());
      action();
      return WorldInspector.Camera(_takeSnapshot());
    }).ConfigureAwait(false);
  }

  #region Views

  /// <summary>
  /// Finds the places from which something can be seen.
  /// </summary>
  /// <param name="route">Route.</param>
  /// <param name="request">Request.</param>
  /// <returns>Answer.</returns>
  /// <exception cref="InspectException">Bad parameter, no such object, or there is nothing to see.</exception>
  private async Task<object> FindViewsAsync(InspectRoute route, InspectRequest request)
  {
    InspectCameraViews query = InspectCameraViews.Read(request);
    (LilWorld world, ViewLens lens) = await _gate.RunAsync(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi());
      LilWorld shown = WorldInspector.RequireWorld(_takeSnapshot());
      if (LevelGenStatusMessages.CatalogReason(_host.LevelReal.Problems) is { } reason) throw new InspectException(reason, InspectResponse.Conflict);
      ViewLens current = _host.ReadLens() ?? throw new InspectException("There is no main camera.", InspectResponse.Conflict);
      if (!(float.IsFinite(current.AspectRatio) && current.AspectRatio > 0.0f))
        throw new InspectException("The window shows no picture, so its size is unknown. 'window/restore' helps when it is minimized.", InspectResponse.Conflict);
      return (shown, current);
    }).ConfigureAwait(false);
    return query.Find(world, lens); // on a pool thread: it takes longer than a frame
  }

  #endregion

  #region Pose

  /// <summary>
  /// Reads where to put the camera.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Action on the game thread.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private Action ParsePose(InspectRequest request)
  {
    request.RequireValues();
    bool isStride = ReadIsStride(request);
    Vector3? position = ReadPoint(request, "position", isStride);
    Vector3? lookAt = ReadPoint(request, "lookAt", isStride);
    (float? yaw, float? pitch) = ReadAngles(request);
    if (lookAt != null && (yaw != null || pitch != null)) throw new InspectException("Give either 'lookAt' or 'yaw' and 'pitch', not both.");
    if (position == null && lookAt == null && yaw == null && pitch == null)
      throw new InspectException("Give 'position', 'lookAt', 'yaw' or 'pitch'.");

    return () =>
    {
      InspectCamera current = WorldInspector.RequireCamera(_takeSnapshot());
      Vector3 place = position ?? current.Position;
      Quaternion rotation = current.Rotation; // kept exactly when only the position is given
      if (lookAt != null || yaw != null || pitch != null)
      {
        (float Yaw, float Pitch) angles = CameraLookMath.AnglesOf(current.Rotation);
        if (lookAt is { } target)
        {
          if (Vector3.Distance(target, place) < MinLookDistance) throw new InspectException("'lookAt' is where the camera is.");
          angles = CameraLookMath.AnglesOf(target - place, angles.Yaw);
        }
        rotation = CameraLookMath.RotationOf(yaw ?? angles.Yaw, pitch ?? angles.Pitch);
      }
      if (!_host.MoveCamera(new InspectCamera(place, rotation)))
        throw new InspectException("There is no main camera.", InspectResponse.Conflict);
    };
  }

  /// <summary>
  /// Reads which coordinates are meant.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>True for Stride's, false for those of the map.</returns>
  /// <exception cref="InspectException">Unknown coordinates.</exception>
  private static bool ReadIsStride(InspectRequest request) => request.Text("coordinates")?.ToLowerInvariant() switch
  {
    null or LevelCoordinatesName => false,
    StrideCoordinatesName => true,
    var other => throw new InspectException($"Parameter 'coordinates' must be '{LevelCoordinatesName}' or '{StrideCoordinatesName}', got '{other}'."),
  };

  /// <summary>
  /// Reads an optional point.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="name">Parameter name.</param>
  /// <param name="isStride">Whether it is in Stride coordinates.</param>
  /// <returns>Point, Stride coordinates; null when missing.</returns>
  /// <exception cref="InspectException">Not a point, or too far away.</exception>
  private static Vector3? ReadPoint(InspectRequest request, string name, bool isStride)
  {
    if (request.Floats(name, 3) is not { } values) return null;
    foreach (float value in values)
    {
      if (MathF.Abs(value) > MaxCoordinate)
      {
        throw new InspectException(string.Create(CultureInfo.InvariantCulture,
          $"Parameter '{name}' must not be farther than {MaxCoordinate} m from the origin on any axis."));
      }
    }
    return isStride
      ? new Vector3(values[0], values[1], values[2])
      : LevelCoordinates.ToStridePosition(new NumVector3(values[0], values[1], values[2]));
  }

  /// <summary>
  /// Reads optional angles.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Yaw and pitch in radians, each null when missing. The same in both coordinates.</returns>
  /// <exception cref="InspectException">Not a number, or out of range.</exception>
  private static (float? Yaw, float? Pitch) ReadAngles(InspectRequest request) => (ReadAngle(request, "yaw", MaxYaw), ReadAngle(request, "pitch", MaxPitch));

  /// <summary>
  /// Reads an optional angle.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="name">Parameter name.</param>
  /// <param name="limit">Largest angle either way, degrees.</param>
  /// <returns>Angle in radians; null when missing.</returns>
  /// <exception cref="InspectException">Not a number, or out of range.</exception>
  private static float? ReadAngle(InspectRequest request, string name, float limit)
  {
    if (request.Text(name) == null) return null;
    float degrees = request.Float(name, 0);
    return MathF.Abs(degrees) <= limit
      ? MathUtil.DegreesToRadians(degrees)
      : throw new InspectException(string.Create(CultureInfo.InvariantCulture,
          $"Parameter '{name}' must be from -{limit} to {limit} degrees, got {degrees}."));
  }

  #endregion

  #region Frame

  /// <summary>
  /// Reads what to show.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Action on the game thread.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private Action ParseFrame(InspectRequest request)
  {
    (float? yaw, float? pitch) = ReadAngles(request);
    Func<BoundingBox> findBounds = ParseTarget(request);
    return () =>
    {
      if (!_host.LevelReal.FrameCamera(findBounds(), yaw, pitch))
        throw new InspectException("The camera could not be moved: there is none, or the window shows no picture.", InspectResponse.Conflict);
    };
  }

  /// <summary>
  /// Reads which part of the level to show.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Finds its bounds in Stride coordinates, on the game thread.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private Func<BoundingBox> ParseTarget(InspectRequest request)
  {
    string? kind = request.Text("kind");
    bool hasId = request.Text("id") != null;
    if (request.Text("box") != null)
    {
      if (kind != null || hasId) throw new InspectException("Give either 'box' or 'kind' and 'id', not both.");
      BoundingBox bounds = OverlayLayout.CellBounds(WorldInspector.RequiredBox(request));
      return () => bounds;
    }

    if (kind == null)
    {
      if (hasId) throw new InspectException($"Parameter 'id' needs 'kind': {KnownKinds}.");
      return () => _host.LevelReal.ShownBounds
        ?? throw new InspectException(
          LevelGenStatusMessages.CatalogReason(_host.LevelReal.Problems) ?? "There is no level to show. Generate one first.",
          InspectResponse.Conflict);
    }

    int id = request.RequiredInt("id");
    return () =>
    {
      LilMap map = WorldInspector.RequireWorld(_takeSnapshot()).Map;
      return MapObjectBounds.Of(map, FindObject(map, kind, id))
        ?? throw new InspectException($"'{kind}' {id} has no place in the map.", InspectResponse.Conflict);
    };
  }

  /// <summary>
  /// Finds a map object, with the same kinds and ids as the route <c>map/object</c>.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="kind">Kind.</param>
  /// <param name="id">Id; position in the list, counted from 1, for pieces.</param>
  /// <returns>Object.</returns>
  /// <exception cref="InspectException">Unknown kind; no such object, or it was removed.</exception>
  internal static object FindObject(LilMap map, string kind, int id)
  {
    object? found = WorldInspector.NormalizeKind(kind) switch
    {
      "spaces" => FindLive(map.Spaces, id),
      "areas" => FindLive(map.Areas, id),
      "openings" => FindLive(map.Openings, id),
      "features" => FindLive(map.Features, id),
      "passages" => FindLive(map.Passages, id),
      "portals" => FindLive(map.Portals, id),
      "entities" => FindLive(map.Entities, id),
      "objectlinks" => FindLive(map.ObjectLinks, id),
      "pieces" => id >= 1 && id <= map.Pieces.Count ? map.Pieces[id - 1] : null,
      _ => throw new InspectException($"Unknown kind '{kind}'. Kinds: {KnownKinds}."),
    };
    return found ?? throw new InspectException($"No {kind} object with id {id}, or it was removed.", InspectResponse.NotFound);
  }

  /// <summary>
  /// Finds an object that was not removed.
  /// </summary>
  /// <typeparam name="T">Type of the object.</typeparam>
  /// <param name="objects">Objects.</param>
  /// <param name="id">Id.</param>
  /// <returns>Object; null when there is none.</returns>
  private static T? FindLive<T>(List<T> objects, int id) where T : class, IMapObject =>
    WorldInspector.FindById(objects, id) is { Removed: false } found ? found : null;

  #endregion
}
