using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelGen.Data.Result.Map;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;

/// <summary>
/// Turns level pieces into Stride entities: decides what each piece key looks like. Everything else (syncing with
/// generation, the Level → Space → Chunk hierarchy, partial redraws, the debug overlay, camera framing, the error box
/// of unknown keys) is done by <see cref="LevelRealService"/>, the same for every realizer.
/// </summary>
/// <remarks>Each realizer lives in its own folder under <c>Realizers/</c> and is listed in <see cref="LevelRealizers"/>.</remarks>
public interface ILevelRealizer
{
  /// <summary>
  /// Name shown to the user (view toolbar), also used in the log and to save the choice. Unique among the realizers,
  /// ignoring case, and always the same.
  /// </summary>
  string Name { get; }

  /// <summary>
  /// Whether it draws walls as whole boxes, also their hidden sides. Otherwise they are surfaces with nothing in between, and only sides
  /// that aren't hidden are drawn. Always the same.
  /// </summary>
  bool DrawsWholeWalls { get; }

  /// <summary>
  /// Whether it draws levels made from a theme catalog. The view toolbar offers a realizer only for these, and it gets no others.
  /// Always the same answer for the same id.
  /// </summary>
  /// <param name="catalogId">
  /// Id of the level's catalog (<c>ThmAssets.Id</c>), upper and lower case make no difference. May be one the editor doesn't know;
  /// empty for a level without a catalog or a catalog without an id.
  /// </param>
  /// <returns>True when it does.</returns>
  bool Draws(string catalogId);

  /// <summary>
  /// Draws one piece under <see cref="RealizerContext.LayerEntity"/>, spawning through the context so its bounds
  /// are kept. Must not touch the context when the piece is not drawn. Never called for the pieces of points of interest
  /// (<see cref="PoiMarkers"/>), which the debug overlay draws.
  /// </summary>
  /// <param name="context">The context of the piece's layer.</param>
  /// <param name="map">The map.</param>
  /// <param name="pieceIndex">Index of the piece in <c>map.Pieces</c> (for messages).</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">The piece's asset key, resolved from the string table.</param>
  /// <returns>Drawn (with its kind), broken (with the problem) or unknown key.</returns>
  PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key);

  /// <summary>
  /// Called once for every layer of every chunk drawn, after <see cref="RealizePiece"/> got all its pieces, also when none could be
  /// drawn. For what is drawn per layer instead of per piece. Must not touch the context when there is nothing to spawn.
  /// </summary>
  /// <param name="context">The layer's context, the same as for its pieces.</param>
  void FinishLayer(RealizerContext context);

  /// <summary>
  /// Called at the end of every draw, after the pieces and the debug overlay. For level-wide entities such as
  /// lighting.
  /// </summary>
  /// <param name="root">The <c>Level</c> root entity; null when nothing was ever drawn.</param>
  /// <param name="hasPieces">Whether any chunk entity is shown.</param>
  void FinishDraw(Entity? root, bool hasPieces);

  /// <summary>
  /// Called when the service cleared the level: everything under the root is already detached, so the realizer
  /// only drops its references.
  /// </summary>
  void Clear();
}
