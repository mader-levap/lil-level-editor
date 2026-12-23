using System.Collections.Generic;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Realizer of the placeholder room's <c>debug.*</c> keys that builds walls, slabs and fillers as production will
/// (UNDERTAKING_03b): flat rectangles instead of boxes, only for the sides that can be seen, all of one surface in one chunk
/// drawn together. Each surface has a pattern (<see cref="SurfacePatterns"/>). Stairs, ladders, doors and windows are drawn the same way.
/// </summary>
/// <remarks>
/// Everything else (glass, entities, lights) is left to a <see cref="PlaceholderRealizer"/>, and so is whatever isn't
/// aligned with the world's axes, since rectangles only face along them.
/// </remarks>
public sealed class AdvPlaceholderRealizer : ILevelRealizer
{
  /// <summary>Draws everything that isn't made of rectangles.</summary>
  private readonly PlaceholderRealizer _placeholder = new();

  /// <summary>Chunk that <see cref="_rectangles"/> belongs to; null when nothing is collected.</summary>
  private RealizerContext? _context;

  /// <summary>Rectangles of the chunk being drawn; null when nothing is collected.</summary>
  private ChunkRectangles? _rectangles;

  /// <inheritdoc />
  public string Name => "Advanced placeholder";

  /// <inheritdoc />
  public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
  {
    if (DebugAssetCatalog.IsFacePiece(key))
    {
      if (!FacePieceReader.TryRead(map, piece, out FacePieceData? face, out string? problem)) return PieceRealization.Broken(problem);
      if (PieceRectangles.TryAddFace(RectanglesOf(context), piece, face)) return PieceRealization.Drawn(PlaceholderRealizer.FaceKind);
    }
    else if (DebugAssetCatalog.IsFillerPiece(key))
    {
      if (!FillerPieceReader.TryRead(map, piece, out FillerPieceData? filler, out string? problem)) return PieceRealization.Broken(problem);
      if (PieceRectangles.TryAddFiller(RectanglesOf(context), piece, filler)) return PieceRealization.Drawn(PlaceholderRealizer.FillerKind);
    }
    else if (DebugAssetCatalog.IsOpeningPiece(key))
    {
      if (!OpeningPieceReader.TryRead(map, piece, out OpeningPieceData? opening, out string? problem)) return PieceRealization.Broken(problem);
      if (OpeningRectangles.TryAdd(RectanglesOf(context), piece, key, opening))
      {
        if (DebugAssetCatalog.HasGlass(key)) PlaceholderRealizer.SpawnGlass(context, context.ChunkEntity, $"{key} #{opening.OpeningId}", key, piece, opening);
        return PieceRealization.Drawn(PlaceholderRealizer.OpeningKind);
      }
    }
    else if (DebugAssetCatalog.IsFeaturePiece(key))
    {
      if (!PlaceholderRealizer.TryReadFeature(map, piece, key, out _, out string? problem)) return PieceRealization.Broken(problem);
      if (FeatureRectangles.TryAdd(RectanglesOf(context), piece, key)) return PieceRealization.Drawn(PlaceholderRealizer.FeatureKind);
    }

    return _placeholder.RealizePiece(context, map, pieceIndex, piece, key);
  }

  /// <inheritdoc />
  /// <remarks>Spawns one instanced group per surface.</remarks>
  public void FinishChunk(RealizerContext context)
  {
    ChunkRectangles rectangles = RectanglesOf(context);
    Forget(); // First, so they are gone also when spawning fails.
    foreach ((string surfaceKey, List<LevelRectangle> group) in rectangles.BySurface)
    {
      string name = surfaceKey.Length > 0 ? surfaceKey : "(no finish)";
      SurfacePattern pattern = SurfacePatterns.Of(surfaceKey);
      context.SpawnRectangles(context.ChunkEntity, name, group,
                              context.Materials.GetTextured(pattern.File, pattern.SizeMetres, SurfacePatterns.TintOf(surfaceKey), pattern.LineSpacing));
    }
    _placeholder.FinishChunk(context);
  }

  /// <inheritdoc />
  public void FinishDraw(Entity? root, bool hasPieces) => _placeholder.FinishDraw(root, hasPieces);

  /// <inheritdoc />
  public void Clear()
  {
    Forget();
    _placeholder.Clear();
  }

  /// <summary>
  /// Gets the rectangles collected for a chunk. Those of any other chunk are dropped: its drawing was broken off by an
  /// exception.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <returns>The chunk's rectangles so far.</returns>
  private ChunkRectangles RectanglesOf(RealizerContext context)
  {
    if (_rectangles != null && ReferenceEquals(_context, context)) return _rectangles;
    _context = context;
    return _rectangles = new ChunkRectangles();
  }

  /// <summary>Drops the collected rectangles.</summary>
  private void Forget()
  {
    _context = null;
    _rectangles = null;
  }
}
