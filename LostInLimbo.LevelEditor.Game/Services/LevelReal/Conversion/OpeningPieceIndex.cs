using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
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
/// <para>
/// A component may be drawn with one of several assets (<see cref="ThmOpeningComponent.GetAssets"/>), so a key alone doesn't tell
/// which of two leaves a piece is. The library makes the pieces of an opening in the order of its components, so each piece takes
/// the next component that has no piece yet and may use its asset. When none follows, the ones before are tried: in a map made by
/// hand the pieces can have any order.
/// </para>
/// </remarks>
public sealed class OpeningPieceIndex
{
  /// <summary>Assets of the openings' own models, by opening id.</summary>
  private readonly Dictionary<int, ThmAsset> _models = [];

  /// <summary>Thresholds of the openings that have one, by opening id: see <see cref="ThresholdOf"/>.</summary>
  private readonly Dictionary<int, (float Bottom, float MaxY)> _thresholds = [];

  /// <summary>Component each part was made from, by index of its piece; without parts that belong to none.</summary>
  private readonly Dictionary<int, ThmOpeningComponent> _components = [];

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

    // Parts by opening, in the order of their pieces. The own model may come after them.
    var parts = new Dictionary<int, List<int>>();
    for (int index = 0; index < map.Pieces.Count; index++)
    {
      LilPiece piece = map.Pieces[index];
      if (piece.Source.Kind != EnPieceSource.Opening || piece.AssetKey < 0 || piece.AssetKey >= assets.Length) continue;
      if (assets[piece.AssetKey] is not { } asset) continue;
      if (asset.Kind == EnThmAssetKind.Opening) _models.TryAdd(piece.Source.Id, asset);
      if (asset.Kind == EnThmAssetKind.Seam) AddThreshold(piece, asset);
      if (asset.Kind != EnThmAssetKind.OpeningPart) continue;
      if (!parts.TryGetValue(piece.Source.Id, out List<int>? ofOpening)) parts[piece.Source.Id] = ofOpening = [];
      ofOpening.Add(index);
    }
    foreach ((int openingId, List<int> pieces) in parts)
      if (_models.TryGetValue(openingId, out ThmAsset? model)) AddComponents(map, model.Components, pieces);
  }

  /// <summary>Notes which component each part of an opening was made from.</summary>
  /// <param name="map">The map.</param>
  /// <param name="components">Components of the opening's own model.</param>
  /// <param name="pieces">Indices of its parts' pieces, in their order.</param>
  private void AddComponents(LilMap map, IReadOnlyList<ThmOpeningComponent> components, List<int> pieces)
  {
    var isTaken = new bool[components.Count];
    int next = 0;
    foreach (int piece in pieces)
    {
      string key = map.Strings[map.Pieces[piece].AssetKey];
      // Once around, beginning after the component of the piece before.
      for (int step = 0; step < components.Count; step++)
      {
        int number = (next + step) % components.Count;
        if (isTaken[number] || !components[number].GetAssets().Contains(key)) continue;
        isTaken[number] = true;
        _components[piece] = components[number];
        next = number + 1;
        break;
      }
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
  /// Finds what a part belongs to. When several components may have its asset (two equal leaves), the n-th piece is the n-th of them.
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

    if (_components.TryGetValue(pieceIndex, out component))
    {
      problem = null;
      return true;
    }
    problem = $"the model of opening {piece.Source.Id} has no such component, or fewer of them";
    model = null;
    return false;
  }
}
