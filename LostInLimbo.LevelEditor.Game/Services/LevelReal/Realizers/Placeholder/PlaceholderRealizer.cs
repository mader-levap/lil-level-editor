using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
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
/// Realizer that draws everything as colored boxes (and the round parts of the spawn marker) from the shared unit meshes, by the
/// kind of each piece's asset in the catalog of the drawn world. Colors are those of the asset's materials.
/// </summary>
/// <remarks>
/// Panels are two half-thickness boxes, half panels a thin one behind their surface, fillers one box; doors and windows the
/// boxes of their parts and glass; seams, dressings and features the box of their asset; entities their type's box with a facing
/// tab, or an open shelf. Three assets have a shape of their own and are known by their keys: the spawn marker, the straight
/// staircase and the ladder. Any piece gives the light its asset describes. A world without a catalog can't tell what its pieces
/// are, so all are unknown. A dark ambient light is kept while anything is drawn, so the lamps matter.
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
  /// Largest size of a lamp's shadow map. Stride makes it smaller when the light covers little of the screen.
  /// </summary>
  private const LightShadowMapSize ShadowSize = LightShadowMapSize.Medium;

  /// <summary>
  /// How far a surface is moved along its normal before it is compared with a lamp's shadow map, in units of about 0.5 mm and
  /// less the straighter the light falls on it. Stride's default of 10 leaves stripes on walls a lamp shines along; much more
  /// draws thin lines where two sides of a cube map meet.
  /// </summary>
  private const float ShadowNormalOffset = 40.0f;

  /// <summary>How far a surface is moved toward a point light before it is compared with its shadow map, meters.</summary>
  private const float PointShadowBias = 0.03f;

  /// <summary>
  /// The same for a spot light, where Stride takes it from the projected depth: in units of its near plane, 1 cm. So this
  /// moves a surface by 1 % of its distance; Stride's default of 0.01 loses the shadows of things past half the way.
  /// </summary>
  private const float SpotShadowBias = 0.0001f;

  /// <summary>The level's ambient light under the root; null while nothing is drawn.</summary>
  private Entity? _ambientLight;

  /// <inheritdoc />
  public string Name => "Placeholder";

  /// <inheritdoc />
  public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
  {
    if (context.Catalog == null || !context.TryGetAsset(key, out ThmAsset? asset)) return PieceRealization.Unknown;
    if (!LightReader.TryRead(piece, asset, out LightData? light, out string? problem) || !TryDraw(context, map, pieceIndex, piece, key, asset, light != null, out problem))
      return PieceRealization.Broken(problem);
    if (light != null) SpawnLight(context, key, light);
    return PieceRealization.Drawn(KindOf(piece, asset));
  }

  /// <inheritdoc />
  /// <remarks>Does nothing: every piece has entities of its own.</remarks>
  public void FinishChunk(RealizerContext context)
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
  }

  #region Pieces

  /// <summary>
  /// Reads a piece and spawns it, without its light.
  /// </summary>
  /// <param name="context">The chunk's context; its world has a catalog.</param>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="pieceIndex">Index of the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="asset">Its asset.</param>
  /// <param name="hasLight">Whether it gives light.</param>
  /// <param name="problem">Why the piece can't be drawn; otherwise null.</param>
  /// <returns>True when it was spawned.</returns>
  private static bool TryDraw(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key, ThmAsset asset, bool hasLight, [NotNullWhen(false)] out string? problem)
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
          || !EntityLook.TryRead(map, context.Catalog!, piece, asset, hasLight, out EntityLook? look, out problem)) return false; // drawn worlds have a catalog, see RealizePiece
      SpawnEntityPiece(context, key, piece, entity, look);
      return true;
    }
    if (asset.Kind == EnThmAssetKind.Feature && HasOwnShape(key))
    {
      if (!TryReadFeature(map, piece, asset, key, out FeaturePieceData? feature, out problem)) return false;
      SpawnFeaturePiece(context, key, piece, feature);
      return true;
    }
    if (BoxLayout.IsMadeOfBoxes(asset.Kind))
    {
      if (!BoxLayout.TryLayout(map, context.Openings, pieceIndex, asset, out PieceShape? shape, out problem)) return false;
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
  /// Whether a feature has a shape of its own: the straight staircase and the ladder. Others are drawn as the box of their asset.
  /// </summary>
  /// <param name="key">Key of a <see cref="EnThmAssetKind.Feature"/>.</param>
  /// <returns>True for <see cref="StairsLayout.Key"/> and <see cref="LadderLayout.Key"/>.</returns>
  public static bool HasOwnShape(string key) => key is StairsLayout.Key or LadderLayout.Key;

  /// <summary>
  /// Reads the data of a feature with a shape of its own and checks that the feature is what the key names.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="asset">Its asset, an <see cref="EnThmAssetKind.Feature"/>.</param>
  /// <param name="key">A key accepted by <see cref="HasOwnShape"/>.</param>
  /// <param name="data">The feature data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be drawn; otherwise null.</param>
  /// <returns>True when the data was read and matches the key.</returns>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static bool TryReadFeature(LilMap map, LilPiece piece, ThmAsset asset, string key, [NotNullWhen(true)] out FeaturePieceData? data,
                                    [NotNullWhen(false)] out string? problem)
  {
    if (!FeaturePieceReader.TryRead(map, piece, asset, out data, out problem)) return false;
    EnFeatureKind expected = key == StairsLayout.Key ? EnFeatureKind.Stairs : EnFeatureKind.Ladder;
    if (data.Kind == expected) return true;
    problem = $"feature {data.FeatureId} is a {data.Kind}, the key a {expected}";
    data = null;
    return false;
  }

  /// <summary>
  /// Spawns a panel as two half-thickness boxes, a half panel as a thin box, or a filler.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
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
        context.ChunkEntity.AddChild(entity);
        break;
      case EnThmAssetKind.HalfPanel:
        LevelBox box = HalfPanelLayout.Layout(piece.Position, piece.Rotation, piece.Scale, HalfPanelLayout.StandOut);
        context.SpawnBox(context.ChunkEntity, name, box, MaterialOf(context, surface.Material0));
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
  /// <param name="context">The chunk's context.</param>
  /// <param name="name">Entity name.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="filler">Its data.</param>
  private static void SpawnFiller(RealizerContext context, string name, LilPiece piece, SurfacePieceData filler)
  {
    LevelBox box = FillerLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
    Material materialX = MaterialOf(context, filler.Material0);
    if (filler.HasOneMaterial)
    {
      context.SpawnBox(context.ChunkEntity, name, box, materialX);
      return;
    }

    // Slot 0 (X) is set by SpawnMesh; slots 1 (Y) and 2 (Z) per component, the shared model stays untouched.
    Entity entity = context.SpawnMesh(context.ChunkEntity, name, context.Meshes.UnitCubeByAxis, LevelEntities.UnitHalfExtent, box, materialX);
    ModelComponent model = entity.Get<ModelComponent>();
    model.Materials[AxisCubeSplit.SlotY] = MaterialOf(context, filler.Material1);
    model.Materials[AxisCubeSplit.SlotZ] = MaterialOf(context, filler.Material2);
  }

  /// <summary>Stride material in the color the drawn world's catalog gives a material.</summary>
  private static Material MaterialOf(RealizerContext context, string materialKey) =>
    context.Materials.Get(EnMaterialKind.Standard, MaterialColors.Of(context.Catalog, materialKey));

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
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="shape">Its shape.</param>
  private static void SpawnShape(RealizerContext context, string key, LilPiece piece, PieceShape shape)
  {
    var entity = new Entity(NameOf(key, piece));
    for (int index = 0; index < shape.Boxes.Count; index++)
    {
      context.SpawnBox(entity, $"Box {index}", shape.Boxes[index].ToStride(piece), MaterialOf(context, shape.Boxes[index].Material));
    }
    if (shape.Glass != null) SpawnGlass(context, entity, "Glass", piece, shape.Glass);
    context.ChunkEntity.AddChild(entity);
  }

  /// <summary>
  /// Spawns a pane of glass, in the color of its material.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="parent">Receives the glass.</param>
  /// <param name="name">Name of its entity.</param>
  /// <param name="piece">The piece it belongs to.</param>
  /// <param name="glass">Its box.</param>
  internal static void SpawnGlass(RealizerContext context, Entity parent, string name, LilPiece piece, ShapeBox glass)
  {
    // A flat two-sided pane (not a cube): no end faces, so the panes of a wide window meet without a seam.
    // The glass box's across-plane axis is Stride local Z, the pane's normal.
    Entity entity = context.SpawnMesh(parent, name, context.Meshes.UnitPane, LevelEntities.UnitHalfExtent, glass.ToStride(piece),
                                      context.Materials.Get(EnMaterialKind.Glass, MaterialColors.Of(context.Catalog, glass.Material)));
    entity.Get<ModelComponent>().IsShadowCaster = false;
  }

  /// <summary>
  /// Spawns an entity piece: the spawn marker, an open shelf, or the type box with its facing tab.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Entity data read from the map.</param>
  /// <param name="look">Its colors.</param>
  private static void SpawnEntityPiece(RealizerContext context, string key, LilPiece piece, EntityPieceData data, EntityLook look)
  {
    LevelMeshes meshes = context.Meshes;
    Material material = context.Materials.Get(look.Kind, look.Body);
    var entity = new Entity(NameOf(key, piece));

    if (key == SpawnMarkerLayout.Key)
    {
      SpawnMarkerParts marker = SpawnMarkerLayout.Layout(piece.Position, piece.Rotation, data);
      context.SpawnMesh(entity, "Capsule", meshes.UnitCapsule, LevelEntities.UnitCapsuleHalfExtent, marker.Capsule, material);
      context.SpawnMesh(entity, "Arrow shaft", meshes.UnitCylinder, LevelEntities.UnitHalfExtent, marker.ArrowShaft, material);
      context.SpawnMesh(entity, "Arrow head", meshes.UnitCone, LevelEntities.UnitHalfExtent, marker.ArrowHead, material);
      LetLightOut(entity, look);
      context.ChunkEntity.AddChild(entity);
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
      context.ChunkEntity.AddChild(entity);
      return;
    }

    EntityVisual visual = EntityLayout.Layout(piece.Position, piece.Rotation, data);
    context.SpawnBox(entity, "Body", visual.Body, material);
    if (visual.FacingTab != null) context.SpawnBox(entity, "Tab", visual.FacingTab, context.Materials.Get(EnMaterialKind.Standard, look.Tab));
    LetLightOut(entity, look);
    context.ChunkEntity.AddChild(entity);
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
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Feature data read from the map.</param>
  private static void SpawnFeaturePiece(RealizerContext context, string key, LilPiece piece, FeaturePieceData data)
  {
    Material material = MaterialOf(context, data.Material);
    var entity = new Entity(NameOf(key, piece));

    if (key == StairsLayout.Key)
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
    context.ChunkEntity.AddChild(entity);
  }

  #endregion

  #region Lights

  /// <summary>
  /// Spawns the light of a piece.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="light">The light.</param>
  internal static void SpawnLight(RealizerContext context, string key, LightData light) => context.ChunkEntity.AddChild(CreateLight($"{key} light", light));

  /// <summary>
  /// Creates the entity of a light.
  /// </summary>
  /// <param name="name">Its name.</param>
  /// <param name="light">The light.</param>
  /// <returns>Light entity.</returns>
  public static Entity CreateLight(string name, LightData light)
  {
    var color = new ColorRgbProvider(light.Color.ToColor3());
    ILight type = light.Cone is { } cone
      ? new LightSpot { Range = light.Range, AngleInner = cone.Angle * FullyLitShare, AngleOuter = cone.Angle, Color = color, Shadow = new LightStandardShadowMap() }
      : new LightPoint { Radius = light.Range, Color = color, Shadow = new LightPointShadowMap { Type = LightPointShadowMapType.CubeMap } };
    LightShadowMap shadow = ((IDirectLight)type).Shadow;
    shadow.Enabled = light.CastsShadows;
    shadow.Size = ShadowSize;
    shadow.Filter = new LightShadowMapFilterTypePcf { FilterSize = LightShadowMapFilterTypePcfSize.Filter3x3 };
    shadow.BiasParameters.DepthBias = light.Cone == null ? PointShadowBias : SpotShadowBias;
    shadow.BiasParameters.NormalOffsetScale = ShadowNormalOffset;
    var entity = new Entity(name) { new LightComponent { Type = type, Intensity = light.Intensity } };
    entity.Transform.Position = light.Position;
    if (light.Cone != null) entity.Transform.Rotation = Orientation.FromTo(LightProcessor.DefaultDirection, light.Cone.Direction);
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
