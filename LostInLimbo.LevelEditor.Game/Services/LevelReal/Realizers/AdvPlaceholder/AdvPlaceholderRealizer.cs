using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Realizer that builds everything made of flat sides as production will: rectangles instead of boxes, only for the sides that
/// can be seen, all of one surface in one layer of a chunk drawn together. Each surface has a pattern (<see cref="SurfacePatterns"/>).
/// Entities, doors with their thresholds, windows and dressings are drawn as the model that their asset names (<see cref="ModelLook"/>), and
/// the moving parts of an entity as models of their own.
/// </summary>
/// <remarks>
/// Draws levels of the editor's own catalogs, whose materials name the patterns; without one, a material is a plain color. What has no model, or one that can't be used, is drawn
/// without it: entities and glass are left to a
/// <see cref="PlaceholderRealizer"/>, and so is whatever isn't aligned with the world's axes, since rectangles only face along them, and what opens,
/// since the rectangles of a layer can't move.
/// </remarks>
public sealed class AdvPlaceholderRealizer : ILevelRealizer
{
  /// <summary>Draws everything that isn't made of rectangles.</summary>
  private readonly PlaceholderRealizer _placeholder = new();

  /// <summary>Context of the layer that <see cref="_rectangles"/> belongs to; null when nothing is collected.</summary>
  private RealizerContext? _context;

  /// <summary>Rectangles of the layer being drawn; null when nothing is collected.</summary>
  private ChunkRectangles? _rectangles;

  /// <summary>Problems with patterns and models already reported for the level shown, so each is logged once and not for every layer.</summary>
  private readonly HashSet<string> _reportedProblems = [];

  /// <summary>URLs of the models that the level shown needs and Stride doesn't have.</summary>
  private readonly HashSet<string> _missingModels = [];

  /// <summary>Context of a layer that needed a missing model for the first time; null when all missing ones are reported.</summary>
  private RealizerContext? _unreportedIn;

  /// <summary>Surface keys (see <see cref="SurfacePatterns"/>) collected for the layer being drawn; none once it is finished.</summary>
  public IEnumerable<string> CollectedSurfaces => _rectangles?.BySurface.Select(group => group.Key) ?? [];

  /// <inheritdoc />
  public string Name => "Advanced placeholder";

  /// <inheritdoc />
  public bool DrawsWholeWalls => false;

  /// <inheritdoc />
  public bool Draws(string catalogId) => ThemeCatalogs.Find(catalogId) != null;

  /// <inheritdoc />
  public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
  {
    if (context.Catalog == null || !context.TryGetAsset(key, out ThmAsset? asset)) return PieceRealization.Unknown;
    if (!LightReader.TryRead(piece, asset, out LightData? light, out string? problem)) return PieceRealization.Broken(problem);
    int spawnedBefore = context.SpawnedCount;
    if (asset.Model != null && TrySpawnModel(context, map, pieceIndex, piece, key, asset, light != null, out ModelLook? look))
    {
      if (light != null) PlaceholderRealizer.SpawnLamp(context, key, piece, light, spawnedBefore, ShadeOf(context, piece, light, look.Url), look.Shade);
      // Last, as the parts of a lamp belong to the lamp, but what moves has to stay a part of the layer.
      if (asset.Kind == EnThmAssetKind.Entity) SpawnMovingParts(context, map, piece, key, asset);
      return PieceRealization.Drawn($"{PlaceholderRealizer.KindOf(piece, asset)} (model)");
    }
    // A sphere is not made of rectangles, although the box around it could be.
    if (PieceObjects.Opens(context, map, pieceIndex, asset) || _placeholder.IsSphere(context, map, piece, key, asset)) return _placeholder.RealizePiece(context, map, pieceIndex, piece, key);
    if (!TryCollect(context, map, pieceIndex, piece, key, asset, out problem))
      return problem != null ? PieceRealization.Broken(problem) : _placeholder.RealizePiece(context, map, pieceIndex, piece, key);
    if (light != null) PlaceholderRealizer.SpawnLamp(context, key, piece, light, spawnedBefore);
    return PieceRealization.Drawn(PlaceholderRealizer.KindOf(piece, asset));
  }

  #region Models

  /// <summary>
  /// Spawns the model of a piece. When it can't be used, that is reported once per level; those that don't exist are only counted
  /// (see <see cref="ReportMissingModels"/>).
  /// </summary>
  /// <param name="context">The layer's context; its world has a catalog.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="asset">Its asset, which names a model.</param>
  /// <param name="givesLight">Whether the piece gives light.</param>
  /// <param name="look">How the model is drawn; null when it isn't used.</param>
  /// <returns>False, with nothing spawned, when the piece has to be drawn without its model, or is broken.</returns>
  private bool TrySpawnModel(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key, ThmAsset asset, bool givesLight,
                             [NotNullWhen(true)] out ModelLook? look)
  {
    look = null;
    if (!ModelLook.IsUsedFor(asset)) return Refuse("such pieces are drawn in code");
    // A broken piece is reported by the code that draws it without a model.
    bool isSound = asset.Kind == EnThmAssetKind.Entity
      ? EntityPieceReader.TryRead(map, piece, out _, out _)
      : BoxLayout.TryLayout(map, context.Openings, pieceIndex, asset, out _, out _);
    return isSound && TrySpawnModel(context, map, piece, key, asset, givesLight, out look);

    bool Refuse(string reason)
    {
      ReportUnused(context, key, asset, reason);
      return false;
    }
  }

  /// <summary>
  /// Spawns the model of a piece that was checked, or of a part of it. Reports as the other method does.
  /// </summary>
  /// <param name="context">The layer's context; its world has a catalog.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece, or one that stands for its part.</param>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">The asset, which names a model and is of a kind that uses one.</param>
  /// <param name="givesLight">Whether the piece gives light.</param>
  /// <param name="look">How the model is drawn; null when it isn't used.</param>
  /// <returns>False, with nothing spawned, when the model can't be used.</returns>
  private bool TrySpawnModel(RealizerContext context, LilMap map, LilPiece piece, string key, ThmAsset asset, bool givesLight, [NotNullWhen(true)] out ModelLook? look)
  {
    look = null;
    if (!ModelLook.TryRead(map, context.Catalog!, piece, asset, givesLight, out ModelLook? read, out string? problem)) return Refuse(problem); // drawn worlds have a catalog, see RealizePiece
    if (context.Models.GetModel(read.Url) is not { } model)
    {
      if (_missingModels.Add(read.Url)) _unreportedIn = context;
      return false;
    }
    if (model.Materials.Count != read.Slots.Count) return Refuse($"it has {model.Materials.Count} material slot(s), but the asset {read.Slots.Count}");
    if (!read.Fits(model.BoundingBox)) return Refuse("it sticks out of the asset's box");

    var materials = new Material?[read.Slots.Count];
    for (int slot = 0; slot < materials.Length; slot++) materials[slot] = MaterialOf(read.Slots[slot], model.Materials[slot].Material);
    // The size of an entity is fixed, whatever its piece says.
    Vector3 scale = asset.Kind is EnThmAssetKind.Entity or EnThmAssetKind.EntityPart ? Vector3.One : LevelCoordinates.ToStrideScale(piece.Scale);
    // The light of a lamp lies inside or close to it, so few of its parts cast a shadow, if any.
    bool?[] shadows = [.. read.Slots.Select(slot => slot.CastsShadow)];
    bool castsShadow = shadows.Any(shadow => shadow != false);
    if (castsShadow && shadows.Any(shadow => shadow != null)) model = context.Models.GetModel(read.Url, shadows)!; // was there a moment ago
    context.SpawnModel(context.LayerEntity, PlaceholderRealizer.NameOf(key, piece), model, LevelCoordinates.ToStridePosition(piece.Position),
                       LevelCoordinates.ToStrideRotation(piece.Rotation), scale, materials, castsShadow);
    look = read;
    return true;

    bool Refuse(string reason)
    {
      ReportUnused(context, key, asset, reason);
      return false;
    }

    // Null keeps the model's own material.
    Material? MaterialOf(ModelSlotLook slot, Material? own)
    {
      if (slot.WearProblem != null) Report(context, slot.WearProblem);
      if (slot.OpacityProblem != null) Report(context, slot.OpacityProblem);
      if (slot.ShadowProblem != null) Report(context, slot.ShadowProblem);
      if (slot.PatternProblem != null) Report(context, slot.PatternProblem);
      if (slot.PictureProblem != null) Report(context, slot.PictureProblem);
      if (slot.Pattern is { } pattern) return context.Materials.GetTexturedForModel(pattern.File, pattern.SizeMetres, slot.Color, slot.Wear);
      if (slot.SharedUrl != null)
      {
        if (context.Models.GetMaterial(slot.SharedUrl, slot.Color, slot.Wear, slot.Picture) is { } shared) return shared;
        Report(context, $"there is no Stride asset {slot.SharedUrl}, a material of {key}.");
      }
      else if (slot.MayBeOwn && own != null) return null;
      return slot.Opacity is { } opacity ? context.Materials.Get(slot.FlatKind, slot.Color, opacity) : context.Materials.Get(slot.FlatKind, slot.Color);
    }
  }

  /// <summary>
  /// Spawns the moving parts of an entity that is drawn as its model, closed. One without a usable model is drawn as its box. Their catalog may
  /// never have been checked, so what makes no sense is reported and left out.
  /// </summary>
  /// <param name="context">The layer's context; its world has a catalog.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">Piece of the entity.</param>
  /// <param name="key">Its key.</param>
  /// <param name="asset">Its asset.</param>
  private void SpawnMovingParts(RealizerContext context, LilMap map, LilPiece piece, string key, ThmAsset asset)
  {
    for (int index = 0; index < asset.MovingParts.Count; index++)
    {
      ThmMovingPart part = asset.MovingParts[index];
      NumVector3 place = piece.Position + NumVector3.Transform(part.Position, piece.Rotation);
      if (!context.TryGetAsset(part.Asset, out ThmAsset? own) || own.Kind != EnThmAssetKind.EntityPart || !float.IsFinite(place.X + place.Y + place.Z))
      {
        Report(context, $"moving part {index + 1} of {key} is not drawn: its asset or position is wrong.");
        continue;
      }

      // The part gets the look of its entity, as parts of a door do; the first one when it doesn't have so many.
      LilPiece closed = piece with { Position = place, Variant = piece.Variant <= own.Variants.Count ? piece.Variant : 0 };
      int spawnedBefore = context.SpawnedCount;
      if (own.Model == null || !TrySpawnModel(context, map, closed, part.Asset, own, givesLight: false, out _)) SpawnPartBox(context, map, closed, part.Asset, own);
      PieceObjects.AddMovingPart(context, closed, index + 1, part, spawnedBefore);
    }
  }

  /// <summary>Spawns a moving part without a model as its box, in the color of its first material.</summary>
  private void SpawnPartBox(RealizerContext context, LilMap map, LilPiece part, string key, ThmAsset asset)
  {
    if (!PieceBoxReader.TryReadBox(asset, out PieceBox? box, out string? problem) || box is not { } sound || !SlotMaterials.TryResolveFirst(map, part, asset, out string? material, out problem))
    {
      Report(context, $"{key} is not drawn: {problem ?? "it has neither a model nor a box"}.");
      return;
    }
    context.SpawnBox(context.LayerEntity, PlaceholderRealizer.NameOf(key, part), LocalFrame.ToStrideBox(part.Position, part.Rotation, sound.Min, sound.Max),
                     context.Materials.Get(EnMaterialKind.Standard, MaterialColors.Of(context.Catalog, material, part.SetSeed)));
  }

  /// <summary>
  /// Finds the shade through which a lamp shines. Only a lamp that shines in all directions can have one.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="light">Its light.</param>
  /// <param name="modelUrl">URL of its model.</param>
  /// <returns>Shade; null when there is no picture for it.</returns>
  private static LampShade? ShadeOf(RealizerContext context, LilPiece piece, LightData light, string modelUrl) =>
    light.Cone == null && context.Models.GetLightPicture(ModelUrls.GetLightPicture(modelUrl, piece.Variant)) is { } picture
      ? new LampShade(picture, Turned(-NumVector3.UnitZ, piece), Turned(NumVector3.UnitX, piece))
      : null;

  /// <summary>Turns a direction of a model as its piece is turned.</summary>
  private static Vector3 Turned(NumVector3 direction, LilPiece piece) => LevelCoordinates.ToStridePosition(NumVector3.Transform(direction, piece.Rotation));

  /// <summary>Logs why the model of an asset isn't used, once for the level shown.</summary>
  private void ReportUnused(RealizerContext context, string key, ThmAsset asset, string reason) =>
    Report(context, $"the model {asset.Model} of {key} is not used: {reason}.");

  /// <summary>
  /// Logs how many models the level lacks, in one line: a new catalog names many before the first is made. Logs again only when a
  /// later draw of the level needs more.
  /// </summary>
  private void ReportMissingModels()
  {
    if (_unreportedIn is not { } context) return;
    _unreportedIn = null;
    context.Warn($"{_missingModels.Count} model(s) that the level's assets name don't exist, for example {_missingModels.Order(StringComparer.Ordinal).First()}. "
                 + "Simple shapes are drawn instead.");
  }

  /// <summary>
  /// Logs a problem, once for the level shown.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="problem">The problem.</param>
  private void Report(RealizerContext context, string problem)
  {
    if (_reportedProblems.Add(problem)) context.Warn(problem);
  }

  #endregion

  /// <summary>
  /// Reads a piece and collects its rectangles. Only its glass is spawned at once.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="problem">Why the piece can't be drawn at all; otherwise null.</param>
  /// <returns>True when it was collected; false without a problem when it isn't made of rectangles.</returns>
  private bool TryCollect(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key, ThmAsset asset, out string? problem)
  {
    problem = null;
    if (SurfacePieceReader.IsSurface(asset.Kind))
      return SurfacePieceReader.TryRead(map, piece, asset, out SurfacePieceData? surface, out problem) && PieceRectangles.TryAdd(RectanglesOf(context), piece, surface);

    if (asset.Kind == EnThmAssetKind.Feature)
    {
      if (!FeaturePieceReader.TryRead(map, piece, asset, out FeaturePieceData? feature, out problem)) return false;
      if (feature.IsStraightStairs) return FeatureRectangles.TryAddStairs(RectanglesOf(context), piece, feature);
      if (feature.IsLadder) return FeatureRectangles.TryAddLadder(RectanglesOf(context), piece, feature);
      // Any other feature is a box, see below.
    }

    if (!BoxLayout.IsMadeOfBoxes(asset.Kind) || !BoxLayout.TryLayout(map, context.Openings, pieceIndex, asset, out PieceShape? shape, out problem)
        || !ShapeRectangles.TryAdd(RectanglesOf(context), piece, shape, context.Catalog)) return false;
    if (shape.Glass != null) PlaceholderRealizer.SpawnGlass(context, context.LayerEntity, PlaceholderRealizer.NameOf(key, piece), piece, shape.Glass, Report);
    return true;
  }

  /// <inheritdoc />
  /// <remarks>Spawns one instanced group per surface.</remarks>
  public void FinishLayer(RealizerContext context)
  {
    ChunkRectangles rectangles = RectanglesOf(context);
    Forget(); // First, so they are gone also when spawning fails.
    var wears = new Dictionary<string, WearSet?>(StringComparer.Ordinal);
    foreach (string surfaceKey in rectangles.BySurface.Keys)
    {
      if (SurfacePatterns.ProblemOf(surfaceKey, context.Catalog) is { } problem) Report(context, problem);
      (wears[surfaceKey], string? wearProblem) = WearSets.Of(context.Catalog, SurfacePatterns.MaterialOf(surfaceKey));
      if (wearProblem != null) Report(context, wearProblem);
    }
    foreach ((string surfaceKey, List<LevelRectangle> group) in rectangles.BySurface)
    {
      string name = surfaceKey.Length > 0 ? surfaceKey : "(no finish)";
      context.SpawnRectangles(context.LayerEntity, name, group, MaterialOf(context, surfaceKey, wears[surfaceKey]));
    }
    _placeholder.FinishLayer(context);
  }

  /// <summary>Gets the engine material of a surface: a tinted pattern that wears out in the given way.</summary>
  private static Material MaterialOf(RealizerContext context, string surfaceKey, WearSet? wear)
  {
    SurfacePattern pattern = SurfacePatterns.Of(surfaceKey, context.Catalog);
    return context.Materials.GetTextured(pattern.File, pattern.SizeMetres, SurfacePatterns.TintOf(surfaceKey, context.Catalog), wear, pattern.LineSpacing);
  }

  /// <inheritdoc />
  public void FinishDraw(Entity? root, bool hasPieces)
  {
    ReportMissingModels();
    _placeholder.FinishDraw(root, hasPieces);
  }

  /// <inheritdoc />
  public void Clear()
  {
    Forget();
    _reportedProblems.Clear();
    _missingModels.Clear();
    _unreportedIn = null;
    _placeholder.Clear();
  }

  /// <summary>
  /// Gets the rectangles collected for a layer. Those of any other layer are dropped: its drawing was broken off by an
  /// exception.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <returns>The layer's rectangles so far.</returns>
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
