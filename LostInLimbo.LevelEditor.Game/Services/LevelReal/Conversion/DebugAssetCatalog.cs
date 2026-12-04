using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor draws for the placeholder room's piece and finish keys (UNDERTAKING_03, "Pieces by key").
/// Engine-free: only keys and colours; the shell turns colours into materials.
/// </summary>
/// <remarks>Phase E2 covers face pieces and finishes, E3 openings; E4 adds entities and lights.</remarks>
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
