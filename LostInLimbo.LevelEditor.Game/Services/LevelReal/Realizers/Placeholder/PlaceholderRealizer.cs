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
/// Realizer that draws everything as colored boxes (and the round parts of the spawn marker) from the shared unit meshes.
/// Panels, half panels and fillers of any catalog are drawn by the kind of their asset, everything else by the placeholder
/// room's <c>debug.*</c> keys, as listed in <see cref="DebugAssetCatalog"/>.
/// </summary>
/// <remarks>
/// Panels are two half-thickness boxes, half panels a thin one behind their surface, fillers one box, openings frame members,
/// sill and glass, entities a type box with facing tab and lamp light, the spawn marker, or an open shelf, features a straight
/// staircase's steps or a ladder's rails and rungs. A world without a catalog can't tell what its pieces are, so all are unknown.
/// A dark ambient light is kept while anything is drawn, so the lamps matter.
/// </remarks>
public sealed class PlaceholderRealizer : ILevelRealizer
{
  /// <summary>Log kind of opening pieces.</summary>
  public const string OpeningKind = "opening";

  /// <summary>Log kind of entity pieces.</summary>
  private const string EntityKind = "entity";

  /// <summary>Log kind of feature pieces.</summary>
  public const string FeatureKind = "feature";

  /// <summary>The level's ambient light under the root; null while nothing is drawn.</summary>
  private Entity? _ambientLight;

  /// <inheritdoc />
  public string Name => "Placeholder";

  /// <inheritdoc />
  public PieceRealization RealizePiece(RealizerContext context, LilMap map, int pieceIndex, LilPiece piece, string key)
  {
    if (context.Catalog == null) return PieceRealization.Unknown;
    if (context.TryGetAsset(key, out ThmAsset? asset) && SurfacePieceReader.IsSurface(asset.Kind))
    {
      if (!SurfacePieceReader.TryRead(map, piece, asset, out SurfacePieceData? surface, out string? problem)) return PieceRealization.Broken(problem);
      SpawnSurfacePiece(context, key, piece, surface);
      return PieceRealization.Drawn(SurfaceKind(asset.Kind));
    }

    if (DebugAssetCatalog.IsOpeningPiece(key))
    {
      if (!OpeningPieceReader.TryRead(map, piece, out OpeningPieceData? opening, out string? problem)) return PieceRealization.Broken(problem);
      SpawnOpeningPiece(context, key, piece, opening);
      return PieceRealization.Drawn(OpeningKind);
    }

    if (DebugAssetCatalog.IsKnownEntity(key))
    {
      if (!EntityPieceReader.TryRead(map, piece, out EntityPieceData? entityData, out string? problem)) return PieceRealization.Broken(problem);
      SpawnEntityPiece(context, key, piece, entityData);
      return PieceRealization.Drawn(EntityKind);
    }

    if (DebugAssetCatalog.IsFeaturePiece(key))
    {
      if (!TryReadFeature(map, piece, key, out FeaturePieceData? feature, out string? problem)) return PieceRealization.Broken(problem);
      SpawnFeaturePiece(context, key, piece, feature);
      return PieceRealization.Drawn(FeatureKind);
    }

    return PieceRealization.Unknown;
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
  /// Log kind of a piece made of surfaces.
  /// </summary>
  /// <param name="kind">Kind of its asset, accepted by <see cref="SurfacePieceReader.IsSurface"/>.</param>
  /// <returns>The kind for the log.</returns>
  public static string SurfaceKind(EnThmAssetKind kind) => kind switch
  {
    EnThmAssetKind.Panel => "panel",
    EnThmAssetKind.HalfPanel => "half panel",
    _ => "filler",
  };

  /// <summary>
  /// Reads the data of a feature piece and checks that the feature is what the key names.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="key">A key accepted by <see cref="DebugAssetCatalog.IsFeaturePiece"/>.</param>
  /// <param name="data">The feature data when readable; otherwise null.</param>
  /// <param name="problem">Why the piece cannot be drawn; otherwise null.</param>
  /// <returns>True when the data was read and matches the key.</returns>
  /// <exception cref="System.ArgumentNullException"><paramref name="map"/> or <paramref name="piece"/> is null.</exception>
  public static bool TryReadFeature(LilMap map, LilPiece piece, string key, [NotNullWhen(true)] out FeaturePieceData? data,
                                    [NotNullWhen(false)] out string? problem)
  {
    if (!FeaturePieceReader.TryRead(map, piece, out data, out problem)) return false;
    EnFeatureKind expected = DebugAssetCatalog.IsStairs(key) ? EnFeatureKind.Stairs : EnFeatureKind.Ladder;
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
    string name = $"{key} {piece.Position}";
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
  /// Spawns an opening piece: frame members and sill (a door's threshold), plus a glass pane for windows.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="opening">Opening data read from the map.</param>
  private static void SpawnOpeningPiece(RealizerContext context, string key, LilPiece piece, OpeningPieceData opening)
  {
    OpeningBoxes boxes = OpeningLayout.Layout(piece.Position, piece.Rotation, opening, DebugAssetCatalog.HasGlass(key),
                                              DebugAssetCatalog.JoinedSides(key));
    LevelMaterials materials = context.Materials;
    Material frameMaterial = materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FrameColor(key));

    var entity = new Entity($"{key} #{opening.OpeningId}");
    for (int index = 0; index < boxes.Frame.Count; index++)
    {
      context.SpawnBox(entity, $"Frame {index}", boxes.Frame[index], frameMaterial);
    }
    if (boxes.Glass != null) SpawnGlass(context, entity, "Glass", boxes.Glass);
    if (boxes.Sill != null)
    {
      context.SpawnBox(entity, "Sill", boxes.Sill, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.SillColor(key)));
    }
    context.ChunkEntity.AddChild(entity);
  }

  /// <summary>
  /// Spawns the glass of a window alone.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="parent">Receives the glass.</param>
  /// <param name="name">Name of its entity.</param>
  /// <param name="key">Piece key, accepted by <see cref="DebugAssetCatalog.HasGlass"/>.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="opening">Its data, read from the map.</param>
  internal static void SpawnGlass(RealizerContext context, Entity parent, string name, string key, LilPiece piece, OpeningPieceData opening)
  {
    OpeningBoxes boxes = OpeningLayout.Layout(piece.Position, piece.Rotation, opening, true, DebugAssetCatalog.JoinedSides(key));
    SpawnGlass(context, parent, name, boxes.Glass!); // asked for above
  }

  /// <summary>
  /// Spawns a pane of glass.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="parent">Receives the glass.</param>
  /// <param name="name">Name of its entity.</param>
  /// <param name="box">Its box.</param>
  private static void SpawnGlass(RealizerContext context, Entity parent, string name, LevelBox box)
  {
    // A flat two-sided pane (not a cube): no end faces, so the panes of a wide window meet without a seam.
    // The glass box's across-plane axis is Stride local Z, the pane's normal.
    Entity glass = context.SpawnMesh(parent, name, context.Meshes.UnitPane, LevelEntities.UnitHalfExtent, box,
                                     context.Materials.Get(EnMaterialKind.Glass, DebugAssetCatalog.GlassColor));
    glass.Get<ModelComponent>().IsShadowCaster = false;
  }

  /// <summary>
  /// Spawns an entity piece: the spawn marker, an open shelf, or the type box with its facing tab and lamp light.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Entity data read from the map.</param>
  private static void SpawnEntityPiece(RealizerContext context, string key, LilPiece piece, EntityPieceData data)
  {
    LevelMaterials materials = context.Materials;
    LevelMeshes meshes = context.Meshes;
    Color color = DebugAssetCatalog.EntityColor(key);
    var entity = new Entity($"{key} #{data.EntityId}");

    if (DebugAssetCatalog.IsSpawn(key))
    {
      SpawnMarkerParts marker = SpawnMarkerLayout.Layout(piece.Position, piece.Rotation, data);
      Material material = materials.Get(EnMaterialKind.Standard, color);
      context.SpawnMesh(entity, "Capsule", meshes.UnitCapsule, LevelEntities.UnitCapsuleHalfExtent, marker.Capsule, material);
      context.SpawnMesh(entity, "Arrow shaft", meshes.UnitCylinder, LevelEntities.UnitHalfExtent, marker.ArrowShaft, material);
      context.SpawnMesh(entity, "Arrow head", meshes.UnitCone, LevelEntities.UnitHalfExtent, marker.ArrowHead, material);
      context.ChunkEntity.AddChild(entity);
      return;
    }

    if (ShelfLayout.IsShelf(data))
    {
      // An open shelf: no tab (its open front shows the facing), no light.
      ShelfParts shelf = ShelfLayout.Layout(piece.Position, piece.Rotation, data);
      Material panelMaterial = materials.Get(EnMaterialKind.Standard, color);
      for (int index = 0; index < shelf.Panels.Count; index++)
      {
        context.SpawnBox(entity, $"Panel {index}", shelf.Panels[index], panelMaterial);
      }
      context.ChunkEntity.AddChild(entity);
      return;
    }

    EntityVisual visual = EntityLayout.Layout(piece.Position, piece.Rotation, data);
    bool isLamp = DebugAssetCatalog.LampKind(key) != EnLampKind.None;
    context.SpawnBox(entity, "Body", visual.Body, materials.Get(isLamp ? EnMaterialKind.Emissive : EnMaterialKind.Standard, color));
    if (visual.FacingTab != null)
    {
      context.SpawnBox(entity, "Tab", visual.FacingTab, materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FacingTabColor(key)));
    }
    if (visual.Light != null)
    {
      entity.AddChild(CreateLampLight(visual.Light));
    }
    context.ChunkEntity.AddChild(entity);
  }

  /// <summary>
  /// Spawns a feature piece: a staircase's steps or a ladder's rails and rungs, all in the feature's color.
  /// </summary>
  /// <param name="context">The chunk's context.</param>
  /// <param name="key">Piece key.</param>
  /// <param name="piece">The piece.</param>
  /// <param name="data">Feature data read from the map.</param>
  private static void SpawnFeaturePiece(RealizerContext context, string key, LilPiece piece, FeaturePieceData data)
  {
    Material material = context.Materials.Get(EnMaterialKind.Standard, DebugAssetCatalog.FeatureColor(key));
    var entity = new Entity($"{key} #{data.FeatureId}");

    if (DebugAssetCatalog.IsStairs(key))
    {
      StairsParts stairs = StairsLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
      for (int index = 0; index < stairs.Steps.Count; index++)
      {
        context.SpawnBox(entity, $"Step {index}", stairs.Steps[index], material);
      }
    }
    else
    {
      LadderParts ladder = LadderLayout.Layout(piece.Position, piece.Rotation, piece.Scale);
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
  /// Creates a lamp's point light entity (shadows off).
  /// </summary>
  /// <param name="placement">Where the light goes.</param>
  /// <returns>Light entity.</returns>
  private static Entity CreateLampLight(LightPlacement placement)
  {
    var light = new LightComponent
    {
      Type = new LightPoint
      {
        Radius = DebugAssetCatalog.PointLightRadius,
        Color = new ColorRgbProvider(DebugAssetCatalog.LampLightColor.ToColor3()),
        Shadow = { Enabled = false },
      },
      Intensity = DebugAssetCatalog.PointLightIntensity,
    };

    var entity = new Entity("Light") { light };
    entity.Transform.Position = placement.Position;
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
      Type = new LightAmbient { Color = new ColorRgbProvider(DebugAssetCatalog.AmbientLightColor.ToColor3()) },
      Intensity = DebugAssetCatalog.AmbientLightIntensity,
    };
    var entity = new Entity("Ambient light") { light };
    root.AddChild(entity);
    return entity;
  }

  #endregion
}
