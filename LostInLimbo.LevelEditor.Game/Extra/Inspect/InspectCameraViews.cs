using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Answers from where a map object can be seen. Only reads the world, so it may run on any thread.
/// </summary>
/// <param name="Kind">Kind of the object, as asked for.</param>
/// <param name="Id">Its id.</param>
/// <param name="Limit">Largest number of views.</param>
public sealed record InspectCameraViews(string Kind, int Id, int Limit)
{
  /// <summary>Kinds of map objects that are looked at from outside.</summary>
  public const string KnownKinds = EntitiesKind + ", " + OpeningsKind + ", " + FeaturesKind;

  /// <summary>Number of views unless asked otherwise.</summary>
  public const int DefaultLimit = 3;

  /// <summary>Largest number of views: they are at least 45° apart.</summary>
  public const int MaxLimit = 8;

  /// <summary>Kinds, as in <c>map/objects</c>.</summary>
  private const string EntitiesKind = "entities", OpeningsKind = "openings", FeaturesKind = "features", PiecesKind = "pieces";

  /// <summary>Decimals of positions in meters, of angles in degrees, and of shares in an answer.</summary>
  private const int PositionDecimals = 3, AngleDecimals = 1, ShareDecimals = 2;

  /// <summary>
  /// What a piece belongs to.
  /// </summary>
  /// <param name="Kind">Kind of the map object; <see cref="PiecesKind"/> for a wall, floor and the like.</param>
  /// <param name="Id">Id of the map object; null for pieces.</param>
  /// <param name="PieceKey">Asset key of the pieces; null for a map object, whose pieces may have different ones.</param>
  private readonly record struct Owner(string Kind, int? Id, string? PieceKey);

  /// <summary>
  /// Reads what is asked for.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Query.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
  /// <exception cref="InspectException">Bad parameter.</exception>
  public static InspectCameraViews Read(InspectRequest request)
  {
    ArgumentNullException.ThrowIfNull(request);
    string asked = request.Text("kind") ?? throw new InspectException($"Parameter 'kind' is required: {KnownKinds}.");
    string kind = WorldInspector.NormalizeKind(asked);
    if (kind is not (EntitiesKind or OpeningsKind or FeaturesKind))
    {
      throw new InspectException($"There are no views of kind '{asked}'. Kinds: {KnownKinds}. '{InspectCameraCommands.FrameRoute}' shows " +
                                 $"other things from outside; '{InspectCameraCommands.SetRoute}' puts the camera into a room.");
    }
    int id = request.RequiredInt("id");
    int limit = request.Int("limit", DefaultLimit);
    if (limit is < 1 or > MaxLimit)
      throw new InspectException(string.Create(CultureInfo.InvariantCulture, $"Parameter 'limit' must be from 1 to {MaxLimit}, got {limit}."));
    return new InspectCameraViews(kind, id, limit);
  }

  /// <summary>
  /// Finds the views.
  /// </summary>
  /// <param name="world">World with the object.</param>
  /// <param name="lens">What the main camera takes in.</param>
  /// <returns>Answer.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="InspectException">No such object, or nothing is drawn yet.</exception>
  public DatInspectCameraViews Find(LilWorld world, ViewLens lens)
  {
    ArgumentNullException.ThrowIfNull(world);
    ArgumentNullException.ThrowIfNull(lens);
    LilMap map = world.Map;
    ThmCatalog? catalog = world.Meta.Catalog;
    object mapObject = InspectCameraCommands.FindObject(map, Kind, Id);
    if (map.Pieces.Count == 0) throw new InspectException("Nothing is drawn yet: the generation has not got that far.", InspectResponse.Conflict);
    var self = new Owner(Kind, Id, null);
    LilPiece? drawn = map.Pieces.Find(piece => OwnerOf(map, piece) == self);
    ViewTarget target = mapObject switch
    {
      LilEntity entity => ViewTargets.Of(map, entity, drawn),
      LilOpening opening => ViewTargets.Of(opening),
      LilFeature feature => ViewTargets.Of(map, feature, drawn, drawn == null ? null : catalog?.Assets.Assets.GetValueOrDefault(PieceKeys.Resolve(map, drawn))),
      _ => throw new InvalidOperationException($"Unexpected {mapObject.GetType().Name}."), // Read lets only these kinds through
    };

    // Everything drawn except the object itself, numbered by what it belongs to.
    var openings = new OpeningPieceIndex(map, catalog);
    var owners = new List<Owner>();
    var numbers = new Dictionary<Owner, int>();
    var obstacles = new List<ViewObstacle>();
    for (int index = 0; index < map.Pieces.Count; index++)
    {
      Owner owner = OwnerOf(map, map.Pieces[index]);
      if (owner == self) continue;
      if (!numbers.TryGetValue(owner, out int number))
      {
        number = numbers[owner] = owners.Count;
        owners.Add(owner);
      }
      foreach (LevelBox box in PieceBoxes.Of(map, catalog, openings, index)) obstacles.Add(new ViewObstacle(box, number));
    }

    ViewSearch found = ViewFinder.Find(target, obstacles, lens, Limit);
    return new DatInspectCameraViews(
      new DatInspectCameraTarget(Kind, Id, KeyOf(map, self)),
      found.Views.Select(view => new DatInspectCameraView(
        Round(LevelCoordinates.ToLevelPosition(view.Position)), RoundYaw(view.Yaw), Round(MathUtil.RadiansToDegrees(view.Pitch), AngleDecimals),
        view.Side, Round(view.Visible, ShareDecimals), Round(view.PictureHeight, ShareDecimals), Describe(map, owners, view.HiddenBy))).ToArray(),
      Describe(map, owners, found.HiddenBy));
  }

  /// <summary>
  /// Tells what a piece belongs to.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="piece">Piece.</param>
  /// <returns>Its map object, or its kind of wall, floor and so on.</returns>
  private static Owner OwnerOf(LilMap map, LilPiece piece) => piece.Source.Kind switch
  {
    EnPieceSource.Entity => new Owner(EntitiesKind, piece.Source.Id, null),
    EnPieceSource.Opening => new Owner(OpeningsKind, piece.Source.Id, null),
    EnPieceSource.Feature => new Owner(FeaturesKind, piece.Source.Id, null),
    _ => new Owner(PiecesKind, null, PieceKeys.Resolve(map, piece)),
  };

  /// <summary>
  /// Finds the asset key to name something by.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="owner">Map object, or kind of piece.</param>
  /// <returns>Key; for a map object the one of its type or its first piece. Null when it has none, like a plain hole.</returns>
  private static string? KeyOf(LilMap map, Owner owner)
  {
    if (owner.PieceKey != null) return owner.PieceKey;
    if (owner is { Kind: EntitiesKind, Id: { } id } && WorldInspector.FindById(map.Entities, id) is { } entity
        && EntityTypeReader.TryRead(map, entity.Id, entity.Type, out EntityTypeData? type, out _)) return type.Key; // some have no piece
    return map.Pieces.Find(piece => OwnerOf(map, piece) == owner) is { } first ? PieceKeys.Resolve(map, first) : null;
  }

  /// <summary>
  /// Describes what hides the object.
  /// </summary>
  /// <param name="map">Map.</param>
  /// <param name="owners">Owners by number.</param>
  /// <param name="parts">What hides it.</param>
  /// <returns>Entries, in the same order; null when nothing does, so that the answer stays short.</returns>
  private static DatInspectHiding[]? Describe(LilMap map, List<Owner> owners, IReadOnlyList<ViewHiding> parts) => parts.Count == 0
    ? null
    : parts.Select(part => new DatInspectHiding(owners[part.Owner].Kind, owners[part.Owner].Id, KeyOf(map, owners[part.Owner]),
                                                Round(part.Share, ShareDecimals))).ToArray();

  /// <summary>Rounds a number for the answer.</summary>
  private static float Round(float value, int decimals) => MathF.Round(value, decimals);

  /// <summary>Rounds a position for the answer.</summary>
  private static NumVector3 Round(NumVector3 position) =>
    new(Round(position.X, PositionDecimals), Round(position.Y, PositionDecimals), Round(position.Z, PositionDecimals));

  /// <summary>Turns a yaw in radians into degrees from 0 to below 360, rounded.</summary>
  private static float RoundYaw(float yaw)
  {
    float degrees = Round(MathUtil.RadiansToDegrees(yaw), AngleDecimals) % 360.0f;
    return degrees < 0.0f ? Round(degrees + 360.0f, AngleDecimals) : degrees;
  }
}
