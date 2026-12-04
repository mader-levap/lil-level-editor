using System;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor draws for the placeholder room's piece and finish keys (UNDERTAKING_03, "Pieces by key").
/// Engine-free: only keys and colours; the shell turns colours into materials.
/// </summary>
/// <remarks>Phase E2 covers face pieces and finishes; E3/E4 add openings, entities and lights.</remarks>
public static class DebugAssetCatalog
{
  #region Keys

  /// <summary>Piece key of a wall face.</summary>
  public const string WallKey = "debug.geo.wall";

  /// <summary>Piece key of a slab face (floor, ceiling, roof).</summary>
  public const string SlabKey = "debug.geo.slab";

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
