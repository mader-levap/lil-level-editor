using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelEditor.Services.LevelReal.Shell;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Tests for <see cref="ModelLook"/>.
/// </summary>
public sealed class ModelLookTests
{
  /// <summary>Id of the test model.</summary>
  private const string ModelId = "props/chair";

  /// <summary>The test chair with a model. Its slots are "body" of wood and "metal" of the facade's material.</summary>
  private static ThmAsset Chair(ThmCatalog catalog) => catalog.Assets.Assets[TestCatalogs.ChairKey] with { Model = ModelId };

  /// <summary>Reads the look of a piece.</summary>
  private static ModelLook Read(ThmCatalog catalog, ThmAsset asset, LilPiece? piece = null, bool givesLight = false)
  {
    Assert.True(ModelLook.TryRead(new LilMap(), catalog, piece ?? new LilPiece(), asset, givesLight, out ModelLook? look, out string? problem), problem);
    return look;
  }

  /// <summary>
  /// Things, dressings, seams, and doors and windows with their parts are drawn as models; what is drawn in code is not.
  /// </summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="expected">Whether its model is used.</param>
  [Theory]
  [InlineData(TestCatalogs.ChairKey, true)]
  [InlineData(TestCatalogs.LampKey, true)]
  [InlineData(TestCatalogs.DoorKey, true)]
  [InlineData(TestCatalogs.LeafKey, true)]
  [InlineData(TestCatalogs.LiningKey, true)]
  [InlineData(TestCatalogs.CurtainKey, true)]
  [InlineData(TestCatalogs.LockKey, true)]
  [InlineData(TestCatalogs.WindowKey, true)]
  [InlineData(TestCatalogs.CasementKey, true)]
  [InlineData(TestCatalogs.ThresholdKey, true)]
  [InlineData(TestCatalogs.SeamKey, true)]
  [InlineData(TestCatalogs.PanelKey, false)]
  [InlineData(TestCatalogs.HalfPanelKey, false)]
  [InlineData(TestCatalogs.FillerKey, false)]
  [InlineData(TestCatalogs.StairsKey, false)]
  [InlineData(TestCatalogs.LadderKey, false)]
  public void IsUsedFor_Kinds(string key, bool expected)
  {
    // Act + Assert
    Assert.Equal(expected, ModelLook.IsUsedFor(TestCatalogs.Surfaces().Assets.Assets[key]));
  }

  /// <summary>
  /// Without a shared material the model's own may be used; should it have none, the flat color of the catalog is there.
  /// </summary>
  [Fact]
  public void TryRead_NoSharedMaterial_OwnOrFlat()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();

    // Act
    ModelLook look = Read(catalog, Chair(catalog));

    // Assert: In the order of the asset's slots.
    Assert.Equal("Game/AdvPlaceholder/Models/props/chair/chair", look.Url);
    Assert.Equal(new[]
    {
      new ModelSlotLook(null, true, EnMaterialKind.Standard, new Color(0x46, 0x50, 0x5A), null, null),
      new ModelSlotLook(null, true, EnMaterialKind.Standard, new Color(0x0A, 0x14, 0x1E), null, null),
    }, look.Slots);
    Assert.Equal(new PieceBox(new NumVector3(-0.25f, -0.25f, 0.0f), new NumVector3(0.25f, 0.25f, 0.9f)), look.Box);
  }

  /// <summary>
  /// Flat colors of what gives light glow.
  /// </summary>
  [Fact]
  public void TryRead_GivesLight_FlatColorsGlow()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();

    // Act + Assert
    Assert.All(Read(catalog, Chair(catalog), givesLight: true).Slots, slot => Assert.Equal(EnMaterialKind.Emissive, slot.FlatKind));
  }

  /// <summary>
  /// A material that names a shared one gets it in its own color. Other slots don't.
  /// </summary>
  [Fact]
  public void TryRead_SharedMaterial_WithColor()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Wood, ("color", "#102030"), (ModelLook.MaterialParameter, "wood/door"));

    // Act
    ModelLook look = Read(catalog, Chair(catalog));

    // Assert
    Assert.Equal(("Game/AdvPlaceholder/Materials/wood/door/door", new Color(0x10, 0x20, 0x30)), (look.Slots[0].SharedUrl, look.Slots[0].Color));
    Assert.Null(look.Slots[1].SharedUrl);
  }

  /// <summary>
  /// A material with a color set gets the color of the piece, and never the model's own material, which isn't tinted.
  /// </summary>
  /// <param name="hasShared">Whether the material names a shared one.</param>
  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void TryRead_ColorSet_IsTintedForThePiece(bool hasShared)
  {
    // Arrange
    ThmCatalog catalog = hasShared ? TestCatalogs.WithColorSet(TestCatalogs.Wood, (ModelLook.MaterialParameter, "wood/door")) : TestCatalogs.WithColorSet(TestCatalogs.Wood);
    int seed = TestCatalogs.SeedFor(catalog, TestCatalogs.Wood, TestCatalogs.SecondColor);

    // Act
    ModelLook look = Read(catalog, Chair(catalog), new LilPiece { SetSeed = seed });

    // Assert: The other slot has a color of its own.
    Assert.Equal((hasShared, false, new Color(0x40, 0x50, 0x60)), (look.Slots[0].SharedUrl != null, look.Slots[0].MayBeOwn, look.Slots[0].Color));
    Assert.Equal((true, new Color(0x0A, 0x14, 0x1E)), (look.Slots[1].MayBeOwn, look.Slots[1].Color));
  }

  /// <summary>
  /// A material with a texture set shows the picture of the piece, and never the model's own material. Other slots show their whole image.
  /// </summary>
  [Fact]
  public void TryRead_TextureSet_ShowsThePictureOfThePiece()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.WithTextureSet(TestCatalogs.Wood, ("color", "#FFFFFF"), (ModelLook.MaterialParameter, "label/bottle"));
    TextureArea[] areas = [.. TestCatalogs.TextureSet.Textures.Select(texture => TextureArea.Of(TestCatalogs.TextureSet, texture.Rect))];

    for (int index = 0; index < areas.Length; index++)
    {
      // Act
      ModelLook look = Read(catalog, Chair(catalog), new LilPiece { SetSeed = TestCatalogs.SeedForPicture(catalog, TestCatalogs.Wood, index) });

      // Assert
      Assert.Equal((true, false, areas[index], Color.White), (look.Slots[0].SharedUrl != null, look.Slots[0].MayBeOwn, look.Slots[0].Picture!.Value, look.Slots[0].Color));
      Assert.Equal((true, null), (look.Slots[1].MayBeOwn, look.Slots[1].Picture));
      Assert.All(look.Slots, slot => Assert.Null(slot.PictureProblem));
    }
  }

  /// <summary>
  /// A texture set that doesn't exist, which only a catalog nobody checked has, is told, and the slot gets the color of errors.
  /// </summary>
  [Fact]
  public void TryRead_UnknownTextureSet_IsAnError()
  {
    // Arrange
    const string named = "\"textureSet\":\"test.label\"";
    ThmCatalog catalog = TestCatalogs.Broken(TestCatalogs.WithTextureSet(TestCatalogs.Wood, ("color", "#FFFFFF"), (ModelLook.MaterialParameter, "label/bottle")),
                                             (named, named.Replace("test", "gone")));

    // Act
    ModelSlotLook slot = Read(catalog, Chair(catalog)).Slots[0];

    // Assert
    Assert.Equal((null, false, null, LevelRealColors.Error), (slot.SharedUrl, slot.MayBeOwn, slot.Picture, slot.Color));
    Assert.Contains("gone.label", slot.PictureProblem);
  }

  /// <summary>
  /// A variant replaces the material of one slot, so the model's own no longer fits there. The other slot keeps it.
  /// </summary>
  [Fact]
  public void TryRead_Variant_ReplacesOwnMaterial()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();

    // Act
    ModelLook look = Read(catalog, Chair(catalog), new LilPiece { Variant = 1 });

    // Assert
    Assert.Equal((false, new Color(0x64, 0x6E, 0x78)), (look.Slots[0].MayBeOwn, look.Slots[0].Color));
    Assert.True(look.Slots[1].MayBeOwn);
  }

  /// <summary>
  /// A slot that takes the finish of a wall is drawn with the pattern, color and wear of the wall. Without a wall it is drawn like any other, but
  /// never with the model's own material.
  /// </summary>
  [Fact]
  public void TryRead_Wall_TakesItsPattern()
  {
    // Arrange: The first slot of the chair takes the finish of a wall, which is concrete with a pattern.
    ThmCatalog catalog = TestCatalogs.WithParams(TestCatalogs.Concrete, (SurfacePatterns.PatternParameter, "tile.small"), (MaterialWearSets.WearParameter, TestCatalogs.CeramicWear));
    ThmAsset chair = Chair(catalog);
    chair = chair with { MaterialSlots = [chair.MaterialSlots[0] with { From = EnThmMaterialSource.Wall }, .. chair.MaterialSlots.Skip(1)] };
    var map = new LilMap();
    var atWall = new LilPiece { Materials = new LilPieceMaterials(new LevelMapEditor(map, 1L).AddFinish(TestCatalogs.Concrete), 0, 0) };

    // Act
    Assert.True(ModelLook.TryRead(map, catalog, atWall, chair, false, out ModelLook? look, out string? problem), problem);
    ModelSlotLook free = Read(catalog, chair).Slots[0];

    // Assert
    ModelSlotLook tiled = look.Slots[0];
    Assert.Equal(SurfacePatterns.Of(TestCatalogs.Concrete, catalog), tiled.Pattern);
    Assert.Equal(SurfacePatterns.TintOf(TestCatalogs.Concrete, catalog), tiled.Color);
    Assert.Equal((WearSets.Of(catalog, TestCatalogs.Concrete).Set, (string?)null, false), (tiled.Wear, tiled.PatternProblem, tiled.MayBeOwn));
    Assert.Null(look.Slots[1].Pattern);
    Assert.Equal(((SurfacePattern?)null, false, new Color(0x46, 0x50, 0x5A)), (free.Pattern, free.MayBeOwn, free.Color));
  }

  /// <summary>
  /// A slot wears out like the material it has in the look of the piece, not like that of the asset. A wrong name is told, and the
  /// model is used all the same.
  /// </summary>
  [Fact]
  public void TryRead_Wear_IsThatOfTheMaterial()
  {
    // Arrange: The variant replaces the wood of the first slot by concrete.
    ThmCatalog wood = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialWearSets.WearParameter, TestCatalogs.CeramicWear));
    ThmCatalog concrete = TestCatalogs.WithParams(TestCatalogs.Concrete, (MaterialWearSets.WearParameter, TestCatalogs.ClothWear));
    ThmCatalog wrong = TestCatalogs.Broken(wood, ("\"wear\":\"ceramic\"", "\"wear\":\"granite\""));
    var variant = new LilPiece { Variant = 1 };

    // Act + Assert
    Assert.Equal([TestCatalogs.Wear(TestCatalogs.CeramicWear), null], Read(wood, Chair(wood)).Slots.Select(slot => slot.Wear));
    Assert.Equal([null, null], Read(wood, Chair(wood), variant).Slots.Select(slot => slot.Wear));
    Assert.Equal([null, null], Read(concrete, Chair(concrete)).Slots.Select(slot => slot.Wear));
    Assert.Equal([TestCatalogs.Wear(TestCatalogs.ClothWear), null], Read(concrete, Chair(concrete), variant).Slots.Select(slot => slot.Wear));
    ModelSlotLook told = Read(wrong, Chair(wrong)).Slots[0];
    Assert.Null(told.Wear);
    Assert.Contains("granite", told.WearProblem);
  }

  /// <summary>
  /// Glass is a slot like the others. That of a window or casement is transparent also when its material doesn't say so; in a thing, a
  /// slot of that name can be anything.
  /// </summary>
  [Fact]
  public void TryRead_Glass_IsSlotAndTransparentInWindows()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces();
    ThmMaterialSlot[] slots = [TestCatalogs.Fixed("glass", TestCatalogs.Wallpaper), TestCatalogs.Fixed("frame", TestCatalogs.Concrete)];

    foreach ((string key, bool isGlass) in new[] { (TestCatalogs.WindowKey, true), (TestCatalogs.CasementKey, true), (TestCatalogs.ChairKey, false) })
    {
      // Act
      ModelLook look = Read(catalog, catalog.Assets.Assets[key] with { Model = ModelId, MaterialSlots = slots });

      // Assert
      Assert.Equal(2, look.Slots.Count);
      Assert.Equal(isGlass ? (EnMaterialKind.Glass, MaterialOpacity.Default) : (EnMaterialKind.Standard, (float?)null), (look.Slots[0].FlatKind, look.Slots[0].Opacity));
      Assert.Equal((EnMaterialKind.Standard, (float?)null, new Color(0x64, 0x6E, 0x78)), (look.Slots[1].FlatKind, look.Slots[1].Opacity, look.Slots[1].Color));
    }
  }

  /// <summary>
  /// A material with an opacity is transparent in any model, unless it glows. A wrong number is told, and the model is used all the same.
  /// </summary>
  [Fact]
  public void TryRead_Opacity_MakesTransparent()
  {
    // Arrange
    ThmCatalog right = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialOpacity.OpacityParameter, "0.85"));
    ThmCatalog wrong = TestCatalogs.WithParams(TestCatalogs.Wood, (MaterialOpacity.OpacityParameter, "0,85"));

    // Act
    ModelSlotLook glass = Read(right, Chair(right)).Slots[0], glowing = Read(right, Chair(right), givesLight: true).Slots[0], told = Read(wrong, Chair(wrong)).Slots[0];

    // Assert
    Assert.Equal((EnMaterialKind.Glass, 0.85f, (string?)null), (glass.FlatKind, glass.Opacity, glass.OpacityProblem));
    Assert.Equal(EnMaterialKind.Emissive, glowing.FlatKind);
    Assert.Equal((EnMaterialKind.Glass, MaterialOpacity.Default), (told.FlatKind, told.Opacity));
    Assert.Contains("0,85", told.OpacityProblem);
  }

  /// <summary>
  /// A model or shared material that isn't written like an id is told.
  /// </summary>
  [Fact]
  public void TryRead_WrongIds_AreTold()
  {
    // Arrange
    ThmCatalog catalog = TestCatalogs.Surfaces(), wrongMaterial = TestCatalogs.WithParams(TestCatalogs.Wood, (ModelLook.MaterialParameter, "../wood"));

    // Act + Assert
    Assert.False(ModelLook.TryRead(new LilMap(), catalog, new LilPiece(), Chair(catalog) with { Model = "../chair" }, false, out _, out string? problem));
    Assert.Contains("id", problem);
    Assert.False(ModelLook.TryRead(new LilMap(), wrongMaterial, new LilPiece(), Chair(wrongMaterial), false, out _, out problem));
    Assert.Contains("../wood", problem);
  }

  /// <summary>
  /// A model may be smaller than its box, or stick out of it by a little on any side, but not by more.
  /// </summary>
  /// <param name="grow">How far it sticks out, meters.</param>
  /// <param name="expected">Whether it fits.</param>
  [Theory]
  [InlineData(-0.1f, true)]
  [InlineData(0.0f, true)]
  [InlineData(0.004f, true)]
  [InlineData(0.006f, false)]
  public void Fits_EverySide(float grow, bool expected)
  {
    // Arrange: The box of a leaf, which lies on different sides of its pivot, in library and Stride axes.
    var look = new ModelLook("url", [], new PieceBox(new NumVector3(0.0f, -0.035f, 0.1f), new NumVector3(0.8f, 0.505f, 1.785f)));
    Vector3 min = new(0.0f, 0.1f, -0.505f), max = new(0.8f, 1.785f, 0.035f);

    for (int axis = 0; axis < 3; axis++)
    {
      Vector3 moved = Vector3.Zero;
      moved[axis] = grow;

      // Act + Assert
      Assert.Equal(expected, look.Fits(new BoundingBox(min - moved, max)));
      Assert.Equal(expected, look.Fits(new BoundingBox(min, max + moved)));
      Assert.True((look with { Box = null }).Fits(new BoundingBox(min - moved, max)), "Nothing says its size.");
    }
  }
}
