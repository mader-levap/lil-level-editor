using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// What one material slot of a model gets: the pattern of a wall if it takes one, otherwise the shared material if there is one, otherwise the model's own if that is allowed and
/// there, otherwise a flat color.
/// </summary>
/// <param name="SharedUrl">URL of the shared Stride material, to be tinted with <paramref name="Color"/>; null for none.</param>
/// <param name="MayBeOwn">Whether the model's own material may be used. It isn't tinted.</param>
/// <param name="FlatKind">Kind of the flat material.</param>
/// <param name="Color">Color (sRGB) of the catalog's material.</param>
/// <param name="Wear">How the shared material wears out; null when it can only be corrupted.</param>
/// <param name="WearProblem">What is wrong with the wear that the catalog's material names, for the log; null when nothing is.</param>
/// <param name="Opacity">Opacity of the flat material if it is glass; null for an opaque one. A shared material has its own.</param>
/// <param name="OpacityProblem">What is wrong with the opacity of the catalog's material, for the log; null when nothing is.</param>
/// <param name="CastsShadow">Whether it casts a shadow; null for as the model itself says. Parts of a lamp cast one only if the catalog says so.</param>
/// <param name="ShadowProblem">What is wrong with what the catalog's material says about that, for the log; null when nothing is.</param>
/// <param name="LetsLightThrough">Whether a lamp shines through it (<see cref="MaterialTransmission"/>).</param>
/// <param name="Pattern">Pattern of the wall whose finish it takes, to be tinted with <paramref name="Color"/>; null for a material of models.</param>
/// <param name="PatternProblem">What is wrong with the pattern of that finish, for the log; null when nothing is.</param>
/// <param name="Picture">Part of the images of the shared material that it shows, when its catalog's material has a texture set; null for all of them.</param>
/// <param name="PictureProblem">What is wrong with the texture set, for the log; null when nothing is. Such a slot is drawn in the color for errors.</param>
public sealed record ModelSlotLook(string? SharedUrl, bool MayBeOwn, EnMaterialKind FlatKind, Color Color, WearSet? Wear, string? WearProblem,
                                   float? Opacity = null, string? OpacityProblem = null, bool? CastsShadow = null, string? ShadowProblem = null,
                                   bool LetsLightThrough = false, SurfacePattern? Pattern = null, string? PatternProblem = null,
                                   TextureArea? Picture = null, string? PictureProblem = null);

/// <summary>
/// How the model of a piece is drawn. Engine-free: the model itself isn't looked at.
/// </summary>
/// <param name="Url">URL of the model.</param>
/// <param name="Slots">Its slots, in the order of the asset, which is that of the model.</param>
/// <param name="Box">Box the model has to keep to, before the piece's scale, library axes; null when the catalog doesn't say it, as for a door's frame. Only the asset tool checks the size then.</param>
public sealed record ModelLook(string Url, IReadOnlyList<ModelSlotLook> Slots, PieceBox? Box)
{
  /// <summary>Parameter of a catalog's material that names a shared Stride material.</summary>
  public const string MaterialParameter = "material";

  /// <summary>How far a model may stick out of its box, meters. The asset tool allows the same.</summary>
  public const float Tolerance = 0.005f;

  /// <summary>
  /// Whether models are used for an asset. Walls, floors, stairs and ladders are drawn in code.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <returns>True for entities with their moving parts, dressings, doors and windows with their parts, and seams, such as the threshold of a door.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="asset"/> is null.</exception>
  public static bool IsUsedFor(ThmAsset asset)
  {
    ArgumentNullException.ThrowIfNull(asset);
    return asset.Kind is EnThmAssetKind.Entity or EnThmAssetKind.EntityPart or EnThmAssetKind.Opening or EnThmAssetKind.OpeningPart or EnThmAssetKind.Dressing or EnThmAssetKind.Seam;
  }

  /// <summary>
  /// Reads how the model of a piece is drawn.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="catalog">Catalog of its world.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, with a model and of a kind accepted by <see cref="IsUsedFor"/>.</param>
  /// <param name="givesLight">Whether the piece gives light. Flat colors glow then, and most of it casts no shadow.</param>
  /// <param name="look">The look when readable; otherwise null.</param>
  /// <param name="problem">Why it can't be read; otherwise null.</param>
  /// <returns>True when the look was read.</returns>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static bool TryRead(LilMap map, ThmCatalog catalog, LilPiece piece, ThmAsset asset, bool givesLight, [NotNullWhen(true)] out ModelLook? look,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(catalog);
    ArgumentNullException.ThrowIfNull(asset);
    look = null;
    if (ThemeCatalogs.Find(catalog.Assets.Id)?.Folder is not { } folder)
    {
      problem = $"the editor has no models for the theme catalog \"{catalog.Assets.Id}\"";
      return false;
    }
    if (!ModelUrls.TryGetModel(folder, asset.Model, out string? url))
    {
      problem = "its id is not written like one";
      return false;
    }
    if (!PieceBoxReader.TryReadBox(asset, out PieceBox? box, out problem)) return false;

    var slots = new List<ModelSlotLook>();
    foreach (ThmMaterialSlot slot in asset.MaterialSlots)
    {
      if (!SlotMaterials.TryResolveSlot(map, piece, asset, slot, out string? key, out problem)) return false;
      if (SlotMaterials.HasWallFinish(piece, slot))
      {
        // It looks as on the wall, so it is drawn in the same way, also without a pattern of its own.
        (WearSet? wallWear, string? wallWearProblem) = WearSets.Of(catalog, key);
        slots.Add(new ModelSlotLook(null, false, EnMaterialKind.Standard, SurfacePatterns.TintOf(key, catalog), wallWear, wallWearProblem,
                                    Pattern: SurfacePatterns.Of(key, catalog), PatternProblem: SurfacePatterns.ProblemOf(key, catalog)));
        continue;
      }
      string? sharedUrl = null;
      if (catalog.Assets.Materials.TryGetValue(key, out ThmMaterial? material) && material.Params.TryGetValue(MaterialParameter, out string? id)
          && !ModelUrls.TryGetMaterial(folder, id, out sharedUrl))
      {
        problem = $"the shared material \"{id}\" of {key} is not written like an id";
        return false;
      }
      // The model's own material was made for the material that the asset itself names, not for that of a variant or the piece. It isn't
      // tinted, so it can't show a color of a set, nor a picture of one.
      bool mayBeOwn = slot.From == EnThmMaterialSource.Fixed && slot.Material == key
        && (material == null || (MaterialColorSets.SetOf(material) == null && MaterialTextureSets.SetOf(material) == null));
      (TextureArea? picture, string? pictureProblem) = MaterialPictures.Of(catalog, key, piece.SetSeed);
      Color color = pictureProblem == null ? MaterialColors.Of(catalog, key, piece.SetSeed) : LevelRealColors.Error;
      if (pictureProblem != null) sharedUrl = null; // all pictures at once would be no better
      (WearSet? wear, string? wearProblem) = WearSets.Of(catalog, key);
      (float? opacity, string? opacityProblem) = MaterialOpacity.Of(catalog, key);
      if (OpeningPieceReader.IsGlass(asset, slot)) opacity ??= MaterialOpacity.Default;
      EnMaterialKind flatKind = givesLight ? EnMaterialKind.Emissive : opacity != null ? EnMaterialKind.Glass : EnMaterialKind.Standard;
      (bool? castsShadow, string? shadowProblem) = MaterialShadow.Of(catalog, key);
      if (givesLight) castsShadow ??= false;
      slots.Add(new ModelSlotLook(sharedUrl, mayBeOwn, flatKind, color, wear, wearProblem, opacity, opacityProblem, castsShadow, shadowProblem,
                                  MaterialTransmission.LetsLightThrough(catalog, key), Picture: picture, PictureProblem: pictureProblem));
    }

    look = new ModelLook(url, slots, box);
    problem = null;
    return true;
  }

  /// <summary>
  /// What the light of a lamp with this model shines through: the first slot whose material lets light through. Null when there is none, or it
  /// is drawn without damage, as a flat color or with the model's own material.
  /// </summary>
  public ShadeMaterial? Shade
  {
    get
    {
      foreach (ModelSlotLook slot in Slots)
        if (slot.LetsLightThrough) return slot.SharedUrl != null ? new ShadeMaterial(slot.Color, slot.Wear) : null;
      return null;
    }
  }

  /// <summary>
  /// Whether a model keeps to its box. A smaller one does.
  /// </summary>
  /// <param name="bounds">Bounds of the model, Stride axes.</param>
  /// <returns>False when it sticks out by more than <see cref="Tolerance"/>.</returns>
  public bool Fits(BoundingBox bounds)
  {
    if (Box is not { } box) return true;
    Vector3 first = LevelCoordinates.ToStridePosition(box.Min), second = LevelCoordinates.ToStridePosition(box.Max);
    Vector3 min = Vector3.Min(first, second) - new Vector3(Tolerance), max = Vector3.Max(first, second) + new Vector3(Tolerance);
    return bounds.Minimum.X >= min.X && bounds.Minimum.Y >= min.Y && bounds.Minimum.Z >= min.Z
      && bounds.Maximum.X <= max.X && bounds.Maximum.Y <= max.Y && bounds.Maximum.Z <= max.Z;
  }
}
