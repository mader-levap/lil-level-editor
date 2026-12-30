using System.Numerics;
using LostInLimbo.LevelEditor.AssetGen.Catalog;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.AssetGen.Tests.Catalog;

/// <summary>
/// Tests of <see cref="BoundsRules"/>.
/// </summary>
public class BoundsRulesTests
{
  /// <summary>
  /// An opening of 1 m x 2 m with a frame of 0.1 m on the left, 0.2 m on the right and 0.3 m at the top.
  /// </summary>
  /// <param name="place">Where it stands in the wall.</param>
  /// <param name="bottom">Width of the frame at the bottom.</param>
  /// <param name="components">Its parts.</param>
  /// <returns>Opening.</returns>
  private static ThmAsset Opening(EnOpeningPlace place, float bottom, params ThmOpeningComponent[] components) => new()
  {
    Kind = EnThmAssetKind.Opening,
    Clear = new ThmClear(1f, 2f),
    Frame = new LilInset(0.1f, bottom, 0.2f, 0.3f),
    FrameProtrusion = 0.02f,
    Depth = 0.06f,
    Place = place,
    Components = components,
  };

  /// <summary>
  /// Works out the box of the asset "asked".
  /// </summary>
  /// <param name="asked">Asset.</param>
  /// <param name="openings">Other assets.</param>
  /// <returns>Box and problem.</returns>
  private static (ModelBounds? Bounds, string? Problem) Find(ThmAsset asked, params ThmAsset[] openings)
  {
    var assets = new Dictionary<string, ThmAsset> { ["asked"] = asked };
    for (int i = 0; i < openings.Length; i++) assets[$"opening{i}"] = openings[i];
    ModelBounds? bounds = BoundsRules.Find("asked", asked, assets, out string? problem);
    return (bounds, problem);
  }

  /// <summary>
  /// Checks a box.
  /// </summary>
  /// <param name="min">Expected minimum corner.</param>
  /// <param name="max">Expected maximum corner.</param>
  /// <param name="openBelow">Whether the model may reach further down.</param>
  /// <param name="actual">Box and problem.</param>
  private static void AssertBox(Vector3 min, Vector3 max, bool openBelow, (ModelBounds? Bounds, string? Problem) actual)
  {
    Assert.Null(actual.Problem);
    Assert.True(BoundsRules.IsSame(new ModelBounds(min, max, openBelow), actual.Bounds), $"{actual.Bounds}");
  }

  /// <summary>A box in the catalog is taken as it is, for every kind.</summary>
  [Theory]
  [InlineData(EnThmAssetKind.Entity)]
  [InlineData(EnThmAssetKind.OpeningPart)]
  [InlineData(EnThmAssetKind.Dressing)]
  [InlineData(EnThmAssetKind.Feature)]
  public void Box_IsTaken(EnThmAssetKind kind) =>
    // Act, Assert
    AssertBox(new(-1f, -2f, 0f), new(1f, 2f, 3f), false, Find(new ThmAsset { Kind = kind, Box = new(new(-1f, -2f, 0f), new(1f, 2f, 3f)) }));

  /// <summary>In the middle of the wall, an opening's depth is halved by it.</summary>
  [Fact]
  public void Opening_InMiddle_IsOutlineAroundMiddle() =>
    // Act, Assert
    AssertBox(new(0f, -0.03f, 0f), new(1.3f, 0.03f, 2.4f), false, Find(Opening(EnOpeningPlace.Middle, 0.1f)));

  /// <summary>At the front, it stands out of the wall's surface, and without a lower edge it may go down to the floor.</summary>
  [Fact]
  public void Opening_AtFront_StandsOutAndIsOpenBelow() =>
    // Act, Assert
    AssertBox(new(0f, -0.04f, 0f), new(1.3f, 0.02f, 2.3f), true, Find(Opening(EnOpeningPlace.Front, 0f)));

  /// <summary>A part at the back covers the outline as well.</summary>
  [Fact]
  public void Part_AtBack_IsOutline()
  {
    // Arrange
    var part = new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Depth = 0.02f };
    ThmAsset opening = Opening(EnOpeningPlace.Front, 0.1f, new ThmOpeningComponent { Asset = "ASKED", Place = EnOpeningPlace.Back });

    // Act, Assert
    AssertBox(new(0f, 0f, 0f), new(1.3f, 0.02f, 2.4f), false, Find(part, opening));
  }

  /// <summary>A part through the wall is 1 m deep and scaled later.</summary>
  [Fact]
  public void Part_Through_IsOneMeterDeep()
  {
    // Arrange
    var part = new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Stretch = EnThmAxes.Y };
    ThmAsset opening = Opening(EnOpeningPlace.Front, 0.1f, new ThmOpeningComponent { Asset = "asked", Place = EnOpeningPlace.Through });

    // Act, Assert
    AssertBox(new(0f, -0.5f, 0f), new(1.3f, 0.5f, 2.4f), false, Find(part, opening));
  }

  /// <summary>Without a lower edge, as in a door, a part through the wall may go down to the floor like the frame.</summary>
  [Fact]
  public void Part_ThroughWithoutLowerEdge_IsOpenBelow()
  {
    // Arrange
    var part = new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Stretch = EnThmAxes.Y };
    ThmAsset opening = Opening(EnOpeningPlace.Front, 0f, new ThmOpeningComponent { Asset = "asked", Place = EnOpeningPlace.Through });

    // Act, Assert
    AssertBox(new(0f, -0.5f, 0f), new(1.3f, 0.5f, 2.3f), true, Find(part, opening));
  }

  /// <summary>A part with an anchor fills the clear area around its pivot.</summary>
  [Fact]
  public void Part_WithAnchor_IsClearArea()
  {
    // Arrange: Hinged at the right end.
    var part = new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f };
    ThmAsset opening = Opening(EnOpeningPlace.Front, 0.1f, new ThmOpeningComponent { Asset = "asked", Place = EnOpeningPlace.Middle, Anchor = new Vector2(1f, 0f), Moves = true });

    // Act, Assert
    AssertBox(new(-1f, -0.02f, 0f), new(0f, 0.02f, 2f), false, Find(part, opening));
  }

  /// <summary>A part that is only an alternative of another one gets the box of that one's place.</summary>
  [Fact]
  public void Part_OnlyAlternative_HasBoxOfItsPlace()
  {
    // Arrange: No opening has it as its own part.
    var part = new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Depth = 0.04f };
    ThmAsset opening = Opening(EnOpeningPlace.Front, 0.1f, new ThmOpeningComponent
    {
      Asset = "other", Alternatives = [new ThmAlternative { Asset = "ASKED" }], Place = EnOpeningPlace.Middle, Anchor = new Vector2(1f, 0f), Moves = true,
    });

    // Act, Assert
    AssertBox(new(-1f, -0.02f, 0f), new(0f, 0.02f, 2f), false, Find(part, opening));
  }

  /// <summary>Openings that need different sizes of a part are told, instead of picking one.</summary>
  [Fact]
  public void Part_OfDifferentOpenings_HasNoBox()
  {
    // Arrange
    var part = new ThmAsset { Kind = EnThmAssetKind.OpeningPart, Depth = 0.02f };
    var component = new ThmOpeningComponent { Asset = "asked", Place = EnOpeningPlace.Back };

    // Act
    (ModelBounds? bounds, string? problem) = Find(part, Opening(EnOpeningPlace.Front, 0.1f, component), Opening(EnOpeningPlace.Front, 0.2f, component));

    // Assert
    Assert.Null(bounds);
    Assert.Contains("opening0 and opening1", problem);
  }

  /// <summary>Walls have no box, and neither have parts that nothing uses.</summary>
  [Theory]
  [InlineData(EnThmAssetKind.Panel)]
  [InlineData(EnThmAssetKind.OpeningPart)]
  public void NoBox_HasReason(EnThmAssetKind kind)
  {
    // Act
    (ModelBounds? bounds, string? problem) = Find(new ThmAsset { Kind = kind, Depth = 0.1f });

    // Assert
    Assert.Null(bounds);
    Assert.NotNull(problem);
  }
}
