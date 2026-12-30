using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelEditor.AssetGen.Checks;
using LostInLimbo.LevelEditor.AssetGen.Glb;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Checks;

/// <summary>
/// Tests of <see cref="TextureChecks"/> and <see cref="ColorImage"/>.
/// </summary>
public class TextureChecksTests
{
  /// <summary>
  /// A model of upright squares and rectangles. Each has the whole image on it once.
  /// </summary>
  /// <param name="faces">Material, width and height in meters.</param>
  /// <returns>Model.</returns>
  private static GlbModel Model(params (string Material, float Width, float Height)[] faces)
  {
    var glb = new TestGlb();
    foreach ((string material, float width, float height) in faces)
      glb.Add([Vector3.Zero, new(width, 0f, 0f), new(width, 0f, height), new(0f, 0f, height)], null,
        [Vector2.Zero, Vector2.UnitX, Vector2.One, Vector2.UnitY], [0, 1, 2, 0, 2, 3], material);
    return GlbReader.Parse(glb.ToBytes());
  }

  /// <summary>
  /// Checks a model against 128 pixels per meter, or against a size.
  /// </summary>
  /// <param name="model">Model.</param>
  /// <param name="images">Images of the slot <c>body</c>.</param>
  /// <param name="stretch">Axes along which it is stretched.</param>
  /// <param name="wanted">Pixels per meter; null for none.</param>
  /// <param name="size">Longest side; null for none.</param>
  /// <returns>Findings.</returns>
  private static IReadOnlyList<Finding> Check(GlbModel model, ColorImage[] images, string stretch = "None", int? wanted = 128, int? size = null) =>
    [.. TextureChecks.Check("chair.glb", model, Brief(stretch) with
    {
      TextureSize = size is { } side ? new ModelLimit(side, "set for this asset") : null,
      TextureResolution = wanted is { } number ? new ModelLimit(number, "default of the catalog") : null,
    }, Mapped(images))];

  /// <summary>
  /// What the catalog says about a chair with the slots <c>body</c> and <c>legs</c>.
  /// </summary>
  /// <param name="stretch">Axes along which it is stretched.</param>
  /// <returns>Brief.</returns>
  private static AssetBrief Brief(string stretch = "None") =>
    TestCatalogs.Of((TestCatalogs.Chair, TestCatalogs.ChairAsset("body", "legs"))).Brief(TestCatalogs.Chair) with { Stretch = stretch };

  /// <summary>
  /// Images of the slot <c>body</c>.
  /// </summary>
  /// <param name="images">Images.</param>
  /// <returns>Slots.</returns>
  private static MappedSlots Mapped(ColorImage[] images)
  {
    var slots = new HashSet<string> { "body" };
    return new MappedSlots(slots, slots) { ColorImages = new Dictionary<string, IReadOnlyList<ColorImage>> { ["body"] = images } };
  }

  /// <summary>Images that cover less than 1 m are finer than others. That is wanted, so it is only told.</summary>
  [Fact]
  public void Check_WithRepeat_IsFinerOnPurpose()
  {
    // Arrange: 1 m of the model shows the image once, or four times if it covers 0.25 m.
    GlbModel model = Model(("body", 1f, 1f));
    var image = new ColorImage("fine.png", 128, 128);
    AssetBrief brief = Brief() with { TextureResolution = new ModelLimit(128, "default of the catalog") };
    AssetBrief fine = brief with { Slots = [.. brief.Slots.Select(slot => slot with { Numbers = slot.Numbers with { Repeat = 0.25f } })] };

    // Act, Assert
    Assert.Empty(TextureChecks.Check("chair.glb", model, fine, Mapped([image])));
    Assert.Contains(", 128 pixels per meter", Assert.Single(TextureChecks.Describe(model, brief, Mapped([image]))));
    Assert.Contains(", 512 pixels per meter", Assert.Single(TextureChecks.Describe(model, fine, Mapped([image]))));
  }

  /// <summary>With a size, only the longest side of the image counts, exactly, and no resolution.</summary>
  /// <param name="width">Width of the image.</param>
  /// <param name="height">Height of the image.</param>
  /// <param name="isFine">Whether nothing is said.</param>
  [Theory]
  [InlineData(512, 512, true)]
  [InlineData(512, 64, true)]
  [InlineData(64, 512, true)]
  [InlineData(1024, 512, false)]
  [InlineData(513, 512, false)]
  [InlineData(256, 256, false)]
  [InlineData(128, 128, false)]
  public void Check_WithSize_ComparesLongestSide(int width, int height, bool isFine)
  {
    // Act: On 1 square meter, 128 pixels would be the right resolution. Stretching makes no difference.
    IReadOnlyList<Finding> findings = Check(Model(("body", 1f, 1f)), [new ColorImage("a_color.png", width, height)], size: 512);
    IReadOnlyList<Finding> stretched = Check(Model(("body", 1f, 1f)), [new ColorImage("a_color.png", width, height)], stretch: "X, Z", size: 512);

    // Assert
    Assert.Equal(findings, stretched);
    if (isFine) Assert.Empty(findings);
    else
    {
      Finding finding = Assert.Single(findings);
      Assert.False(finding.IsError, "only a warning");
      Assert.Equal($"On \"body\", a_color.png has {width} x {height} pixels, but its longest side should have 512 (set for this asset).", finding.Message);
    }
  }

  /// <summary>Size and resolution of each image are told, without the resolution when it can't be measured.</summary>
  [Fact]
  public void Describe_ListsImages()
  {
    // Arrange
    ColorImage[] images = [new("plain.png", 128, 128), new("worn.png", 512, 128)];

    // Act, Assert
    Assert.Equal(["  body: plain.png, 128 x 128, 128 pixels per meter", "  body: worn.png, 512 x 128, 256 pixels per meter"],
      TextureChecks.Describe(Model(("body", 1f, 1f)), Brief(), Mapped(images)));
    Assert.Equal(["  body: plain.png, 128 x 128"], TextureChecks.Describe(Model(("body", 1f, 1f)), Brief("X, Z"), Mapped(images[..1])));
    Assert.Equal(["  body: plain.png, 128 x 128"], TextureChecks.Describe(Model(("legs", 1f, 1f)), Brief(), Mapped(images[..1])));
    Assert.Empty(TextureChecks.Describe(Model(("body", 1f, 1f)), Brief(), Mapped([])));
  }

  /// <summary>Up to 1.5 times too fine or too coarse is fine.</summary>
  /// <param name="pixels">Width and height of the image, which is on 1 square meter.</param>
  /// <param name="isFine">Whether nothing is said.</param>
  [Theory]
  [InlineData(128, true)]
  [InlineData(192, true)]
  [InlineData(193, false)]
  [InlineData(86, true)]
  [InlineData(85, false)]
  public void Check_WarnsBeyondTolerance(int pixels, bool isFine)
  {
    // Act
    IReadOnlyList<Finding> findings = Check(Model(("body", 1f, 1f)), [new ColorImage("wood_color.png", pixels, pixels)]);

    // Assert
    if (isFine) Assert.Empty(findings);
    else
    {
      Finding finding = Assert.Single(findings);
      Assert.False(finding.IsError, "only a warning");
      Assert.Equal($"On \"body\", wood_color.png has {pixels} pixels per meter, but 128 are wanted (default of the catalog).", finding.Message);
    }
  }

  /// <summary>Width and height of an image that isn't square both count.</summary>
  [Fact]
  public void Measure_ImageNotSquare_UsesBothSides()
  {
    // Act, Assert: 256 x 64 pixels on 2 x 0.5 m are 128 each way.
    Assert.Equal(128.0, TextureChecks.Measure(Model(("body", 2f, 0.5f)), "body", new ColorImage("a.png", 256, 64))!.Value, 3);
    Assert.Equal(64.0, TextureChecks.Measure(Model(("body", 2f, 0.5f)), "body", new ColorImage("a.png", 128, 32))!.Value, 3);
  }

  /// <summary>All pixels are compared with the whole area, so large surfaces count more than small ones, and those of other slots not at all.</summary>
  [Fact]
  public void Measure_SeveralSurfaces_ComparesTotals()
  {
    // Arrange: The 100 x 100 pixels are on 1 square meter, and once more on a quarter of one.
    GlbModel model = Model(("body", 1f, 1f), ("body", 0.5f, 0.5f), ("legs", 0.1f, 0.1f));

    // Act, Assert
    Assert.Equal(Math.Sqrt(2 * 100.0 * 100.0 / 1.25), TextureChecks.Measure(model, "body", new ColorImage("a.png", 100, 100))!.Value, 3);
  }

  /// <summary>Each of several images is checked.</summary>
  [Fact]
  public void Check_SeveralImages_AreAllChecked()
  {
    // Act
    IReadOnlyList<Finding> findings = Check(Model(("body", 1f, 1f)), [new("plain.png", 128, 128), new("worn.png", 512, 512), new("old.png", 32, 32)]);

    // Assert
    Assert.Equal(2, findings.Count);
    Assert.Contains("worn.png", findings[0].Message);
    Assert.Contains("old.png", findings[1].Message);
    Assert.Equal(2, Check(Model(("body", 1f, 1f)), [new("plain.png", 512, 512), new("worn.png", 256, 256), new("old.png", 32, 32)], size: 512).Count);
  }

  /// <summary>Nothing is said without a wanted resolution, for stretched models, without images, and without surfaces or texture coordinates.</summary>
  [Fact]
  public void Check_WhatCannotBeCompared_IsLeftOut()
  {
    // Arrange
    GlbModel model = Model(("body", 1f, 1f));
    ColorImage[] images = [new("wood_color.png", 1024, 1024)];
    var bare = new TestGlb();
    bare.AddBox(Vector3.Zero, Vector3.One, "body", hasTexCoords: false);

    // Act, Assert
    Assert.Single(Check(model, images));
    Assert.Empty(Check(model, images, wanted: null));
    Assert.Empty(Check(model, images, stretch: "X, Z"));
    Assert.Empty(Check(model, []));
    Assert.Empty(Check(Model(("legs", 1f, 1f)), images));
    Assert.Empty(Check(GlbReader.Parse(bare.ToBytes()), images));
  }

  /// <summary>The size of a PNG is read; anything else is no image.</summary>
  [Fact]
  public void ColorImage_ReadsOnlyPng()
  {
    // Arrange
    DirectoryInfo folder = Directory.CreateTempSubdirectory("lil-assetgen-test-");
    try
    {
      string file = Path.Combine(folder.FullName, "a_color.png");

      // Act, Assert: No file, too short, a PNG, and another beginning.
      Assert.Null(ColorImage.Read(file));
      File.WriteAllBytes(file, [0]);
      Assert.Null(ColorImage.Read(file));
      byte[] png = TestRepo.Png(300, 20);
      File.WriteAllBytes(file, png);
      Assert.Equal(new ColorImage("a_color.png", 300, 20), ColorImage.Read(file));
      png[0] = 0;
      File.WriteAllBytes(file, png);
      Assert.Null(ColorImage.Read(file));
    }
    finally
    {
      folder.Delete(recursive: true);
    }
  }
}
