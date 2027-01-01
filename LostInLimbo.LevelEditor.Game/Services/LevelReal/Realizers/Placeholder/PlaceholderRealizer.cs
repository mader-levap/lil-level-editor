using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering;
using Stride.Rendering.Colors;
using Stride.Rendering.Lights;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Realizer that draws everything as colored boxes from the shared unit meshes, by the kind of each piece's asset in the catalog
/// of the drawn world. Colors are those of the asset's materials.
/// </summary>
/// <remarks>
/// Panels are two half-thickness boxes, half panels a thin one behind their surface, fillers one box; doors and windows the
/// boxes of their parts and glass; seams, dressings and features the box of their asset; entities their type's box with a facing
/// tab, or an open shelf; an entity or dressing is a sphere when its material says so (<see cref="MaterialShape"/>). Straight stairs are drawn as steps and ladders with rungs, whatever their asset. Any
/// piece gives the light its asset describes. A world without a catalog can't tell what its pieces are, so all are unknown.
/// A dark ambient light is kept while anything is drawn, so the lamps matter.
/// </remarks>
public sealed class PlaceholderRealizer : ILevelRealizer
{
  /// <summary>Color of the level's ambient light.</summary>
  private static readonly Color AmbientLightColor = new(255, 255, 255);

  /// <summary>Intensity of the level's ambient light: dark, so the lamps matter.</summary>
  private const float AmbientLightIntensity = 0.1f;

  /// <summary>Part of a spot light's cone, from its middle, that is fully lit; the light fades toward the edge.</summary>
  private const float FullyLitShare = 0.8f;

  /// <summary>
  /// Widest cone that a spot light of Stride gets, degrees. Its one shadow map sees less than 180 degrees and gets coarse long before
  /// that. A wider cone is cut out of a point light, whose shadow map has six sides.
  /// </summary>
  private const float WidestSpot = 150.0f;

  /// <summary>Problems with shapes already reported for the level shown, so each is logged once and not for every piece.</summary>
  private readonly HashSet<string> _reportedProblems = [];

  /// <summary>The level's ambient light under the root; null while nothing is drawn.</summary>
  private Entity? _ambientLight;

  /// <inheritdoc />
  public string Name => "Placeholder";

  /// <inheritdoc />
  public bool DrawsWholeWalls => true;

  /// <inheritdoc />
  /// <remarks>Every level: all it needs are the kinds, boxes and colors in the level's own catalog.</remarks>
  public bool Draws(string catalogId) => true;

  /// <inheritdoc />
  public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
  {
    if (context.Catalog == null || !context.TryGetAsset(key, out ThmAsset? asset)) return PieceRealization.Unknown;
    int spawnedBefore = context.SpawnedCount;
    if (!LightReader.TryRead(piece, asset, out LightData? light, out string? problem) || !TryDraw(context, map, pieceIndex, piece, key, asset, light, out problem))
      return PieceRealization.Broken(problem);
    if (light != null) SpawnLamp(context, key, piece, light, spawnedBefore);
    return PieceRealization.Drawn(KindOf(piece, asset));
  }

  /// <inheritdoc />
  /// <remarks>Does nothing: every piece has entities of its own.</remarks>
  public void FinishLayer(RealizerContext context)
  {
  }

  /// <inheritdoc />
  public void FinishDraw(Entity? root, bool hasPieces)
  {
    if (!hasPieces || root == null)
    {
      if (_ambientLight != null)
      {
        _ambientLight.Transform.Parent = null;
        _ambientLight = null;
      }
      return;
    }

    _ambientLight ??= SpawnAmbientLight(root);
  }

  /// <inheritdoc />
  public void Clear()
  {
    // The service detached the light with everything else under the root.
    _ambientLight = null;
    _reportedProblems.Clear();
  }

  #region Pieces

  /// <summary>
  /// Whether a piece is drawn as a sphere. A shape that is unknown is logged, once for the level shown.
  /// </summary>
  /// <param name="context">The layer's context; its world has a catalog.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="asset">Its asset.</param>
  /// <returns>True for a sphere.</returns>
  internal bool IsSphere(RealizerContext context, LilMap map, LilPiece piece, string key, ThmAsset asset)
  {
    bool isSphere = MaterialShape.IsSphere(map, context.Catalog!, piece, asset, out string? problem); // drawn worlds have a catalog, see RealizePiece
    if (problem != null && _reportedProblems.Add(problem)) context.Warn($"{problem}; {key} is drawn as a box.");
    return isSphere;
  }

  /// <summary>
  /// Reads a piece and spawns it, without its light.
  /// </summary>
  /// <param name="context">The layer's context; its world has a catalog.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="light">The light it gives; null when it gives none.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when it was spawned.</returns>
  private bool TryDraw(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key, ThmAsset asset, LightData? light, [NotNullWhen(false)] out string? problem)
  {
    if (SurfacePieceReader.IsSurface(asset.Kind))
    {
      if (!SurfacePieceReader.TryRead(map, piece, asset, out SurfacePieceData? surface, out problem)) return false;
      SpawnSurfacePiece(context, key, piece, surface);
      return true;
    }
    if (asset.Kind == EnThmAssetKind.Entity)
    {
      if (!EntityPieceReader.TryRead(map, piece, out EntityPieceData? entity, out problem)
          || !EntityLook.TryRead(map, context.Catalog!, piece, asset, light, out EntityLook? look, out problem)) return false; // drawn worlds have a catalog, see RealizePiece
      SpawnEntityPiece(context, key, piece, entity, look, IsSphere(context, map, piece, key, asset));
      return true;
    }
    if (asset.Kind == EnThmAssetKind.Feature)
    {
      if (!FeaturePieceReader.TryRead(map, piece, asset, out FeaturePieceData? feature, out problem)) return false;
      if (feature.IsStraightStairs || feature.IsLadder)
      {
        SpawnFeaturePiece(context, key, piece, feature);
        return true;
      }
      // Any other feature is a box, see below.
    }
    if (BoxLayout.IsMadeOfBoxes(asset.Kind))
    {
      if (!BoxLayout.TryLayout(map, context.Openings, pieceIndex, asset, out PieceShape? shape, out problem)) return false;
      if (IsSphere(context, map, piece, key, asset))
        // A dressing is one box.
        SpawnSphere(context, context.LayerEntity, NameOf(key, piece), shape.Boxes[0].ToStride(piece), MaterialOf(context, shape.Boxes[0].Material, piece.ColorSeed));
      else
        SpawnShape(context, key, piece, shape);
      return true;
    }
    problem = $"the asset's kind {asset.Kind} is unknown";
    return false;
  }

  /// <summary>
  /// Log kind of a piece.
  /// </summary>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset.</param>
  /// <returns>The kind for the log.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static string KindOf(LilPiece piece, ThmAsset asset)
  {
    ArgumentNullException.ThrowIfNull(asset);
    return asset.Kind switch
    {
      EnThmAssetKind.Panel => "panel",
      EnThmAssetKind.HalfPanel => "half panel",
      EnThmAssetKind.Filler => "filler",
      EnThmAssetKind.Opening => "opening",
      EnThmAssetKind.OpeningPart => "opening part",
      EnThmAssetKind.Seam => SeamPieceReader.IsThreshold(piece) ? "threshold" : "seam",
      EnThmAssetKind.Dressing => "dressing",
      EnThmAssetKind.Feature => "feature",
      _ => "entity",
    };
  }

  /// <summary>
  /// Spawns a panel as two half-thickness boxes, a half panel as a thin box, or a filler.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="key">Piece key (for the entity name).</param>
  /// <param name="piece">The piece.</param>
  /// <param name="surface">Its data.</param>
  private static void SpawnSurfacePiece(RealizerContext context, string key, LilPiece piece, SurfacePieceData surface)
  {
    string name = NameOf(key, piece);
    switch (surface.Kind)
    {
      case EnThmAssetKind.Panel:
        PanelBoxes boxes = PanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
        var entity = new Entity(name);
        context.SpawnBox(entity, "Back", boxes.Back, MaterialOf(context, surface.Material0));
        context.SpawnBox(entity, "Front", boxes.Front, MaterialOf(context, surface.Material1));
        context.LayerEntity.AddChild(entity);
        break;
      case EnThmAssetKind.HalfPanel:
        LevelBox box = HalfPanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale, HalfPanelLayout.StandOut);
        context.SpawnBox(context.LayerEntity, name, box, MaterialOf(context, surface.Material0));
        break;
      default:
        SpawnFiller(context, name, piece, surface);
        break;
    }
  }

  /// <summary>
  /// Spawns a filler: a plain box when all its materials are equal, otherwise the per-axis cube with one material per pair of
  /// opposite sides.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="filler">Its data.</param>
  private static void SpawnFiller(RealizerContext context, string name, LilPiece piece, SurfacePieceData filler)
  {
    LevelBox box = FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
    Material materialX = MaterialOf(context, filler.Material0);
    if (filler.HasOneMaterial)
    {
      context.SpawnBox(context.LayerEntity, name, box, materialX);
      return;
    }

    // Slot 0 (X) is set by SpawnMesh; slots 1 (Y) and 2 (Z) per component, the shared model stays untouched.
    Entity entity = context.SpawnMesh(context.LayerEntity, name, context.Meshes.UnitCubeByAxis, LevelEntities.UnitHalfExtent, box, materialX);
    ModelComponent model = entity.Get<ModelComponent>();
    model.Materials[AxisCubeSplit.SlotY] = MaterialOf(context, filler.Material1);
    model.Materials[AxisCubeSplit.SlotZ] = MaterialOf(context, filler.Material2);
  }

  /// <summary>Stride material in the color the drawn world's catalog gives a material; the piece's color seed picks it from a color set.</summary>
  private static Material MaterialOf(RealizerContext context, string materialKey, int colorSeed = 0) =>
    context.Materials.Get(EnMaterialKind.Standard, MaterialColors.Of(context.Catalog, materialKey, colorSeed));

  /// <summary>
  /// Name of the entity of a piece: its key and what it was made for.
  /// </summary>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>The name.</returns>
  internal static string NameOf(string key, LilPiece piece) =>
    piece.Source.Kind is EnPieceSource.Opening or EnPieceSource.Feature or EnPieceSource.Entity ? $"{key} #{piece.Source.Id}" : $"{key} {piece.Position}";

  /// <summary>
  /// Spawns a piece made of boxes, and the glass if it has some.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="shape">Its shape.</param>
  private void SpawnShape(RealizerContext context, string key, LilPiece piece, PieceShape shape)
  {
    var entity = new Entity(NameOf(key, piece));
    for (int index = 0; index < shape.Boxes.Count; index++)
    {
      context.SpawnBox(entity, $"Box {index}", shape.Boxes[index].ToStride(piece), MaterialOf(context, shape.Boxes[index].Material, piece.ColorSeed));
    }
    if (shape.Glass != null) SpawnGlass(context, entity, "Glass", piece, shape.Glass, Report);
    context.LayerEntity.AddChild(entity);
  }

  /// <summary>
  /// Spawns a pane of glass, in the color and with the opacity of its material. Only for simple shapes: a model has its own.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="parent">Receives the glass.</param>
  /// <param name="name">Name of its entity.</param>
  /// <param name="piece">The piece it belongs to.</param>
  /// <param name="glass">Its box.</param>
  /// <param name="report">Gets what is wrong with its material; has to avoid repeating it.</param>
  internal static void SpawnGlass(RealizerContext context, Entity parent, string name, LilPiece piece, ShapeBox glass, Action<RealizerContext, string> report)
  {
    (float? opacity, string? problem) = MaterialOpacity.Of(context.Catalog, glass.Material);
    if (problem != null) report(context, problem);
    Material material = context.Materials.Get(EnMaterialKind.Glass, MaterialColors.Of(context.Catalog, glass.Material, piece.ColorSeed), opacity ?? MaterialOpacity.Default);
    // A flat two-sided pane (not a cube): no end faces, so the panes of a wide window meet without a seam.
    // The glass box's across-plane axis is Stride local Z, the pane's normal.
    Entity entity = context.SpawnMesh(parent, name, context.Meshes.UnitPane, LevelEntities.UnitHalfExtent, glass.ToStride(piece), material);
    entity.Get<ModelComponent>().IsShadowCaster = false;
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

  /// <summary>
  /// Spawns a sphere.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="parent">Receives the sphere.</param>
  /// <param name="name">Name of its entity.</param>
  /// <param name="box">Box of the piece, in whose middle it is.</param>
  /// <param name="material">Its material.</param>
  private static void SpawnSphere(RealizerContext context, Entity parent, string name, LevelBox box, Material material) =>
    context.SpawnMesh(parent, name, context.Meshes.UnitSphere, LevelEntities.UnitHalfExtent, MaterialShape.SphereIn(box), material);

  /// <summary>
  /// Spawns an entity piece: a sphere, an open shelf, or the type box, mostly with a facing tab.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Entity data read from the map.</param>
  /// <param name="look">Its colors.</param>
  /// <param name="isSphere">Whether it is a sphere, which has no front to show.</param>
  private static void SpawnEntityPiece(RealizerContext context, string key, LilPiece piece, EntityPieceData data, EntityLook look, bool isSphere)
  {
    Material material = context.Materials.Get(look.Kind, look.Body);
    var entity = new Entity(NameOf(key, piece));

    if (isSphere)
    {
      SpawnSphere(context, entity, "Body", EntityLayout.Layout(piece.Position, piece.Rotation, data).Body, material);
      LetLightOut(entity, look);
      context.LayerEntity.AddChild(entity);
      return;
    }

    if (ShelfLayout.IsShelf(data))
    {
      // An open shelf: no tab (its open front shows the facing).
      ShelfParts shelf = ShelfLayout.Layout(piece.Position, piece.Rotation, data);
      for (int index = 0; index < shelf.Panels.Count; index++)
      {
        context.SpawnBox(entity, $"Panel {index}", shelf.Panels[index], material);
      }
      LetLightOut(entity, look);
      context.LayerEntity.AddChild(entity);
      return;
    }

    EntityVisual visual = EntityLayout.Layout(piece.Position, piece.Rotation, data);
    context.SpawnBox(entity, "Body", visual.Body, material);
    if (visual.FacingTab != null && look.Tab is { } tab) context.SpawnBox(entity, "Tab", visual.FacingTab, context.Materials.Get(EnMaterialKind.Standard, tab));
    LetLightOut(entity, look);
    context.LayerEntity.AddChild(entity);
  }

  /// <summary>
  /// Makes the parts of an entity that gives light cast no shadows: its light may lie inside or close to them, and glowing
  /// parts are the lamp itself.
  /// </summary>
  /// <param name="entity">Entity with the parts as children.</param>
  /// <param name="look">Its look.</param>
  public static void LetLightOut(Entity entity, EntityLook look)
  {
    if (look.Kind != EnMaterialKind.Emissive) return;
    foreach (Entity part in entity.GetChildren()) part.Get<ModelComponent>().IsShadowCaster = false;
  }

  /// <summary>
  /// Spawns a feature piece: a staircase's steps or a ladder's rails and rungs, all in the color of its material.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Data of straight stairs or a ladder.</param>
  private static void SpawnFeaturePiece(RealizerContext context, string key, LilPiece piece, FeaturePieceData data)
  {
    Material material = MaterialOf(context, data.Material, piece.ColorSeed);
    var entity = new Entity(NameOf(key, piece));

    if (data.IsStraightStairs)
    {
      StairsParts stairs = StairsLayout.Layout(data.FootOf(piece), piece.Rotation, data.Size);
      for (int index = 0; index < stairs.Steps.Count; index++)
      {
        context.SpawnBox(entity, $"Step {index}", stairs.Steps[index], material);
      }
    }
    else
    {
      LadderParts ladder = LadderLayout.Layout(data.FootOf(piece), piece.Rotation, data.Size);
      for (int index = 0; index < ladder.Rails.Count; index++)
      {
        context.SpawnBox(entity, $"Rail {index}", ladder.Rails[index], material);
      }
      for (int index = 0; index < ladder.Rungs.Count; index++)
      {
        context.SpawnBox(entity, $"Rung {index}", ladder.Rungs[index], material);
      }
    }
    context.LayerEntity.AddChild(entity);
  }

  #endregion

  #region Lights

  /// <summary>
  /// Spawns the light of a piece, and makes the piece a lamp (<see cref="LampComponent"/>): what was spawned for it and the light get into one
  /// entity.
  /// </summary>
  /// <param name="context">The layer's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="light">The light.</param>
  /// <param name="spawnedBefore">Number of entities in the layer (<see cref="RealizerContext.SpawnedCount"/>) before the piece was spawned.</param>
  /// <param name="shade">Shade through which it shines; null for none.</param>
  /// <param name="material">What its light shines through and gets darker with; null for nothing.</param>
  internal static void SpawnLamp(RealizerContext context, string key, LilPiece piece, LightData light, int spawnedBefore, LampShade? shade = null, ShadeMaterial? material = null) =>
    PieceObjects.AddLamp(
      context,
      LampComponent.Create($"Lamp {NameOf(key, piece)}", CreateLight($"{key} light", light, shade), material, LevelCoordinates.ToStridePosition(piece.Position),
                           LevelCoordinates.ToStrideRotation(piece.Rotation)),
      spawnedBefore);

  /// <summary>
  /// Creates the entity of a light.
  /// </summary>
  /// <param name="name">Its name.</param>
  /// <param name="light">The light.</param>
  /// <param name="shade">Shade through which it shines, instead of having a profile; null for none. A light with a cone has none.</param>
  /// <returns>Light entity.</returns>
  public static Entity CreateLight(string name, LightData light, LampShade? shade = null)
  {
    var color = new ColorRgbProvider(light.Color.ToColor3());
    float outer = light.Cone?.Angle ?? 0.0f, inner = outer * FullyLitShare;
    bool isWide = outer > WidestSpot;
    ILight type = light.Cone != null && !isWide
      ? new LightSpot { Range = light.Range, AngleInner = inner, AngleOuter = outer, Color = color, Shadow = LampShadows.OfSpot() }
      : new LightPoint { Radius = light.Range, Color = color, Shadow = LampShadows.OfPoint() };
    ((IDirectLight)type).Shadow.Enabled = light.CastsShadows;
    var entity = new Entity(name) { new LightComponent { Type = type, Intensity = light.Intensity } };
    entity.Transform.Position = light.Position;
    if ((light.Cone?.Direction ?? light.Profile?.Axis) is { } axis) entity.Transform.Rotation = Orientation.FromTo(LightProcessor.DefaultDirection, axis);
    if (isWide) LampProfiles.Attach(type, LampProfile.ForWideSpot(light.Profile?.Values, inner, outer), whileOff: LampProfile.ForWideSpot(null, inner, outer));
    else if (light.Profile is { } profile) LampProfiles.Attach(type, light.Cone != null ? LampProfile.ForSpot(profile.Values, inner, outer) : LampProfile.ForPoint(profile.Values));
    if (shade != null && light.Cone == null) LampShades.Attach((LightPoint)type, shade);
    return entity;
  }

  /// <summary>
  /// Adds the level's dark ambient light under the root, so the lamps matter.
  /// </summary>
  /// <param name="root">The <c>Level</c> root entity.</param>
  /// <returns>The light's entity.</returns>
  private static Entity SpawnAmbientLight(Entity root)
  {
    var light = new LightComponent
    {
      Type = new LightAmbient { Color = new ColorRgbProvider(AmbientLightColor.ToColor3()) },
      Intensity = AmbientLightIntensity,
    };
    var entity = new Entity("Ambient light") { light };
    root.AddChild(entity);
    return entity;
  }

  #endregion
}
