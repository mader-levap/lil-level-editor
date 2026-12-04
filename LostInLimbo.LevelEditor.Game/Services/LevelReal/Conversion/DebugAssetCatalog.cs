using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor draws for the placeholder room's piece and finish keys (UNDERTAKING_03, "Pieces by key").
/// Engine-free: only keys and colours; the shell turns colours into materials.
/// </summary>
/// <remarks>Phase E2 covers face pieces and finishes, E3 openings, E4 entities, lamps and lights.</remarks>
public static class DebugAssetCatalog
{
  #region Keys

  /// <summary>Piece key of a wall face.</summary>
  public const string WallKey = "debug.geo.wall";

  /// <summary>Piece key of a slab face (floor, ceiling, roof).</summary>
  public const string SlabKey = "debug.geo.slab";

  /// <summary>Piece key of a doorway (door frame, no leaf).</summary>
  public const string DoorKey = "debug.geo.door";

  /// <summary>Piece key of a window (frame plus glass).</summary>
  public const string WindowKey = "debug.geo.window";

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

  #endregion

  #region Colours

  /// <summary>Colour of a side without a finish (finish 0, theme default).</summary>
  public static readonly Color NoFinishColor = new(128, 128, 128);

  /// <summary>Colour of anything the catalog does not know: unmistakably an error.</summary>
  public static readonly Color ErrorColor = new(255, 0, 255);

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

  /// <summary>Range of a wall lamp's spot light, metres.</summary>
  public const float SpotLightRange = 5.0f;

  /// <summary>Inner cone angle of a wall lamp's spot light, degrees.</summary>
  public const float SpotLightAngleInner = 20.0f;

  /// <summary>Outer cone angle of a wall lamp's spot light, degrees.</summary>
  public const float SpotLightAngleOuter = 35.0f;

  /// <summary>Intensity of a wall lamp's spot light.</summary>
  public const float SpotLightIntensity = 6.0f;

  /// <summary>Colour of the level's ambient light.</summary>
  public static readonly Color AmbientLightColor = new(255, 255, 255);

  /// <summary>Intensity of the level's ambient light: dark, so the lamps matter.</summary>
  public const float AmbientLightIntensity = 0.1f;

  /// <summary>Emissive intensity of lamp bodies.</summary>
  public const float LampEmissiveIntensity = 2.0f;

  #endregion

  /// <summary>
  /// Whether a piece key is a face piece (wall or slab), drawn as two half-thickness boxes.
  /// </summary>
  /// <param name="pieceKey">Piece asset key.</param>
  /// <returns>True for <see cref="WallKey"/> and <see cref="SlabKey"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieceKey"/> is null.</exception>
  public static bool IsFacePiece(string pieceKey)
  {
    ArgumentNullException.ThrowIfNull(pieceKey);
    return pieceKey == WallKey || pieceKey == SlabKey;
  }

  /// <summary>
  /// Whether a piece key is an opening piece (door or window), drawn as a frame (plus glass for windows).
  /// </summary>
  /// <param name="pieceKey">Piece asset key.</param>
  /// <returns>True for <see cref="DoorKey"/> and <see cref="WindowKey"/>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="pieceKey"/> is null.</exception>
  public static bool IsOpeningPiece(string pieceKey)
  {
    ArgumentNullException.ThrowIfNull(pieceKey);
    return pieceKey == DoorKey || pieceKey == WindowKey;
  }

  /// <summary>
  /// Colour of an opening piece's frame.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns><see cref="DoorFrameColor"/> or <see cref="WindowFrameColor"/>; <see cref="ErrorColor"/> for any other key.</returns>
  public static Color FrameColor(string pieceKey) => pieceKey switch
  {
    DoorKey => DoorFrameColor,
    WindowKey => WindowFrameColor,
    _ => ErrorColor,
  };

  /// <summary>
  /// Colour of an opening piece's bottom member: a door's threshold is lighter than its frame, a window's
  /// sill matches its frame.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns><see cref="ThresholdColor"/> or <see cref="WindowFrameColor"/>; <see cref="ErrorColor"/> for any other key.</returns>
  public static Color SillColor(string pieceKey) => pieceKey switch
  {
    DoorKey => ThresholdColor,
    WindowKey => WindowFrameColor,
    _ => ErrorColor,
  };

  /// <summary>
  /// Whether an opening piece has a glass pane.
  /// </summary>
  /// <param name="pieceKey">Opening piece key.</param>
  /// <returns>True for <see cref="WindowKey"/>.</returns>
  public static bool HasGlass(string pieceKey) => pieceKey == WindowKey;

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
  /// <returns>The entity's colour; <see cref="ErrorColor"/> for an unknown key.</returns>
  public static Color EntityColor(string pieceKey) => EntityColorOrNull(pieceKey) ?? ErrorColor;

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
    _ => null,
  };

  /// <summary>
  /// Colour of a face side by its finish key.
  /// </summary>
  /// <param name="finishKey">Finish key; null or empty for no finish (finish 0).</param>
  /// <returns>The finish's colour, <see cref="NoFinishColor"/> for none, <see cref="ErrorColor"/> for an unknown key.</returns>
  public static Color FinishColor(string? finishKey)
  {
    if (string.IsNullOrEmpty(finishKey)) return NoFinishColor;

    return finishKey switch
    {
      WallpaperFinishKey => WallpaperColor,
      CeilingFinishKey => CeilingColor,
      WoodFloorFinishKey => WoodFloorColor,
      RoofFinishKey => RoofColor,
      FacadeFinishKey => FacadeColor,
      _ => ErrorColor,
    };
  }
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

  /// <summary>Wall lamp: spot light along its facing (local +Y).</summary>
  Wall,
}
