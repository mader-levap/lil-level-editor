using System;
using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// What the editor draws for the placeholder room's piece and finish keys (UNDERTAKING_03, "Pieces by key").
/// Engine-free: only keys and colours; the shell turns colours into materials.
/// </summary>
/// <remarks>
/// Phase E2 covers face pieces and finishes, E3 openings, E4 entities, lamps and lights; UNDERTAKING_03a S2 the
/// bookcase, books and vases; G1 the thick wall and small pictures.
/// Besides the fixed finish keys, <see cref="CustomFinishPrefix"/> followed by a <c>#rrggbb</c> colour gives any colour
/// (used by the library's picture tool, so its maps look like its pictures).
/// </remarks>
public static class DebugAssetCatalog
{
  #region Keys

  /// <summary>Piece key of a wall face.</summary>
  public const string WallKey = "debug.geo.wall";

  /// <summary>Piece key of a thick wall face (the placeholder room's one 0.5 m outer wall, UNDERTAKING_03a G1).</summary>
  public const string ThickWallKey = "debug.geo.wall.thick";

  /// <summary>Piece key of a slab face (floor, ceiling, roof).</summary>
  public const string SlabKey = "debug.geo.slab";

  /// <summary>Piece key of a doorway (door frame, no leaf).</summary>
  public const string DoorKey = "debug.geo.door";

  /// <summary>Piece key of a window (frame plus glass).</summary>
  public const string WindowKey = "debug.geo.window";

  /// <summary>Piece key of the left part of a wide window: joined to its neighbour at max U.</summary>
  public const string WindowLeftKey = "debug.geo.window.left";

  /// <summary>Piece key of a middle part of a wide window: joined to its neighbours at min and max U.</summary>
  public const string WindowMiddleKey = "debug.geo.window.middle";

  /// <summary>Piece key of the right part of a wide window: joined to its neighbour at min U.</summary>
  public const string WindowRightKey = "debug.geo.window.right";

  /// <summary>Piece key of a notch filler whose three finishes are equal: a plain single-material box.</summary>
  public const string FillerKey = "debug.geo.filler";

  /// <summary>Piece key of a notch filler whose finishes differ per axis: a box with one material per axis.</summary>
  public const string Filler3Key = "debug.geo.filler3";

  /// <summary>Entity key of the start spawn.</summary>
  public const string SpawnKey = "debug.ent.spawn.start";

  /// <summary>Entity key of a standing lamp.</summary>
  public const string StandingLampKey = "debug.ent.lamp.standing";

  /// <summary>Entity key of a ceiling lamp.</summary>
  public const string CeilingLampKey = "debug.ent.lamp.ceiling";

  /// <summary>Entity key of a wall lamp.</summary>
  public const string WallLampKey = "debug.ent.lamp.wall";

  /// <summary>Entity key of a chair.</summary>
  public const string ChairKey = "debug.ent.chair";

  /// <summary>Entity key of a table.</summary>
  public const string TableKey = "debug.ent.table";

  /// <summary>Entity key of a wardrobe.</summary>
  public const string WardrobeKey = "debug.ent.wardrobe";

  /// <summary>Entity key of a carpet.</summary>
  public const string CarpetKey = "debug.ent.carpet";

  /// <summary>Entity key of a painting.</summary>
  public const string PaintingKey = "debug.ent.painting";

  /// <summary>Entity key of a wall clock.</summary>
  public const string WallClockKey = "debug.ent.wallclock";

  /// <summary>Entity key of a bookcase (drawn as an open shelf, see <see cref="ShelfLayout"/>).</summary>
  public const string BookcaseKey = "debug.ent.bookcase";

  /// <summary>Entity key of a book (carried by a table or a bookcase).</summary>
  public const string BookKey = "debug.ent.book";

  /// <summary>Entity key of a vase (carried by a table or a bookcase top).</summary>
  public const string VaseKey = "debug.ent.vase";

  /// <summary>Piece key of a small picture, hung in groups on one wall face (UNDERTAKING_03a G1).</summary>
  public const string PictureKey = "debug.ent.picture";

  /// <summary>Feature key of a straight staircase (drawn as steps, see <see cref="StairsLayout"/>).</summary>
  public const string StairsStraightKey = "debug.feat.stairs.straight";

  /// <summary>Feature key of a ladder (drawn as rails and rungs, see <see cref="LadderLayout"/>).</summary>
  public const string LadderKey = "debug.feat.ladder";

  /// <summary>Finish key of interior walls.</summary>
  public const string WallpaperFinishKey = "debug.fin.wallpaper";

  /// <summary>Finish key of ceilings.</summary>
  public const string CeilingFinishKey = "debug.fin.ceiling";

  /// <summary>Finish key of wooden floors.</summary>
  public const string WoodFloorFinishKey = "debug.fin.floor.wood";

  /// <summary>Finish key of roofs.</summary>
  public const string RoofFinishKey = "debug.fin.roof";

  /// <summary>Finish key of exterior walls.</summary>
  public const string FacadeFinishKey = "debug.fin.facade";

  /// <summary>Finish key of the fundament: a floor's underside with outside below it.</summary>
  public const string FundamentFinishKey = "debug.fin.fundament";

  /// <summary>
  /// Start of a custom finish key: followed by exactly <c>#rrggbb</c> (hex digits in either case), for example
  /// <c>debug.fin.custom.#c3cad3</c>. Anything else after it is an unknown finish.
  /// </summary>
  public const string CustomFinishPrefix = "debug.fin.custom.";

  /// <summary>Length of a custom finish colour, <c>#rrggbb</c>.</summary>
  private const int CustomColorLength = 7;

  /// <summary>Hex digits per colour channel.</summary>
  private const int HexDigitsPerChannel = 2;

  #endregion

  #region Colours

  /// <summary>Colour of a side without a finish (finish 0, theme default).</summary>
  public static readonly Color NoFinishColor = new(128, 128, 128);

  /// <summary>Colour of <see cref="WallpaperFinishKey"/>: beige.</summary>
  public static readonly Color WallpaperColor = new(205, 190, 150);

  /// <summary>Colour of <see cref="CeilingFinishKey"/>: off-white.</summary>
  public static readonly Color CeilingColor = new(235, 235, 230);

  /// <summary>Colour of <see cref="WoodFloorFinishKey"/>: wood brown.</summary>
  public static readonly Color WoodFloorColor = new(150, 105, 65);

  /// <summary>Colour of <see cref="RoofFinishKey"/>: red-brown.</summary>
  public static readonly Color RoofColor = new(140, 60, 45);

  /// <summary>Colour of <see cref="FacadeFinishKey"/>: stone.</summary>
  public static readonly Color FacadeColor = new(170, 160, 145);

  /// <summary>Colour of <see cref="FundamentFinishKey"/>: teal green (#3f8f7f), apart from walls, floors and roofs.</summary>
  public static readonly Color FundamentColor = new(63, 143, 127);

  /// <summary>Colour of door frames: dark wood brown.</summary>
  public static readonly Color DoorFrameColor = new(90, 60, 35);

  /// <summary>Colour of door thresholds: slightly lighter than <see cref="DoorFrameColor"/>.</summary>
  public static readonly Color ThresholdColor = new(125, 90, 58);

  /// <summary>Colour of window frames: light grey.</summary>
  public static readonly Color WindowFrameColor = new(200, 200, 200);

  /// <summary>Colour of window glass: light blue (drawn translucent).</summary>
  public static readonly Color GlassColor = new(160, 200, 235);

  /// <summary>Colour of the spawn marker: bright green.</summary>
  public static readonly Color SpawnColor = new(60, 220, 60);

  /// <summary>Colour of lamp bodies: warm yellow (emissive).</summary>
  public static readonly Color LampColor = new(255, 210, 120);

  /// <summary>Colour of chairs: orange.</summary>
  public static readonly Color ChairColor = new(240, 140, 40);

  /// <summary>Colour of tables: brown.</summary>
  public static readonly Color TableColor = new(150, 100, 55);

  /// <summary>Colour of wardrobes: dark brown.</summary>
  public static readonly Color WardrobeColor = new(80, 50, 28);

  /// <summary>Colour of carpets: deep red.</summary>
  public static readonly Color CarpetColor = new(140, 20, 30);

  /// <summary>Colour of paintings: blue.</summary>
  public static readonly Color PaintingColor = new(50, 90, 200);

  /// <summary>Colour of wall clocks: white.</summary>
  public static readonly Color WallClockColor = new(240, 240, 240);

  /// <summary>Colour of bookcases: pale tan.</summary>
  public static readonly Color BookcaseColor = new(220, 200, 160);

  /// <summary>Colour of books: teal.</summary>
  public static readonly Color BookColor = new(0, 150, 140);

  /// <summary>Colour of vases: lavender.</summary>
  public static readonly Color VaseColor = new(180, 160, 230);

  /// <summary>Colour of small pictures: deep purple (unlike the overlay's reservation pink and the lavender vase).</summary>
  public static readonly Color PictureColor = new(120, 40, 160);

  /// <summary>Colour of <see cref="StairsStraightKey"/>: stone grey.</summary>
  public static readonly Color StairsColor = new(150, 150, 150);

  /// <summary>Colour of <see cref="LadderKey"/>: steel grey.</summary>
  public static readonly Color LadderColor = new(110, 120, 135);

  /// <summary>Brightness of a facing tab relative to its entity's colour.</summary>
  public const float FacingTabBrightness = 0.4f;

  #endregion

  #region Lights

  /// <summary>Colour of lamp lights: warm white.</summary>
  public static readonly Color LampLightColor = new(255, 214, 170);

  /// <summary>Radius of a lamp's point light, metres.</summary>
  public const float PointLightRadius = 4.0f;

  /// <summary>Intensity of a lamp's point light.</summary>
  public const float PointLightIntensity = 3.0f;

  /// <summary>Colour of the level's ambient light.</summary>
  public static readonly Color AmbientLightColor = new(255, 255, 255);

  /// <summary>Intensity of the level's ambient light: dark, so the lamps matter.</summary>
  public const float AmbientLightIntensity = 0.1f;

  #endregion

  /// <summary>
  /// Whether a piece key is a face piece (wall or slab), drawn as two half-thickness boxes. The thickness comes from
  /// the face's boundary type, so a thick wall looks like a wall, only deeper.
  /// </summary>
  /// <param name="pieceKey">Piece asset key.</param>
  /// <returns>True for <see cref="WallKey"/>, <see cref="ThickWallKey"/> and <see cref="SlabKey"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieceKey"/> is null.</exception>
  public static bool IsFacePiece(string pieceKey)
  {
    ArgumentNullException.ThrowIfNull(pieceKey);
    return pieceKey is WallKey or ThickWallKey or SlabKey;
  }

  /// <summary>
  /// Whether a piece key is an opening piece (door or window), drawn as a frame (plus glass for windows).
  /// </summary>
  /// <param name="pieceKey">Piece asset key.</param>
  /// <returns>True for <see cref="DoorKey"/> and every window key (a lone window or a part of a wide one).</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieceKey"/> is null.</exception>
  public static bool IsOpeningPiece(string pieceKey)
  {
    ArgumentNullException.ThrowIfNull(pieceKey);
    return pieceKey == DoorKey || IsWindow(pieceKey);
  }

  /// <summary>
  /// Whether a piece key is a notch filler (a box closing the gap where panels meet).
  /// </summary>
  /// <param name="pieceKey">Piece key.</param>
  /// <returns>True for <see cref="FillerKey"/> and <see cref="Filler3Key"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieceKey"/> is null.</exception>
  public static bool IsFillerPiece(string pieceKey)
  {
    ArgumentNullException.ThrowIfNull(pieceKey);
    return pieceKey is FillerKey or Filler3Key;
  }

  /// <summary>
  /// Whether a piece key is a feature the placeholder draws: a straight staircase or a ladder. Other stair shapes
  /// (<c>debug.feat.stairs.uturn</c>, <c>.spiral</c>) are not emitted by the placeholder and stay unknown.
  /// </summary>
  /// <param name="pieceKey">Piece key.</param>
  /// <returns>True for <see cref="StairsStraightKey"/> and <see cref="LadderKey"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieceKey"/> is null.</exception>
  public static bool IsFeaturePiece(string pieceKey)
  {
    ArgumentNullException.ThrowIfNull(pieceKey);
    return pieceKey is StairsStraightKey or LadderKey;
  }

  /// <summary>
  /// Whether a feature key is a staircase (drawn as steps); otherwise it is a ladder.
  /// </summary>
  /// <param name="pieceKey">Feature key.</param>
  /// <returns>True for <see cref="StairsStraightKey"/>.</returns>
  public static bool IsStairs(string pieceKey) => pieceKey == StairsStraightKey;

  /// <summary>
  /// Colour of a feature piece.
  /// </summary>
  /// <param name="pieceKey">Feature key.</param>
  /// <returns><see cref="StairsColor"/> or <see cref="LadderColor"/>; <see cref="LevelRealColors.Error"/> for any other key.</returns>
  public static Color FeatureColor(string pieceKey) => pieceKey switch
  {
    StairsStraightKey => StairsColor,
    LadderKey => LadderColor,
    _ => LevelRealColors.Error,
  };

  /// <summary>
  /// Whether a notch filler key needs one material per axis (its finishes differ).
  /// </summary>
  /// <param name="pieceKey">Piece key.</param>
  /// <returns>True for <see cref="Filler3Key"/>.</returns>
  public static bool IsThreeFinishFiller(string pieceKey) => pieceKey == Filler3Key;

  /// <summary>
  /// Whether a piece key is a window: a lone one or a part of a wide window (joined openings).
  /// </summary>
  /// <param name="pieceKey">Piece key.</param>
  /// <returns>True for <see cref="WindowKey"/>, <see cref="WindowLeftKey"/>, <see cref="WindowMiddleKey"/> and <see cref="WindowRightKey"/>.</returns>
  private static bool IsWindow(string pieceKey) =>
    pieceKey is WindowKey or WindowLeftKey or WindowMiddleKey or WindowRightKey;

  /// <summary>
  /// Sides at which an opening piece is joined to a neighbouring part of the same wide opening. The library
  /// resolves the joins (object links) into the piece key; the editor only reads the key.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns>The joined sides; <see cref="EnJoinedSides.None"/> for a lone window, a door or any other key.</returns>
  public static EnJoinedSides JoinedSides(string pieceKey) => pieceKey switch
  {
    WindowLeftKey => EnJoinedSides.MaxU,
    WindowMiddleKey => EnJoinedSides.MinU | EnJoinedSides.MaxU,
    WindowRightKey => EnJoinedSides.MinU,
    _ => EnJoinedSides.None,
  };

  /// <summary>
  /// Colour of an opening piece's frame.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns><see cref="DoorFrameColor"/> or <see cref="WindowFrameColor"/>; <see cref="LevelRealColors.Error"/> for any other key.</returns>
  public static Color FrameColor(string pieceKey) => pieceKey switch
  {
    DoorKey => DoorFrameColor,
    _ when IsWindow(pieceKey) => WindowFrameColor,
    _ => LevelRealColors.Error,
  };

  /// <summary>
  /// Colour of an opening piece's bottom member: a door's threshold is lighter than its frame, a window's
  /// sill matches its frame.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns><see cref="ThresholdColor"/> or <see cref="WindowFrameColor"/>; <see cref="LevelRealColors.Error"/> for any other key.</returns>
  public static Color SillColor(string pieceKey) => pieceKey switch
  {
    DoorKey => ThresholdColor,
    _ when IsWindow(pieceKey) => WindowFrameColor,
    _ => LevelRealColors.Error,
  };

  /// <summary>
  /// Whether an opening piece has a glass pane.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns>True for every window key.</returns>
  public static bool HasGlass(string pieceKey) => IsWindow(pieceKey);

  /// <summary>
  /// Whether a piece key is the start spawn, drawn as a capsule plus an arrow.
  /// </summary>
  /// <param name="pieceKey">Piece key.</param>
  /// <returns>True for <see cref="SpawnKey"/>.</returns>
  public static bool IsSpawn(string pieceKey) => pieceKey == SpawnKey;

  /// <summary>
  /// Whether a piece key is a known entity (spawn, lamp, furniture or wall item).
  /// </summary>
  /// <param name="pieceKey">Piece key.</param>
  /// <returns>True for every entity key in the catalog.</returns>
  public static bool IsKnownEntity(string pieceKey) => EntityColorOrNull(pieceKey) != null;

  /// <summary>
  /// Colour of an entity by its key.
  /// </summary>
  /// <param name="pieceKey">Entity key.</param>
  /// <returns>The entity's colour; <see cref="LevelRealColors.Error"/> for an unknown key.</returns>
  public static Color EntityColor(string pieceKey) => EntityColorOrNull(pieceKey) ?? LevelRealColors.Error;

  /// <summary>
  /// Colour of an entity's facing tab: its colour at <see cref="FacingTabBrightness"/>.
  /// </summary>
  /// <param name="pieceKey">Entity key.</param>
  /// <returns>The darker colour; alpha kept.</returns>
  public static Color FacingTabColor(string pieceKey)
  {
    Color color = EntityColor(pieceKey);
    return new Color(
      (byte)MathF.Round(color.R * FacingTabBrightness),
      (byte)MathF.Round(color.G * FacingTabBrightness),
      (byte)MathF.Round(color.B * FacingTabBrightness),
      color.A);
  }

  /// <summary>
  /// Whether an entity box gets a facing tab on its local +Y face. The carpet lies flat and the spawn
  /// marker shows its facing with its arrow.
  /// </summary>
  /// <param name="pieceKey">Entity key.</param>
  /// <returns>False for the carpet and the spawn; true otherwise.</returns>
  public static bool HasFacingTab(string pieceKey) => pieceKey != CarpetKey && pieceKey != SpawnKey;

  /// <summary>
  /// Kind of lamp an entity key is.
  /// </summary>
  /// <param name="pieceKey">Entity key.</param>
  /// <returns>The lamp kind; <see cref="EnLampKind.None"/> for anything else.</returns>
  public static EnLampKind LampKind(string pieceKey) => pieceKey switch
  {
    StandingLampKey => EnLampKind.Standing,
    CeilingLampKey => EnLampKind.Ceiling,
    WallLampKey => EnLampKind.Wall,
    _ => EnLampKind.None,
  };

  /// <summary>
  /// Colour of a known entity key.
  /// </summary>
  /// <param name="pieceKey">Entity key.</param>
  /// <returns>The colour; null for an unknown key.</returns>
  private static Color? EntityColorOrNull(string pieceKey) => pieceKey switch
  {
    SpawnKey => SpawnColor,
    StandingLampKey or CeilingLampKey or WallLampKey => LampColor,
    ChairKey => ChairColor,
    TableKey => TableColor,
    WardrobeKey => WardrobeColor,
    CarpetKey => CarpetColor,
    PaintingKey => PaintingColor,
    WallClockKey => WallClockColor,
    BookcaseKey => BookcaseColor,
    BookKey => BookColor,
    VaseKey => VaseColor,
    PictureKey => PictureColor,
    _ => null,
  };

  /// <summary>
  /// Colour of a face side by its finish key.
  /// </summary>
  /// <param name="finishKey">Finish key; null or empty for no finish (finish 0).</param>
  /// <returns>
  /// The finish's colour, the colour of a valid custom key (<see cref="CustomFinishPrefix"/>), <see cref="NoFinishColor"/>
  /// for none, <see cref="LevelRealColors.Error"/> for an unknown key.
  /// </returns>
  public static Color FinishColor(string? finishKey)
  {
    if (string.IsNullOrEmpty(finishKey)) return NoFinishColor;
    if (finishKey.StartsWith(CustomFinishPrefix, StringComparison.Ordinal))
      return TryParseCustomColor(finishKey.Substring(CustomFinishPrefix.Length), out Color custom) ? custom : LevelRealColors.Error;

    return finishKey switch
    {
      WallpaperFinishKey => WallpaperColor,
      CeilingFinishKey => CeilingColor,
      WoodFloorFinishKey => WoodFloorColor,
      RoofFinishKey => RoofColor,
      FacadeFinishKey => FacadeColor,
      FundamentFinishKey => FundamentColor,
      _ => LevelRealColors.Error,
    };
  }

  /// <summary>
  /// Reads the colour of a custom finish key.
  /// </summary>
  /// <param name="hex">What follows <see cref="CustomFinishPrefix"/>: exactly <c>#rrggbb</c>, hex digits in either case.</param>
  /// <param name="color">The opaque colour; default when the text is not such a colour.</param>
  /// <returns>True for a valid colour.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="hex"/> is null.</exception>
  public static bool TryParseCustomColor(string hex, out Color color)
  {
    ArgumentNullException.ThrowIfNull(hex);
    color = default;
    if (hex.Length != CustomColorLength || hex[0] != '#') return false;
    for (int index = 1; index < hex.Length; index++)
    {
      if (!char.IsAsciiHexDigit(hex[index])) return false;
    }

    color = new Color(Channel(hex, 1), Channel(hex, 1 + HexDigitsPerChannel), Channel(hex, 1 + 2 * HexDigitsPerChannel));
    return true;
  }

  /// <summary>
  /// One colour channel of checked <c>#rrggbb</c> text.
  /// </summary>
  /// <param name="hex">The text; its digits are known to be hex.</param>
  /// <param name="start">Index of the channel's first digit.</param>
  /// <returns>The channel.</returns>
  private static byte Channel(string hex, int start) =>
    byte.Parse(hex.AsSpan(start, HexDigitsPerChannel), System.Globalization.NumberStyles.AllowHexSpecifier, System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// Sides of an opening piece at which it is joined to a neighbouring part of the same wide opening (along U).
/// </summary>
[Flags]
public enum EnJoinedSides
{
  /// <summary>Not joined: a lone opening.</summary>
  None = 0,

  /// <summary>Joined at min U (the panel's local −X edge).</summary>
  MinU = 1,

  /// <summary>Joined at max U (the panel's local +X edge).</summary>
  MaxU = 2,
}

/// <summary>
/// Kind of lamp, deciding its light.
/// </summary>
public enum EnLampKind
{
  /// <summary>Not a lamp.</summary>
  None,

  /// <summary>Standing lamp: point light near the top of its box.</summary>
  Standing,

  /// <summary>Ceiling lamp: point light just under its box.</summary>
  Ceiling,

  /// <summary>Wall lamp: point light just in front of its facing side (local +Y).</summary>
  Wall,
}
