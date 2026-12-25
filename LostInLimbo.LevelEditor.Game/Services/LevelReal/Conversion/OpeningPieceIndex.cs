using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Tells which opening asset and which of its components a part of a door or window was made from, and on which threshold a door stands. A part's piece only has the
/// key of its own asset; its place, anchor and size are with the asset of the opening's own model. Engine-free, immutable.
/// </summary>
/// <remarks>
/// <para>
/// It looks at all pieces of the map: they are grouped by the chunk of their pivot, and those of one door may lie in two.
/// </para>
/// <para>
/// The opening's own model is found by its piece, not by <see cref="LilOpening.Asset"/>: that may leave the choice to the theme,
/// and a joined or mirrored opening is drawn with another asset than it names.
/// </para>
/// </remarks>
public sealed class OpeningPieceIndex
{
  /// <summary>Assets of the openings' own models, by opening id.</summary>
  private readonly Dictionary<int, ThmAsset> _models = [];

  /// <summary>Thresholds of the openings that have one, by opening id: see <see cref="ThresholdOf"/>.</summary>
  private readonly Dictionary<int, (float Bottom, float MaxY)> _thresholds = [];

  /// <summary>Number of each part among those with the same asset and opening, from 0, by index of its piece.</summary>
  private readonly Dictionary<int, int> _numbers = [];

  /// <summary>
  /// Looks through the pieces of a map once.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="catalog">Catalog of its world; null when it has none, so that no piece is known.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public OpeningPieceIndex(LilMap map, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (catalog == null) return;

    // By index of the key: few keys, many pieces.
    var assets = new ThmAsset?[map.Strings.Count];
    for (int index = 0; index < assets.Length; index++) assets[index] = catalog.Assets.Assets.GetValueOrDefault(map.Strings[index]);

    var counts = new Dictionary<(int OpeningId, int AssetKey), int>();
    for (int index = 0; index < map.Pieces.Count; index++)
    {
      LilPiece piece = map.Pieces[index];
      if (piece.Source.Kind != EnPieceSource.Opening || piece.AssetKey < 0 || piece.AssetKey >= assets.Length) continue;
      if (assets[piece.AssetKey] is not { } asset) continue;
      if (asset.Kind == EnThmAssetKind.Opening) _models.TryAdd(piece.Source.Id, asset);
      if (asset.Kind == EnThmAssetKind.Seam) AddThreshold(piece, asset);
      if (asset.Kind != EnThmAssetKind.OpeningPart) continue;
      (int, int) part = (piece.Source.Id, piece.AssetKey);
      _numbers[index] = counts.GetValueOrDefault(part);
      counts[part] = _numbers[index] + 1;
    }
  }

  /// <summary>
  /// Finds the asset an opening's own model is drawn with.
  /// </summary>
  /// <param name="openingId">Id of the opening.</param>
  /// <returns>The asset; null when no piece is the opening's own model, as for a plain hole.</returns>
  public ThmAsset? ModelOf(int openingId) => _models.GetValueOrDefault(openingId);

  /// <summary>
  /// Finds the threshold a door stands on.
  /// </summary>
  /// <param name="openingId">Id of the opening.</param>
  /// <returns>
  /// Level height of its lower edge, which is the lowest floor beside the door, and how far it reaches from the middle of the wall
  /// toward its front, both in meters; null when the opening has none or it makes no sense.
  /// </returns>
  public (float Bottom, float MaxY)? ThresholdOf(int openingId) => _thresholds.TryGetValue(openingId, out (float, float) threshold) ? threshold : null;

  /// <summary>Notes a threshold; a broken one is left out, since it is reported when it is drawn itself.</summary>
  private void AddThreshold(LilPiece piece, ThmAsset asset)
  {
    if (!PieceBoxReader.TryCheckScale(piece, out _) || !PieceBoxReader.TryReadBox(asset, out PieceBox? own, out _)) return;
    PieceBox box = (own ?? SeamPieceReader.Gap).Scaled(piece.Scale);
    float bottom = piece.Position.Z + box.Min.Z;
    if (float.IsFinite(bottom) && float.IsFinite(box.Max.Y)) _thresholds.TryAdd(piece.Source.Id, (bottom, box.Max.Y));
  }

  /// <summary>
  /// Finds what a part belongs to. When several components have its asset (two equal leaves), the n-th piece is the n-th of them.
  /// </summary>
  /// <param name="map">The map the index was made for.</param>
  /// <param name="pieceIndex">Index of a piece whose asset is an <see cref="EnThmAssetKind.OpeningPart"/>.</param>
  /// <param name="model">Asset of the opening's own model; null when not found.</param>
  /// <param name="component">The component of that asset; null when not found.</param>
  /// <param name="problem">Why it can't be found; otherwise null.</param>
  /// <returns>True when both were found.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The map has no such piece.</exception>
  public bool TryFind(LilMap map, int pieceIndex, [NotNullWhen(true)] out ThmAsset? model, [NotNullWhen(true)] out ThmOpeningComponent? component,
                      [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (pieceIndex < 0 || pieceIndex >= map.Pieces.Count) throw new ArgumentOutOfRangeException(nameof(pieceIndex), pieceIndex, "No such piece.");
    component = null;
    LilPiece piece = map.Pieces[pieceIndex];
    if (!_models.TryGetValue(piece.Source.Id, out model))
    {
      problem = $"no piece of opening {piece.Source.Id} is the opening's own model";
      return false;
    }

    if (_numbers.TryGetValue(pieceIndex, out int number))
    {
      string key = map.Strings[piece.AssetKey];
      int before = number;
      foreach (ThmOpeningComponent candidate in model.Components)
      {
        if (candidate.Asset != key || before-- > 0) continue;
        component = candidate;
        problem = null;
        return true;
      }
    }
    problem = $"the model of opening {piece.Source.Id} has no such component, or fewer of them";
    model = null;
    return false;
  }
}
