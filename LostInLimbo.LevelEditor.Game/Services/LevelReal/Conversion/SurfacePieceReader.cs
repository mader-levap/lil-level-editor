using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// What the editor needs to draw one piece made of flat surfaces, besides its transform: a panel, half panel or filler. The
/// materials are numbered as in <see cref="LilPieceMaterials"/>; empty for none, also where a kind has fewer.
/// </summary>
/// <param name="Kind">Kind of its asset; one accepted by <see cref="SurfacePieceReader.IsSurface"/>.</param>
/// <param name="Material0">Key of a panel's local −Y side, of a half panel's surface, or of a filler's sides across local X.</param>
/// <param name="Material1">Key of a panel's local +Y side, or of a filler's sides across local Y.</param>
/// <param name="Material2">Key of a filler's sides across local Z.</param>
public sealed record SurfacePieceData(EnThmAssetKind Kind, string Material0, string Material1, string Material2)
{
  /// <summary>Whether all three materials are the same, so one is enough for a filler.</summary>
  public bool HasOneMaterial => Material0 == Material1 && Material0 == Material2;
}

/// <summary>
/// Reads the pieces walls, slabs and the gaps between them are made of. Engine-free; a broken piece is reported with a reason,
/// never guessed.
/// </summary>
/// <remarks>
/// Everything comes from the piece and its asset. The face or opening it was made for is not looked at: it may leave the
/// material to the theme, and the surface of a solid cell has no boundary there.
/// </remarks>
public static class SurfacePieceReader
{
  /// <summary>
  /// Whether assets of a kind are made of flat surfaces alone.
  /// </summary>
  /// <param name="kind">Kind of an asset.</param>
  /// <returns>True for panels, half panels and fillers.</returns>
  public static bool IsSurface(EnThmAssetKind kind) => kind is EnThmAssetKind.Panel or EnThmAssetKind.HalfPanel or EnThmAssetKind.Filler;

  /// <summary>
  /// Reads the data of a piece.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, of a kind accepted by <see cref="IsSurface"/>.</param>
  /// <param name="data">The data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when the data was read.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">The asset is of another kind.</exception>
  public static bool TryRead(LilMap map, LilPiece piece, ThmAsset asset, [NotNullWhen(true)] out SurfacePieceData? data, [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    ArgumentNullException.ThrowIfNull(asset);
    if (!IsSurface(asset.Kind)) throw new ArgumentException($"An asset of the kind {asset.Kind} isn't made of surfaces.", nameof(asset));
    data = null;

    if (!Suits(asset.Kind, piece.Source.Kind))
    {
      problem = $"a {asset.Kind} can't have the source {piece.Source.Kind}";
      return false;
    }
    if (!IsPositive(piece.Scale.X) || !IsPositive(piece.Scale.Y) || !IsPositive(piece.Scale.Z))
    {
      problem = $"size {piece.Scale} is not positive";
      return false;
    }

    int count = asset.Kind switch
    {
      EnThmAssetKind.HalfPanel => 1,
      EnThmAssetKind.Panel => 2,
      _ => 3,
    };
    string? material1 = string.Empty, material2 = string.Empty;
    if (!SlotMaterials.TryResolveSide(map, piece, asset, 0, out string? material0, out problem)
        || (count > 1 && !SlotMaterials.TryResolveSide(map, piece, asset, 1, out material1, out problem))
        || (count > 2 && !SlotMaterials.TryResolveSide(map, piece, asset, 2, out material2, out problem)))
    {
      return false;
    }

    data = new SurfacePieceData(asset.Kind, material0, material1, material2);
    problem = null;
    return true;
  }

  /// <summary>Whether a piece of a kind can be made for a source. A half panel also closes what an opening leaves of its faces.</summary>
  private static bool Suits(EnThmAssetKind kind, EnPieceSource source) => kind switch
  {
    EnThmAssetKind.Panel => source == EnPieceSource.Faces,
    EnThmAssetKind.HalfPanel => source is EnPieceSource.Faces or EnPieceSource.Opening,
    _ => source == EnPieceSource.Cells,
  };

  /// <summary>Whether a size component is positive and finite.</summary>
  private static bool IsPositive(float value) => float.IsFinite(value) && value > 0.0f;
}
