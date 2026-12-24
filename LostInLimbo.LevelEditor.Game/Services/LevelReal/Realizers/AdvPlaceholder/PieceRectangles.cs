using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Collects the visible sides of panels, half panels and fillers as rectangles: those that aren't marked in
/// <see cref="LilPiece.HiddenSides"/>. Engine-free.
/// </summary>
/// <remarks>
/// Only the large sides of panels are drawn. Where a narrow one can be seen, at the end of a wall or around an opening, the map
/// has half panels for it.
/// </remarks>
public static class PieceRectangles
{
  /// <summary>
  /// Adds a piece: the two large sides of a panel, the surface of a half panel, or the six sides of a filler, each in its
  /// material.
  /// </summary>
  /// <param name="target">Receives the rectangles.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="surface">Its data.</param>
  /// <returns>False, with nothing added, when the piece can't be drawn as rectangles (see <see cref="BoxSides.CanConvert"/>).</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static bool TryAdd(ChunkRectangles target, LilPiece piece, SurfacePieceData surface)
  {
    ArgumentNullException.ThrowIfNull(target);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(surface);
    switch (surface.Kind)
    {
      case EnThmAssetKind.Panel:
        PanelBoxes boxes = PanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
        if (!BoxSides.CanConvert(boxes.Back) || !BoxSides.CanConvert(boxes.Front)) return false;
        AddVisible(boxes.Back, surface.Material0, EnPieceSides.MinY);
        AddVisible(boxes.Front, surface.Material1, EnPieceSides.MaxY);
        return true;

      case EnThmAssetKind.HalfPanel:
        LevelBox thin = HalfPanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale, standOut: 0.0f);
        if (!BoxSides.CanConvert(thin)) return false;
        AddVisible(thin, surface.Material0, EnPieceSides.MaxY);
        return true;

      default:
        LevelBox box = FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
        if (!BoxSides.CanConvert(box)) return false;
        AddVisible(box, surface.Material0, EnPieceSides.MinX);
        AddVisible(box, surface.Material0, EnPieceSides.MaxX);
        AddVisible(box, surface.Material1, EnPieceSides.MinY);
        AddVisible(box, surface.Material1, EnPieceSides.MaxY);
        AddVisible(box, surface.Material2, EnPieceSides.MinZ);
        AddVisible(box, surface.Material2, EnPieceSides.MaxZ);
        return true;
    }

    void AddVisible(LevelBox box, string materialKey, EnPieceSides side)
    {
      if ((piece.HiddenSides & side) == 0) target.Add(materialKey, box, side);
    }
  }
}
