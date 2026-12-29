using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Services.Lighting.Lamps;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using Stride.Engine;
using Stride.Rendering.Lights;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="PlaceholderRealizer"/>: the paths that draw nothing, so no engine is needed. The
/// context's factories throw, which proves those paths never touch it.
/// </summary>
public sealed class PlaceholderRealizerTests
{
  /// <summary>The test face: the −Y face of cell (1, 2, 0).</summary>
  private static readonly LilFaceRef Face = new(new LilPoint(1, 2, 0), EnDimension.Y);

  /// <summary>
  /// Builds a map with one space and one piece of the given key on a closed wall face.
  /// </summary>
  /// <param name="key">Piece key.</param>
  /// <returns>The map and the space id.</returns>
  private static (LilMap Map, int SpaceId) BuildMap(string key)
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    int spaceId = editor.AddSpace();
    ushort wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "test.wall",
      Kind = EnBoundaryKind.Wall,
      Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight,
      Thickness = 0.15f,
    });
    editor.SetFace(spaceId, Face, new LilFace(wall, 0, 0, 0));
    editor.AddPiece(new LilPieceSpec
    {
      Key = key,
      SpaceId = spaceId,
      Position = new NumVector3(1, 2, 0),
      Rotation = NumQuaternion.Identity,
      Scale = NumVector3.One,
      Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(Face), 0),
    });
    return (map, spaceId);
  }

  /// <summary>
  /// A context that fails the test as soon as anything is created through it.
  /// </summary>
  /// <returns>The context.</returns>
  /// <param name="map">Map whose openings it knows; null for none.</param>
  private static RealizerContext ThrowingContext(LilMap? map = null) => new(
    () => throw new InvalidOperationException("chunk entity created"),
    () => throw new InvalidOperationException("meshes requested"),
    () => throw new InvalidOperationException("materials requested"),
    () => throw new InvalidOperationException("models requested"),
    TestCatalogs.Surfaces(),
    new Lazy<OpeningPieceIndex>(() => new OpeningPieceIndex(map ?? new LilMap(), TestCatalogs.Surfaces())));

  /// <summary>
  /// A key the placeholder does not know is reported as unknown, without drawing anything.
  /// </summary>
  [Fact]
  public void RealizePiece_UnknownKey_ReturnsUnknown()
  {
    // Arrange: A piece with a key outside the catalog.
    const string key = "test.unknown";
    (LilMap map, _) = BuildMap(key);
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key);

    // Assert: Unknown, no kind, no problem.
    Assert.Equal(EnPieceOutcome.Unknown, result.Outcome);
    Assert.Null(result.Kind);
    Assert.Null(result.Problem);
  }

  /// <summary>
  /// A panel, half panel or filler that can't be read is reported as broken with the reader's reason, without drawing anything.
  /// </summary>
  /// <param name="key">Key of an asset made of surfaces.</param>
  [Theory]
  [InlineData(TestCatalogs.PanelKey)]
  [InlineData(TestCatalogs.HalfPanelKey)]
  [InlineData(TestCatalogs.FillerKey)]
  public void RealizePiece_BrokenSurface_ReturnsBrokenWithProblem(string key)
  {
    // Arrange: Made for an entity.
    (LilMap map, _) = BuildMap(key);
    map.Pieces[0].Source = new LilPieceSource(EnPieceSource.Entity, null, null, 1);
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key);

    // Assert: Broken with the reader's reason.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Contains("source Entity", result.Problem);
  }

  /// <summary>
  /// Sound panels and half panels are drawn at once, which the context refuses.
  /// </summary>
  /// <param name="key">Key of an asset that suits a face.</param>
  [Theory]
  [InlineData(TestCatalogs.PanelKey)]
  [InlineData(TestCatalogs.ConcretePanelKey)]
  [InlineData(TestCatalogs.HalfPanelKey)]
  public void RealizePiece_SoundSurface_IsDrawn(string key)
  {
    // Arrange
    (LilMap map, _) = BuildMap(key);
    var realizer = new PlaceholderRealizer();

    // Act + Assert: Something is asked for.
    Assert.Throws<InvalidOperationException>(() => realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], key));
  }

  /// <summary>
  /// A sound piece of any other kind is drawn at once, which the context refuses. Made for something that doesn't suit its kind,
  /// it is broken.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="suitable">What such a piece is made for.</param>
  /// <param name="expected">Expected part of the problem when it is made for a wall.</param>
  [Theory]
  [InlineData(TestCatalogs.DoorKey, EnPieceSource.Opening, "not an opening")]
  [InlineData(TestCatalogs.LiningKey, EnPieceSource.Opening, "not an opening")]
  [InlineData(TestCatalogs.LockKey, EnPieceSource.Opening, "not an opening")]
  [InlineData(TestCatalogs.ThresholdKey, EnPieceSource.Opening, "not cells or an opening")]
  [InlineData(TestCatalogs.SeamKey, EnPieceSource.Cells, "not cells or an opening")]
  [InlineData(TestCatalogs.RampKey, EnPieceSource.Feature, "not a feature")]
  [InlineData(TestCatalogs.StairsKey, EnPieceSource.Feature, "not a feature")]
  [InlineData(TestCatalogs.ChairKey, EnPieceSource.Entity, "not an entity")]
  public void RealizePiece_AnyKind_IsDrawnWhenItSuitsItsSource(string key, EnPieceSource suitable, string expected)
  {
    // Arrange: One piece for each source, in the order of the enum. A door's part needs its door.
    var sources = new OpeningMap();
    int opening = sources.AddBareOpening(new LilPoint(0, 0, 0));
    if (key != TestCatalogs.DoorKey) sources.AddPiece(opening, TestCatalogs.DoorKey, NumVector3.Zero);
    int index = sources.AddPiece(opening, key, NumVector3.Zero);
    LilPiece piece = sources.Map.Pieces[index];
    (int feature, int entity) = AddStairsAndChair(sources.Editor, piece.SpaceId);
    var realizer = new PlaceholderRealizer();

    foreach (EnPieceSource source in new[] { EnPieceSource.Faces, EnPieceSource.Cells, EnPieceSource.Opening, EnPieceSource.Feature, EnPieceSource.Entity })
    {
      piece.Source = source switch
      {
        EnPieceSource.Faces => new LilPieceSource(source, null, LilFaceRect.FromFace(Face), 0),
        EnPieceSource.Cells => new LilPieceSource(source, LilBox.FromCell(default), null, 0),
        EnPieceSource.Opening => new LilPieceSource(source, null, null, opening),
        EnPieceSource.Feature => new LilPieceSource(source, null, null, feature),
        _ => new LilPieceSource(source, null, null, entity),
      };
      // A seam suits both edges and doors.
      bool isSeam = key is TestCatalogs.SeamKey or TestCatalogs.ThresholdKey;
      if (source == suitable || (isSeam && source is EnPieceSource.Cells or EnPieceSource.Opening))
      {
        // Act + Assert: Something is asked for.
        Assert.Throws<InvalidOperationException>(() => realizer.RealizePiece(ThrowingContext(sources.Map), sources.Map, index, piece, key));
        continue;
      }

      // Act + Assert: Not drawn.
      PieceRealization result = realizer.RealizePiece(ThrowingContext(sources.Map), sources.Map, index, piece, key);
      Assert.True(result.Outcome == EnPieceOutcome.Broken, $"{key} for {source}: {result.Outcome}.");
      Assert.Contains(expected, result.Problem);
    }
  }

  /// <summary>Adds a staircase and a chair without pieces, and returns their ids.</summary>
  private static (int Feature, int Entity) AddStairsAndChair(LevelMapEditor editor, int spaceId)
  {
    var room = new LilBox(new LilPoint(4, 0, 0), new LilPoint(6, 7, 4));
    editor.FillCells(spaceId, room, default);
    editor.FillOwners(spaceId, room, editor.AddArea(new LilAreaSpec { SpaceId = spaceId }));
    int feature = editor.AddFeature(new LilFeatureSpec
    {
      SpaceId = spaceId, Kind = EnFeatureKind.Stairs, Box = new LilBox(new LilPoint(4, 0, 0), new LilPoint(5, 5, 4)), Direction = EnDir.N, Shape = EnFeatureShape.Straight,
    });
    ushort type = editor.AddEntityType(new LilEntityTypeSpec { Key = TestCatalogs.ChairKey, Box = new(new NumVector3(-0.25f, -0.25f, 0), new NumVector3(0.25f, 0.25f, 0.9f)), Occupancy = EnOccupancy.Body });
    int entity = editor.AddEntity(new LilEntitySpec
    {
      Kind = EnEntityKind.Prop, Type = type, SpaceId = spaceId, Position = new NumVector3(5.5f, 0.5f, 0), Rotation = NumQuaternion.Identity, Anchor = new LilPoint(5, 0, 0), Mount = EnMount.None,
    });
    return (feature, entity);
  }

  /// <summary>
  /// The kinds in the log: one for each kind of asset, and one for thresholds.
  /// </summary>
  [Fact]
  public void KindOf_NamesEveryKind()
  {
    // Arrange
    var assets = TestCatalogs.Surfaces().Assets.Assets;
    LilPiece piece = new(), atDoor = new() { Source = new LilPieceSource(EnPieceSource.Opening, null, null, 1) };
    string[] keys = [TestCatalogs.PanelKey, TestCatalogs.HalfPanelKey, TestCatalogs.FillerKey, TestCatalogs.DoorKey, TestCatalogs.LiningKey, TestCatalogs.SeamKey, TestCatalogs.LockKey,
                     TestCatalogs.RampKey, TestCatalogs.ChairKey];

    // Act + Assert
    Assert.Equal(["panel", "half panel", "filler", "opening", "opening part", "seam", "dressing", "feature", "entity"], keys.Select(key => PlaceholderRealizer.KindOf(piece, assets[key])));
    Assert.Equal("threshold", PlaceholderRealizer.KindOf(atDoor, assets[TestCatalogs.SeamKey]));
  }

  /// <summary>
  /// A light becomes a point light, or a spot light that shines in its direction and fades over the outer fifth of its cone.
  /// </summary>
  /// <param name="x">Direction of the cone along X.</param>
  /// <param name="y">Along Y.</param>
  /// <param name="z">Along Z; all 0 for a point light.</param>
  [Theory]
  [InlineData(0, 0, 0)]
  [InlineData(1, 0, 0)]
  [InlineData(0, -1, 0)]
  [InlineData(0, 0, 1)]
  [InlineData(0, 0, -1)]
  public void CreateLight_PointOrSpot_ShinesAsDescribed(float x, float y, float z)
  {
    // Arrange
    var direction = new Vector3(x, y, z);
    bool isSpot = direction != Vector3.Zero;
    var data = new LightData(new Vector3(1, 2, 3), new Color(255, 0, 0), 5, 6, isSpot ? new LightCone(direction, 60) : null, true);

    // Act
    Entity entity = PlaceholderRealizer.CreateLight("test", data);

    // Assert
    var light = entity.Get<LightComponent>();
    Assert.Equal((data.Position, data.Intensity), (entity.Transform.Position, light.Intensity));
    var direct = Assert.IsAssignableFrom<IDirectLight>(light.Type);
    Assert.True(direct.Shadow is { Enabled: true }, "It casts no shadows.");
    if (!isSpot)
    {
      Assert.Equal(5.0f, Assert.IsType<LightPoint>(light.Type).Radius);
      return;
    }
    var spot = Assert.IsType<LightSpot>(light.Type);
    Assert.Equal((5.0f, 60.0f), (spot.Range, spot.AngleOuter));
    Assert.Equal(48.0f, spot.AngleInner, 1e-3f);
    Vector3 shines = Vector3.Transform(LightProcessor.DefaultDirection, entity.Transform.Rotation);
    Assert.True(Vector3.Distance(direction, shines) < 1e-5f, $"It shines toward {shines}.");
  }

  /// <summary>
  /// A light with a profile gets it attached, and its entity looks along the profile's axis, also for a point light.
  /// </summary>
  /// <param name="isSpot">Spot light (true) or point light (false).</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void CreateLight_Profile_IsAttachedAndTurned(bool isSpot)
  {
    // Arrange
    Vector3 axis = -Vector3.UnitY;
    float[] values = [1, 0.5f, 0];
    var data = new LightData(Vector3.Zero, Color.White, 5, 6, isSpot ? new LightCone(axis, 60) : null, true, new LightProfile(axis, values));

    // Act
    Entity entity = PlaceholderRealizer.CreateLight("test", data);

    // Assert: A spot light's replaces the fading over the outer fifth of its cone.
    LampProfile? profile = LampProfiles.Of(entity.Get<LightComponent>().Type);
    Assert.Equal(isSpot ? LampProfile.ForSpot(values, 48, 60) : LampProfile.ForPoint(values), profile);
    Vector3 looks = Vector3.Transform(LightProcessor.DefaultDirection, entity.Transform.Rotation);
    Assert.True(Vector3.Distance(axis, looks) < 1e-5f, $"It looks along {looks}.");

    // Assert: Without a profile there is none.
    Assert.Null(LampProfiles.Of(PlaceholderRealizer.CreateLight("test", data with { Profile = null }).Get<LightComponent>().Type));
  }

  /// <summary>
  /// A cone too wide for the one shadow map of a spot light becomes a point light, whose shadow map has six sides. A profile cuts out the
  /// cone, also while light profiles are switched off.
  /// </summary>
  /// <param name="angle">Full angle of the cone, degrees.</param>
  /// <param name="hasProfile">Whether the light has a profile of its own.</param>
  /// <param name="isWide">Whether it is too wide.</param>
  [Theory]
  [InlineData(150, false, false)]
  [InlineData(151, false, true)]
  [InlineData(290, false, true)]
  [InlineData(290, true, true)]
  public void CreateLight_WideCone_IsPointLightWithConeCutOut(float angle, bool hasProfile, bool isWide)
  {
    // Arrange
    Vector3 up = Vector3.UnitY;
    float[]? values = hasProfile ? [1, 0.5f] : null;
    var data = new LightData(Vector3.Zero, Color.White, 5, 6, new LightCone(up, angle), true, values == null ? null : new LightProfile(up, values));

    // Act
    Entity entity = PlaceholderRealizer.CreateLight("test", data);

    // Assert
    ILight light = entity.Get<LightComponent>().Type;
    Assert.Equal(isWide ? typeof(LightPoint) : typeof(LightSpot), light.GetType());
    Assert.Equal(isWide ? LampProfile.ForWideSpot(values, angle * 0.8f, angle) : null, LampProfiles.Of(light));
    Assert.Equal(isWide ? LampProfile.ForWideSpot(null, angle * 0.8f, angle) : null, LampProfiles.Of(light, isOn: false));
    Vector3 looks = Vector3.Transform(LightProcessor.DefaultDirection, entity.Transform.Rotation);
    Assert.True(Vector3.Distance(up, looks) < 1e-5f, $"It looks along {looks}.");
  }

  /// <summary>
  /// A light casts shadows only when it says so. A point light uses a cube map, as the other kind bends the shadows of large
  /// walls. Shadows begin close to what casts them, as our shaders need nearly no offset.
  /// </summary>
  /// <param name="isSpot">Spot light (true) or point light (false).</param>
  /// <param name="castsShadows">Whether the light says it casts shadows.</param>
  [Theory]
  [InlineData(false, true)]
  [InlineData(false, false)]
  [InlineData(true, true)]
  [InlineData(true, false)]
  public void CreateLight_CastsShadows_AsTheLightSays(bool isSpot, bool castsShadows)
  {
    // Arrange
    var data = new LightData(Vector3.Zero, Color.White, 5, 6, isSpot ? new LightCone(Vector3.UnitX, 60) : null, castsShadows);

    // Act
    Entity entity = PlaceholderRealizer.CreateLight("test", data);

    // Assert
    LightShadowMap shadow = Assert.IsAssignableFrom<IDirectLight>(entity.Get<LightComponent>().Type).Shadow;
    Assert.True(castsShadows == shadow.Enabled, $"Shadows are enabled: {shadow.Enabled}.");
    if (!isSpot) Assert.Equal(LightPointShadowMapType.CubeMap, Assert.IsType<LightPointShadowMap>(shadow).Type);
    float bias = shadow.BiasParameters.DepthBias;
    Assert.True(bias is > 0.0f and < 0.005f, $"The depth bias is {bias} m.");
    Assert.Equal(0.0f, shadow.BiasParameters.NormalOffsetScale);
  }

  /// <summary>
  /// No part of an entity that gives light casts shadows, as they would swallow its light; those of any other entity do.
  /// </summary>
  /// <param name="givesLight">Whether the entity gives light.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void LetLightOut_EntityWithTwoParts_CastsShadowsUnlessItGivesLight(bool givesLight)
  {
    // Arrange
    var entity = new Entity("test");
    for (int index = 0; index < 2; index++) entity.AddChild(new Entity($"Part {index}") { new ModelComponent() });

    // Act
    PlaceholderRealizer.LetLightOut(entity, new EntityLook(givesLight ? EnMaterialKind.Emissive : EnMaterialKind.Standard, Color.White, Color.Gray));

    // Assert
    Assert.All(entity.GetChildren(), part => Assert.True(part.Get<ModelComponent>().IsShadowCaster != givesLight, $"{part.Name} is wrong."));
  }

  /// <summary>
  /// A piece whose light makes no sense is broken, also when everything else is sound.
  /// </summary>
  [Fact]
  public void RealizePiece_SenselessLight_ReturnsBroken()
  {
    // Arrange: A sound ramp whose stretched light is infinitely far away.
    LilMap map = Conversion.FeaturePieceReaderTests.BuildMap().Editor.Map;
    map.Pieces[0].Position = new NumVector3(float.PositiveInfinity, 0, 0);

    foreach (ILevelRealizer realizer in new ILevelRealizer[] { new PlaceholderRealizer(), new AdvPlaceholderRealizer() })
    {
      // Act
      PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], TestCatalogs.RampKey);

      // Assert
      Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
      Assert.Contains("light", result.Problem);
    }
  }

  /// <summary>
  /// A staircase piece whose feature is gone is reported as broken without drawing anything.
  /// </summary>
  [Fact]
  public void RealizePiece_BrokenFeaturePiece_ReturnsBrokenWithProblem()
  {
    // Arrange: The staircase map without its feature.
    (LevelMapEditor editor, _, int featureId) = Conversion.FeaturePieceReaderTests.BuildMap();
    LilMap map = editor.Map;
    map.Features[featureId - 1].Removed = true; // RemoveFeature would drop the piece too.
    var realizer = new PlaceholderRealizer();

    // Act
    PieceRealization result = realizer.RealizePiece(ThrowingContext(), map, 0, map.Pieces[0], TestCatalogs.StairsKey);

    // Assert: Broken with the reason.
    Assert.Equal(EnPieceOutcome.Broken, result.Outcome);
    Assert.Contains("unknown or removed", result.Problem);
  }

  /// <summary>
  /// Finishing a chunk spawns nothing: the context would throw.
  /// </summary>
  [Fact]
  public void FinishLayer_TouchesNothing()
  {
    // Arrange
    var realizer = new PlaceholderRealizer();
    RealizerContext context = ThrowingContext();

    // Act
    realizer.FinishLayer(context);

    // Assert: No chunk entity.
    Assert.False(context.HasLayerEntity);
  }

  /// <summary>
  /// Finishing a draw with nothing drawn and no root, and clearing, need no engine.
  /// </summary>
  [Fact]
  public void FinishDrawAndClear_NothingDrawn_DoNotThrow()
  {
    // Arrange
    var realizer = new PlaceholderRealizer();

    // Act + Assert: Neither call needs a root or throws.
    realizer.FinishDraw(null, hasPieces: false);
    realizer.Clear();
  }
}
