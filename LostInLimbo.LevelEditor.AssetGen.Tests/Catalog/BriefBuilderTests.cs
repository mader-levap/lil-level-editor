using LostInLimbo.LevelGen.Api.Map;
using System.Numerics;
using System.Text.Json;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Catalog;

/// <summary>
/// Tests of <see cref="BriefBuilder"/>: materials of the slots, assets that belong together, and hints for the shape.
/// </summary>
public class BriefBuilderTests
{
  #region Materials

  /// <summary>Materials that looks put into a slot are listed once each, with the looks. Other slots keep theirs.</summary>
  [Fact]
  public void Slot_ListsMaterialsOfLooks()
  {
    // Arrange
    ThmAsset chair = TestCatalogs.ChairAsset("seat", "legs") with
    {
      Variants = [Look("test.old", "w.worn"), Look("test.old", "w.broken", "c.old"), Look("test.red"), Look("test.wood", "c.plain")],
    };

    // Act
    AssetBrief brief = Catalog(null, (TestCatalogs.Chair, chair)).Brief(TestCatalogs.Chair);

    // Assert
    Assert.Equal(["test.old", "test.red"], brief.Slots[0].Replacements.Select(other => other.Material));
    Assert.Equal(["look w.worn", "look w.broken c.old"], brief.Slots[0].Replacements[0].UsedBy);
    Assert.Equal(["look 3"], brief.Slots[0].Replacements[1].UsedBy);
    Assert.Equal(("Old.", "#111111"), (brief.Slots[0].Replacements[0].Description, brief.Slots[0].Replacements[0].Color));
    Assert.Empty(brief.Slots[1].Replacements);
    Assert.Contains(BriefText.Lines(brief), line => line.Contains("look w.worn, look w.broken c.old: test.old, color #111111: Old."));
  }

  /// <summary>An asset with the same model counts too, but only with materials that the asset itself doesn't have.</summary>
  [Fact]
  public void Slot_ListsMaterialsOfAssetsWithSameModel()
  {
    // Arrange
    ThmAsset chair = TestCatalogs.ChairAsset("seat") with { Variants = [Look("test.old", "w.worn")] };
    ThmAsset twin = Made(TestCatalogs.ChairModel, "test.red") with { Variants = [Look("test.old", "w.worn")] };

    // Act
    AssetBrief brief = Catalog(null, (TestCatalogs.Chair, chair), ("test.twin", twin)).Brief(TestCatalogs.Chair);

    // Assert
    Assert.Equal(["test.twin"], brief.SharedWith);
    Assert.Equal(["look w.worn"], brief.Slots[0].Replacements[0].UsedBy);
    Assert.Equal(("test.red", "asset test.twin"), (brief.Slots[0].Replacements[1].Material, Assert.Single(brief.Slots[0].Replacements[1].UsedBy)));
    Assert.Empty(brief.Slots[0].OtherModels);
  }

  /// <summary>Other models with the slot's material are listed, also when only one of their looks has it.</summary>
  [Fact]
  public void Slot_ListsOtherModelsWithMaterial()
  {
    // Arrange
    AssetCatalog catalog = Catalog(null,
      (TestCatalogs.Chair, TestCatalogs.ChairAsset("seat")),
      ("test.table", Made("props/table", "test.wood")),
      ("test.stool", Made("props/stool", "test.red") with { Variants = [Look("test.wood", "c.plain")] }),
      ("test.shelf", Made("props/shelf", "test.red")),
      ("test.box", Made(null, "test.wood")));

    // Act
    BriefSlot slot = catalog.Brief(TestCatalogs.Chair).Slots[0];

    // Assert
    Assert.Equal(["props/stool", "props/table"], slot.OtherModels);
    Assert.True(slot.NeedsShared, "two more models use the material");
  }

  /// <summary>A slot that takes the finish of a wall needs a shared material, and the brief says what has to fit on it.</summary>
  [Fact]
  public void Slot_TakesWall_NeedsShared()
  {
    // Arrange: Nothing else uses the material.
    ThmAsset box = Made("props/box", "test.red");
    AssetCatalog catalog = Catalog(null, ("test.box", box with { MaterialSlots = [box.MaterialSlots[0] with { From = EnThmMaterialSource.Wall }] }));

    // Act
    AssetBrief brief = catalog.Brief("test.box");

    // Assert
    Assert.True(brief.Slots[0].TakesWall && brief.Slots[0].NeedsShared);
    Assert.Contains("finish of that wall", string.Join("\n", BriefText.Lines(brief)));
  }

  /// <summary>The brief says which kind of material a slot needs, unless the catalog names shared ones for all looks.</summary>
  [Fact]
  public void Text_SaysWhichMaterialIsNeeded()
  {
    // Arrange
    ThmAsset plain = TestCatalogs.ChairAsset("seat");
    ThmAsset worn = plain with { Variants = [Look("test.old", "w.worn")] };
    ThmAsset red = plain with { Variants = [Look("test.shared", "c.red")] };

    // Act, Assert: Only one model uses it.
    Assert.Contains(Lines(null, plain), line => line.Contains("may have a material of its own"));
    // Act, Assert: A look replaces it. Both have to be shared.
    Assert.Contains(Lines(null, worn), line => line.Contains("need shared materials") && line.EndsWith("test.wood, test.old"));
    // Act, Assert: Only one of them is there.
    Assert.Contains(Lines(TestCatalogs.Wood, worn), line => line.Contains("need shared materials") && line.EndsWith(": test.old"));
    // Act, Assert: Nothing is left to decide.
    Assert.DoesNotContain(Lines(TestCatalogs.Wood, red), line => line.Contains("->"));
    Assert.DoesNotContain(Lines(TestCatalogs.Wood, plain), line => line.Contains("->"));

    static IReadOnlyList<string> Lines(string? shared, ThmAsset asset) =>
      BriefText.Lines(Catalog(shared, (TestCatalogs.Chair, asset)).Brief(TestCatalogs.Chair));
  }

  /// <summary>The brief says how materials wear out, those of other looks too.</summary>
  [Fact]
  public void Slot_SaysHowItWearsOut()
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("seat") with { Variants = [Look("test.red", "c.red")] }));
    data = data with
    {
      Materials = new Dictionary<string, ThmMaterial>(data.Materials)
      {
        ["test.red"] = new() { Params = new Dictionary<string, string> { [MaterialWearSets.WearParameter] = "bark" } },
      },
    };

    // Act
    AssetBrief brief = new AssetCatalog(TestCatalogs.Theme, data).Brief(TestCatalogs.Chair);

    // Assert
    Assert.Null(brief.Slots[0].Wear);
    Assert.Equal("bark", brief.Slots[0].Replacements[0].Wear);
    Assert.Single(BriefText.Lines(brief), line => line.Contains("test.red, wears out as bark"));
  }

  /// <summary>
  /// A material with a texture set tells its image and all pictures, for people and for scripts. It needs a shared material.
  /// </summary>
  [Fact]
  public void TextureSet_IsListed_AndNeedsASharedMaterial()
  {
    // Arrange: The same material in two slots of looks: the asset's own, and one that replaces it.
    ThmAssets data = TestCatalogs.Data("paper/label", (TestCatalogs.Chair, TestCatalogs.ChairAsset("seat"))).WithTextureSet("test.wood");

    // Act
    AssetBrief brief = new AssetCatalog(TestCatalogs.Theme, data).Brief(TestCatalogs.Chair);
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(brief));

    // Assert
    BriefSlot slot = Assert.Single(brief.Slots);
    Assert.True(slot.NeedsShared);
    Assert.Equal((256, 128, 0.5f, 0.25f), (slot.TextureSet!.ImageWidth, slot.TextureSet.ImageHeight, slot.TextureSet.Width, slot.TextureSet.Height));
    Assert.Equal([new BriefTexture(0, 0, 100, 50, 1f, "Lemon"), new BriefTexture(128, 0, 100, 50, 3f, null)], slot.TextureSet.Textures);
    Assert.Equal(200.0, slot.TextureSet.PixelsPerMeter!.Value, 3);
    Assert.Contains(BriefText.Lines(brief), line => line.Contains("0.5 x 0.25 m") && line.Contains("256 x 128 pixels (100 x 50 at 0, 0 weight 1: Lemon; 100 x 50 at 128, 0 weight 3)"));
    Assert.Equal(128, json.RootElement.GetProperty("slots")[0].GetProperty("textureSet").GetProperty("textures")[1].GetProperty("left").GetInt32());
  }

  /// <summary>
  /// A material with a color set tells all colors with their weights. Scripts get the first one. It needs a shared material even if only this
  /// model uses it, because the editor doesn't tint a model's own.
  /// </summary>
  [Fact]
  public void ColorSet_IsListed_AndNeedsASharedMaterial()
  {
    // Arrange: The same material in the asset itself, and in a look.
    ThmAssets data = TestCatalogs.Data(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("seat"))).WithColorSet("test.wood");
    ThmAssets inLook = Changed(data, chair => chair with { MaterialSlots = [chair.MaterialSlots[0] with { Material = null }], Variants = [Look("test.wood", "c.red")] });

    // Act
    AssetBrief brief = new AssetCatalog(TestCatalogs.Theme, data).Brief(TestCatalogs.Chair);
    AssetBrief other = new AssetCatalog(TestCatalogs.Theme, inLook).Brief(TestCatalogs.Chair);
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(brief));

    // Assert
    BriefSlot slot = Assert.Single(brief.Slots);
    Assert.Equal("#102030", slot.Color);
    Assert.Equal([new BriefColor("#102030", 1f), new BriefColor("#405060", 3f)], slot.ColorSet!.Colors);
    Assert.True(slot.NeedsShared);
    Assert.Equal(slot.ColorSet.Colors, Assert.Single(other.Slots[0].Replacements).ColorSet!.Colors);
    foreach (AssetBrief written in new[] { brief, other })
      Assert.Contains(BriefText.Lines(written), line => line.Contains("light grey (#102030 weight 1, #405060 weight 3)"));
    JsonElement inJson = json.RootElement.GetProperty("slots")[0];
    Assert.Equal("#102030", inJson.GetProperty("color").GetString());
    Assert.Equal("#405060", inJson.GetProperty("colorSet").GetProperty("colors")[1].GetProperty("color").GetString());

    static ThmAssets Changed(ThmAssets data, Func<ThmAsset, ThmAsset> change) =>
      data with { Assets = new Dictionary<string, ThmAsset> { [TestCatalogs.Chair] = change(data.Assets[TestCatalogs.Chair]) } };
  }

  /// <summary>The text lists only some of many models.</summary>
  [Fact]
  public void Text_ShortensManyModels()
  {
    // Arrange
    AssetCatalog catalog = Catalog(null,
      [(TestCatalogs.Chair, TestCatalogs.ChairAsset("seat")), .. Enumerable.Range(1, 7).Select(i => ($"test.t{i}", Made($"props/t{i}", "test.wood")))]);

    // Act, Assert
    Assert.Contains(BriefText.Lines(catalog.Brief(TestCatalogs.Chair)), line => line.EndsWith("props/t1, props/t2, props/t3, props/t4, props/t5 and 2 more"));
  }

  #endregion

  #region Shape and relations

  /// <summary>
  /// Glass is a slot like the others. For that of a window or its part, a note says how to model the pane; that of a thing can have
  /// any shape.
  /// </summary>
  /// <param name="kind">Kind of the asset.</param>
  /// <param name="hasNote">Whether there is a note.</param>
  [Theory]
  [InlineData(EnThmAssetKind.Opening, true)]
  [InlineData(EnThmAssetKind.OpeningPart, true)]
  [InlineData(EnThmAssetKind.Entity, false)]
  public void Glass_IsSlotOfTheModel(EnThmAssetKind kind, bool hasNote)
  {
    // Arrange
    ThmAsset asset = TestCatalogs.ChairAsset("glass", "frame") with { Kind = kind };

    // Act
    AssetBrief brief = Catalog(null, (TestCatalogs.Chair, asset)).Brief(TestCatalogs.Chair);

    // Assert
    Assert.Equal(["glass", "frame"], brief.Slots.Select(slot => slot.Name));
    Assert.Equal(hasNote, brief.Notes.Any(note => note.Contains("The glass is a flat pane")));
  }

  /// <summary>Numbers of a material are told, in the text and for the Blender scripts.</summary>
  [Fact]
  public void Numbers_OfMaterial_AreTold()
  {
    // Arrange
    ThmAssets data = TestCatalogs.Data(TestCatalogs.Wood, (TestCatalogs.Chair, TestCatalogs.ChairAsset("glass")));

    // Act
    AssetBrief brief = new AssetCatalog(TestCatalogs.Theme, data.With((MaterialNumbers.OpacityParameter, "0.3"), (MaterialNumbers.RoughnessParameter, "0.1"), (MaterialNumbers.FrostParameter, "0.5"))).Brief(TestCatalogs.Chair);
    AssetBrief opaque = new AssetCatalog(TestCatalogs.Theme, data).Brief(TestCatalogs.Chair);

    // Assert
    Assert.Equal(new MaterialNumbers(0.3f, 0.1f, 0.5f), Assert.Single(brief.Slots).Numbers);
    Assert.Contains(BriefText.Lines(brief), line => line.Contains("opacity 0.3, roughness 0.1, frost 0.5"));
    Assert.Contains("\"opacity\": 0.3", BriefJson.Write(brief));
    Assert.False(Assert.Single(opaque.Slots).Numbers.IsTransparent);

    // Act, Assert: Glow and metalness, too.
    AssetBrief lamp = new AssetCatalog(TestCatalogs.Theme, data.With((MaterialNumbers.GlowParameter, "0.6"), (MaterialNumbers.MetalParameter, "1"))).Brief(TestCatalogs.Chair);
    Assert.Contains(BriefText.Lines(lamp), line => line.Contains("glow 0.6, metal 1"));

    // Act, Assert: The size of the images, which look.py reads.
    AssetBrief fine = new AssetCatalog(TestCatalogs.Theme, data.With((MaterialNumbers.RepeatParameter, "0.25"))).Brief(TestCatalogs.Chair);
    Assert.Contains(BriefText.Lines(fine), line => line.Contains("images of 0.25 m"));
    Assert.Contains("\"repeat\": 0.25", BriefJson.Write(fine));
    Assert.DoesNotContain(BriefText.Lines(opaque), line => line.Contains("opacity"));

    // Act, Assert: That it is printed, which look.py reads, too.
    AssetBrief can = new AssetCatalog(TestCatalogs.Theme, data.With((MaterialNumbers.PrintedParameter, "true"))).Brief(TestCatalogs.Chair);
    Assert.Contains(BriefText.Lines(can), line => line.Contains("printed: its color shows where the image is transparent"));
    Assert.Contains("\"isPrinted\": true", BriefJson.Write(can));
    Assert.DoesNotContain(BriefText.Lines(opaque), line => line.Contains("printed"));
  }

  /// <summary>Everything else that helps to model a lamp is there, in the text and for the Blender scripts.</summary>
  [Fact]
  public void Brief_HasHintsForShape()
  {
    // Arrange
    ThmAsset lamp = TestCatalogs.ChairAsset("body") with
    {
      Tags = ["c.modern"],
      Mount = EnThmMount.Ceiling,
      RestFaces = EnRestFaces.Bottom | EnRestFaces.XMinus,
      TopDown = "ellipse -0.2 -0.2 0.2 0.2; rect -0.1 -0.1 0.1 0.1",
      InnerBox = new(new Vector3(-0.2f, -0.2f, 0f), new Vector3(0.2f, 0.2f, 1f)),
      Light = new ThmLight { Kind = EnThmLightKind.Spot, Color = "#FFE9C8", Offset = new(0f, 0f, -0.1f), Direction = new Vector3(0f, 0f, -1f), Angle = 100f, Profile = [1f, 0.55f, 0f] },
    };

    // Act
    AssetBrief brief = Catalog(null, (TestCatalogs.Chair, lamp)).Brief(TestCatalogs.Chair);
    string text = string.Join("\n", BriefText.Lines(brief));
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(brief));

    // Assert: The text.
    Assert.Contains("c.modern", text);
    Assert.Contains("mounted on:  Ceiling", text);
    Assert.Contains("may lie on:  Bottom, XMinus", text);
    Assert.Contains($"from above:  {lamp.TopDown}", text);
    Assert.Contains("Spot, color #FFE9C8, at [0, 0, -0.1], shines to [0, 0, -1], cone of 100 degrees, brightness from there to the edge of the cone: 1 0.55 0", text);
    Assert.Contains("inner box: [-0.2, -0.2, 0] to [0.2, 0.2, 1]", text);
    // Assert: The names that guides.py reads.
    JsonElement outlines = json.RootElement.GetProperty("outlines"), light = json.RootElement.GetProperty("light");
    Assert.Equal(2, outlines.GetArrayLength());
    Assert.Equal([0.1f, 0.1f], outlines[1][0].EnumerateArray().Select(number => number.GetSingle()));
    Assert.Equal(-0.1f, light.GetProperty("position")[2].GetSingle());
    Assert.Equal(-1f, light.GetProperty("direction")[2].GetSingle());
    Assert.Equal(100f, light.GetProperty("angle").GetSingle());
  }

  /// <summary>What the catalog doesn't say isn't in the text, and the scripts find it empty.</summary>
  [Fact]
  public void Brief_WithoutHints_IsShort()
  {
    // Act
    AssetBrief brief = Catalog(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body"))).Brief(TestCatalogs.Chair);
    string text = string.Join("\n", BriefText.Lines(brief));
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(brief));

    // Assert
    Assert.All(["mounted on", "may lie on", "from above", "light:", "inner box", "related assets", "shared with"], word => Assert.DoesNotContain(word, text));
    Assert.Equal(0, json.RootElement.GetProperty("outlines").GetArrayLength());
    Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("light").ValueKind);
  }

  /// <summary>An outline that can't be read doesn't stop the brief, but is told.</summary>
  [Fact]
  public void WrongOutline_IsNoted()
  {
    // Act
    AssetBrief brief = Catalog(null, (TestCatalogs.Chair, TestCatalogs.ChairAsset("body") with { TopDown = "rect 0 0 1 1; blob" })).Brief(TestCatalogs.Chair);

    // Assert
    Assert.Empty(brief.Outlines);
    Assert.Contains(brief.Notes, note => note.Contains("\"blob\""));
  }

  /// <summary>An opening names its parts, its row and its twin, and a part names its opening.</summary>
  [Fact]
  public void Related_AreNamed()
  {
    // Arrange
    ThmAsset door = TestCatalogs.ChairAsset("body") with
    {
      Kind = EnThmAssetKind.Opening,
      Components = [new ThmOpeningComponent { Asset = "TEST.leaf", Place = EnOpeningPlace.Front, Moves = true }],
      Parts = new ThmOpeningParts { Left = "test.l", Middle = "test.m", Right = "test.r" },
      Mirror = "test.twin",
    };
    AssetCatalog catalog = Catalog(null, ("test.door", door), ("test.leaf", Made("doors/leaf", "test.wood") with { Kind = EnThmAssetKind.OpeningPart }));

    // Act, Assert
    Assert.Equal(
      ["has the part TEST.leaf (place Front, moves)", "joined in a row, it is replaced by test.l, test.m and test.r", "mirrored, it is test.twin"],
      catalog.Brief("test.door").Related);
    Assert.Equal(["is a part of test.door (place Front)"], catalog.Brief("test.leaf").Related);
  }

  /// <summary>An entity names its moving parts and how they open, a part the entities that use it, and both what to mind.</summary>
  [Fact]
  public void MovingParts_AreNamed()
  {
    // Arrange: A drawer, and a flap that turns while it slides.
    ThmAsset part = Made("props/drawer", "test.wood") with { Kind = EnThmAssetKind.EntityPart };
    ThmAsset shelf = TestCatalogs.ChairAsset("body") with
    {
      MovingParts =
      [
        new ThmMovingPart { Asset = "TEST.drawer", Position = new Vector3(0, 0.1f, 0.2f), Slide = new Vector3(0, 0.35f, 0) },
        new ThmMovingPart { Asset = "test.flap", Axis = EnDimension.X, OpenAngle = -90, Slide = new Vector3(0, 0, 0.1f) },
      ],
    };
    AssetCatalog catalog = Catalog(null, ("test.shelf", shelf), ("test.drawer", part), ("test.flap", part));

    // Act
    AssetBrief whole = catalog.Brief("test.shelf"), drawer = catalog.Brief("test.drawer");

    // Assert
    Assert.Equal(
      [
        "has the moving part TEST.drawer, closed at [0, 0.1, 0.2]; it opens by sliding [0, 0.35, 0]",
        "has the moving part test.flap, closed at [0, 0, 0]; it opens by sliding [0, 0, 0.1] and turning about X by -90 degrees (right-handed)",
      ], whole.Related);
    Assert.Equal(["is a moving part of test.shelf, closed at [0, 0.1, 0.2]; it opens by sliding [0, 0.35, 0]"], drawer.Related);
    Assert.Contains(whole.Notes, note => note.Contains("moving parts"));
    Assert.Contains(drawer.Notes, note => note.Contains("Model it closed"));
    Assert.Contains("axis", drawer.Pivot);
    // Assert: Where the parts are, for the guides and the check of the size.
    Assert.Equal(["moving part 1", "moving part 2"], whole.MovingParts.Select(box => box.Name));
    Assert.Equal((part.Box!.Min + new Vector3(0, 0.1f, 0.2f), part.Box.Max + new Vector3(0, 0.1f, 0.2f)), (whole.MovingParts[0].Min, whole.MovingParts[0].Max));
    Assert.All(whole.MovingParts, box => Assert.Contains(box, whole.Boxes));
    Assert.Empty(drawer.MovingParts);
  }

  /// <summary>An entity names what it holds and where, that one its holders, and a place for which there is nothing its tag.</summary>
  [Fact]
  public void Holds_AreNamed()
  {
    // Arrange: A rail for a towel and for something the catalog lacks.
    ThmAsset plain = TestCatalogs.ChairAsset("body"), towel = plain with { Tags = ["t.towel"] };
    ThmAsset rail = plain with { Holds = [new ThmHold { Position = new Vector3(0, 0.1f, 0.2f), Takes = "t.towel" }, new ThmHold { Takes = "t.hook" }] };
    AssetCatalog catalog = Catalog(null, ("test.rail", rail), ("test.towel", towel), ("test.towel.red", towel), ("test.other", plain));

    // Act
    AssetBrief holder = catalog.Brief("test.rail"), held = catalog.Brief("test.towel"), other = catalog.Brief("test.other");

    // Assert: Both sides, the places for the guides, and what to mind.
    Assert.Equal(["holds test.towel or test.towel.red at [0, 0.1, 0.2]", "holds what has the tag t.hook at [0, 0, 0]"], holder.Related);
    Assert.Equal([new Vector3(0, 0.1f, 0.2f), Vector3.Zero], holder.Holds);
    Assert.Contains(holder.Notes, note => note.Contains("look right without it"));
    Assert.Equal(["is held by test.rail, its pivot at [0, 0.1, 0.2] there"], held.Related);
    Assert.Empty(other.Related);
  }

  /// <summary>An asset with versions for walls names them, each version its base and the others, and all what they may rely on.</summary>
  [Fact]
  public void VersionsForWalls_AreNamed()
  {
    // Arrange: A tub and two versions, one of which writes the key of its base in another way.
    ThmAsset tub = TestCatalogs.ChairAsset("body");
    AssetCatalog catalog = Catalog(null, ("test.tub", tub), ("test.tub.back", tub with { VersionOf = "TEST.tub", NeedsWalls = EnThmSides.YMinus }),
      ("test.tub.corner", tub with { VersionOf = "test.tub", NeedsWalls = EnThmSides.YMinus | EnThmSides.XPlus }), ("test.other", tub));

    // Act
    AssetBrief free = catalog.Brief("test.tub"), corner = catalog.Brief("test.tub.corner"), other = catalog.Brief("test.other");

    // Assert: What belongs together.
    Assert.Equal(["with walls at YMinus, it is replaced by test.tub.back", "with walls at XPlus, YMinus, it is replaced by test.tub.corner"], free.Related);
    Assert.Equal(["is a version of test.tub, which needs no wall", "with walls at YMinus, it is replaced by test.tub.back"], corner.Related);
    Assert.Empty(other.Related);
    // Assert: What each may rely on.
    Assert.Contains(free.Notes, note => note.Contains("in the middle of a room"));
    Assert.Contains(corner.Notes, note => note.Contains("only where a wall touches its box at XPlus, YMinus"));
    Assert.DoesNotContain(other.Notes, note => note.Contains("wall"));
    Assert.Contains("  needs walls: XPlus, YMinus", BriefText.Lines(corner));
    Assert.DoesNotContain(BriefText.Lines(free), line => line.Contains("needs walls"));
    // Assert: Where the walls are, for the guides: flat, at those sides of the box.
    (Vector3 min, Vector3 max) = tub.Box!;
    Assert.Equal([new BriefBox("wall XPlus", min with { X = max.X }, max), new BriefBox("wall YMinus", min, max with { Y = min.Y })], corner.Walls);
    Assert.Empty(free.Walls);
    using JsonDocument json = JsonDocument.Parse(BriefJson.Write(corner));
    Assert.Equal(2, json.RootElement.GetProperty("walls").GetArrayLength());
    Assert.Equal(max.X, json.RootElement.GetProperty("walls")[0].GetProperty("min")[0].GetSingle());
  }

  /// <summary>An opening names the alternatives of a part, and an alternative its opening and what it stands for, with the same pivot.</summary>
  [Fact]
  public void Related_NameAlternatives()
  {
    // Arrange: Two alternatives, one of them written in another way.
    ThmAsset door = TestCatalogs.ChairAsset("body") with
    {
      Kind = EnThmAssetKind.Opening,
      Components =
      [
        new ThmOpeningComponent
        {
          Asset = "test.leaf", Place = EnOpeningPlace.Front, Anchor = Vector2.Zero, Moves = true,
          Alternatives = [new ThmAlternative { Asset = "TEST.glass", Weight = 0.5f }, new ThmAlternative { Asset = "test.old" }],
        },
      ],
    };
    ThmAsset part = Made("doors/leaf", "test.wood") with { Kind = EnThmAssetKind.OpeningPart };
    AssetCatalog catalog = Catalog(null, ("test.door", door), ("test.leaf", part), ("test.glass", part), ("test.old", part));

    // Act, Assert
    Assert.Equal(["has the part test.leaf (place Front, moves), or instead TEST.glass (weight 0.5) or test.old (weight 1)"], catalog.Brief("test.door").Related);
    Assert.Equal(["is a part of test.door (place Front)"], catalog.Brief("test.leaf").Related);
    Assert.Equal(["is a part of test.door (place Front), instead of test.leaf"], catalog.Brief("test.glass").Related);
    Assert.Equal(catalog.Brief("test.leaf").Pivot, catalog.Brief("test.glass").Pivot);
  }

  /// <summary>A part that turns says where its hinge is, and how it turns; one without a hinge only where its anchor is.</summary>
  [Theory]
  [InlineData(EnOpeningPlace.Middle, -0.055f, "Y = 0 is 0.055 m behind the middle of the wall.")]
  [InlineData(EnOpeningPlace.Front, 0.02f, "Y = 0 is 0.02 m in front of the wall's surface, +Y points away from it.")]
  [InlineData(EnOpeningPlace.Front, 0f, "Y = 0 is the wall's surface, +Y points away from it.")]
  public void PivotOfALeaf_IsItsHinge(EnOpeningPlace place, float depth, string expected)
  {
    // Arrange: The same leaf with and without a hinge.
    string PivotWith(ThmHinge? hinge)
    {
      ThmAsset door = TestCatalogs.ChairAsset("body") with
      {
        Kind = EnThmAssetKind.Opening,
        Components = [new ThmOpeningComponent { Asset = "test.leaf", Place = place, Anchor = Vector2.UnitX, Moves = true, Hinge = hinge }],
      };
      return Catalog(null, ("test.door", door), ("test.leaf", Made("doors/leaf", "test.wood") with { Kind = EnThmAssetKind.OpeningPart })).Brief("test.leaf").Pivot;
    }

    // Act
    string hinged = PivotWith(new ThmHinge { Offset = new Vector3(0.015f, depth, 0f), OpenAngle = -110f }), plain = PivotWith(null);

    // Assert
    Assert.StartsWith("The hinge, at (1, 0) of the clear area's width and height, and from there [0.015, ", hinged);
    Assert.Contains(expected, hinged);
    Assert.EndsWith("It turns about Z, by -110 degrees until it is open (right-handed).", hinged);
    Assert.DoesNotContain("turns", plain);
  }

  /// <summary>A threshold, which is stretched along all axes, and a strip along an edge say where they start.</summary>
  [Theory]
  [InlineData(EnThmAxes.X | EnThmAxes.Y | EnThmAxes.Z, "of the gap below the door. Y = 0 is the middle of the wall.")]
  [InlineData(EnThmAxes.None, "of the edge that it covers. Y = 0 is the surface on which it lies")]
  public void PivotOfASeam_IsItsStart(EnThmAxes stretch, string expected)
  {
    // Arrange
    ThmAsset seam = Made("doors/threshold", "test.wood") with { Kind = EnThmAssetKind.Seam, Stretch = stretch };

    // Act, Assert
    Assert.Contains(expected, Catalog(null, ("test.seam", seam)).Brief("test.seam").Pivot);
  }

  #endregion

  #region Helpers

  /// <summary>
  /// A look that puts a material into the slot <c>seat</c>.
  /// </summary>
  /// <param name="material">Key of the material.</param>
  /// <param name="tags">Tags of the look.</param>
  /// <returns>Variant.</returns>
  private static ThmVariant Look(string material, params string[] tags) =>
    new() { Tags = tags, Materials = new Dictionary<string, string> { ["seat"] = material } };

  /// <summary>
  /// An asset with one slot, <c>seat</c>.
  /// </summary>
  /// <param name="model">Id of its model; null for none.</param>
  /// <param name="material">Material of the slot.</param>
  /// <returns>Asset.</returns>
  private static ThmAsset Made(string? model, string material) => TestCatalogs.ChairAsset() with
  {
    Model = model,
    MaterialSlots = [new ThmMaterialSlot { Slot = "seat", From = EnThmMaterialSource.Fixed, Material = material }],
  };

  /// <summary>
  /// Catalog with the materials <c>test.wood</c>, <c>test.old</c>, <c>test.red</c> and <c>test.shared</c>.
  /// </summary>
  /// <param name="shared">Id of the shared material of <c>test.wood</c>; null for none. <c>test.shared</c> always has one.</param>
  /// <param name="assets">Assets by key.</param>
  /// <returns>Catalog.</returns>
  private static AssetCatalog Catalog(string? shared, params (string Key, ThmAsset Asset)[] assets)
  {
    ThmAssets data = TestCatalogs.Data(shared, assets);
    return new AssetCatalog(TestCatalogs.Theme, data with
    {
      Materials = new Dictionary<string, ThmMaterial>(data.Materials)
      {
        ["test.old"] = new() { Description = "Old.", Params = new Dictionary<string, string> { ["color"] = "#111111" } },
        ["test.red"] = new() { Params = new Dictionary<string, string> { ["color"] = "#FF0000" } },
        ["test.shared"] = new() { Params = new Dictionary<string, string> { [AssetCatalog.SharedMaterialParameter] = TestCatalogs.Wood } },
      },
    });
  }

  #endregion
}
