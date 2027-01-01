using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="SlotMaterials"/>, with assets made by hand.
/// </summary>
public sealed class SlotMaterialsTests
{
  /// <summary>Material keys of the test piece, by number; it has no third.</summary>
  private const string First = "test.first", Second = "test.second";

  /// <summary>Map with the finishes of the test piece.</summary>
  private readonly LilMap _map = new();

  /// <summary>The test piece: the base look with <see cref="First"/>, <see cref="Second"/> and none.</summary>
  private readonly LilPiece _piece;

  /// <summary>Creates the map and the piece.</summary>
  public SlotMaterialsTests()
  {
    var editor = new LevelMapEditor(_map, 1L);
    ushort first = editor.AddFinish(First), second = editor.AddFinish(Second);
    _piece = new LilPiece { Materials = new LilPieceMaterials(first, second, 0) };
  }

  /// <summary>An asset with some slots, whose only variant replaces the slot "trim".</summary>
  private static ThmAsset Asset(params ThmMaterialSlot[] slots) => new()
  {
    Kind = EnThmAssetKind.Panel, MaterialSlots = slots,
    Variants = [new ThmVariant { Materials = new Dictionary<string, string> { ["trim"] = "test.worn" } }],
  };

  /// <summary>
  /// A slot has the material it names, or the one of the piece it reads, which may be none.
  /// </summary>
  [Fact]
  public void TryResolveSlot_FixedAndPiece()
  {
    // Arrange
    (ThmMaterialSlot Slot, string Expected)[] cases =
    [
      (TestCatalogs.Fixed("body", "test.fixed"), "test.fixed"), (TestCatalogs.FromPiece("a", 0), First),
      (TestCatalogs.FromPiece("b", 1), Second), (TestCatalogs.FromPiece("c", 2), ""),
    ];

    foreach ((ThmMaterialSlot slot, string expected) in cases)
    {
      // Act
      bool ok = SlotMaterials.TryResolveSlot(_map, _piece, Asset(slot), slot, out string? key, out string? problem);

      // Assert
      Assert.True(ok, problem);
      Assert.Equal(expected, key);
    }
  }

  /// <summary>
  /// A variant replaces the material of the slots it names; the others and the base look keep theirs.
  /// </summary>
  [Theory]
  [InlineData(0, "trim", "test.fixed")]
  [InlineData(1, "trim", "test.worn")]
  [InlineData(1, "body", "test.fixed")]
  public void TryResolveSlot_Variant_ReplacesNamedSlots(int variant, string slotName, string expected)
  {
    // Arrange
    ThmMaterialSlot slot = TestCatalogs.Fixed(slotName, "test.fixed");
    _piece.Variant = variant;

    // Act
    bool ok = SlotMaterials.TryResolveSlot(_map, _piece, Asset(slot), slot, out string? key, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal(expected, key);
  }

  /// <summary>
  /// A slot that takes the finish of a wall has it in every look. Without a wall it has the material it names, or that of the look.
  /// </summary>
  [Theory]
  [InlineData(true, 0, First)]
  [InlineData(true, 1, First)]
  [InlineData(false, 0, "test.fixed")]
  [InlineData(false, 1, "test.worn")]
  public void TryResolveSlot_Wall(bool hasWall, int variant, string expected)
  {
    // Arrange
    ThmMaterialSlot slot = TestCatalogs.Fixed("trim", "test.fixed") with { From = EnThmMaterialSource.Wall };
    _piece.Variant = variant;
    if (!hasWall) _piece.Materials = default;

    // Act
    bool ok = SlotMaterials.TryResolveSlot(_map, _piece, Asset(slot), slot, out string? key, out string? problem);

    // Assert
    Assert.True(ok, problem);
    Assert.Equal(expected, key);
    Assert.Equal(hasWall, SlotMaterials.HasWallFinish(_piece, slot));
  }

  /// <summary>
  /// A side has the material of the slot that reads its number, whatever the order of the slots. Without one it has that of
  /// the first fixed slot, in the piece's look, and without any slot none.
  /// </summary>
  [Fact]
  public void TryResolveSide_FindsTheSlot()
  {
    // Arrange
    ThmMaterialSlot a = TestCatalogs.FromPiece("a", 0), b = TestCatalogs.FromPiece("b", 1);
    ThmMaterialSlot trim = TestCatalogs.Fixed("trim", "test.trim"), body = TestCatalogs.Fixed("body", "test.body");
    (ThmAsset Asset, int Variant, int Number, string Expected)[] cases =
    [
      (Asset(b, trim, a), 0, 0, First), (Asset(b, trim, a), 0, 1, Second), (Asset(trim, a), 0, 1, "test.trim"),
      (Asset(trim, body), 0, 0, "test.trim"), (Asset(body, trim), 0, 1, "test.body"), (Asset(trim, body), 1, 1, "test.worn"),
      (Asset(), 0, 0, ""), (Asset(a), 0, 1, ""),
    ];

    for (int index = 0; index < cases.Length; index++)
    {
      (ThmAsset asset, int variant, int number, string expected) = cases[index];
      _piece.Variant = variant;

      // Act
      bool ok = SlotMaterials.TryResolveSide(_map, _piece, asset, number, out string? key, out string? problem);

      // Assert
      Assert.True(ok, problem);
      Assert.True(expected == key, $"Case {index}: {key} instead of {expected}.");
    }
  }

  /// <summary>
  /// A look the asset doesn't have is reported, also when no slot depends on it.
  /// </summary>
  [Theory]
  [InlineData(-1)]
  [InlineData(2)]
  public void UnknownLook_IsReported(int variant)
  {
    // Arrange
    ThmMaterialSlot slot = TestCatalogs.FromPiece("a", 0);
    _piece.Variant = variant;

    // Act + Assert: Both ways, with a slot and without.
    Assert.False(SlotMaterials.TryResolveSlot(_map, _piece, Asset(slot), slot, out string? key, out string? problem));
    Assert.Null(key);
    Assert.Contains($"look {variant}", problem);
    Assert.False(SlotMaterials.TryResolveSide(_map, _piece, Asset(), 0, out key, out problem));
    Assert.Null(key);
    Assert.Contains($"look {variant}", problem);
  }

  /// <summary>
  /// A material index outside the map's table, a number no piece has, and a fixed slot without a material are reported.
  /// </summary>
  [Fact]
  public void UnusableSlot_IsReported()
  {
    // Arrange
    _piece.Materials = _piece.Materials with { M0 = 98, M1 = 99 };
    (ThmMaterialSlot Slot, string Expected)[] cases =
    [
      (TestCatalogs.Fixed("a", "test.fixed") with { From = EnThmMaterialSource.Wall }, "98"), (TestCatalogs.FromPiece("a", 1), "out of range"), (TestCatalogs.FromPiece("a", 3), "material 3"),
      (new ThmMaterialSlot { Slot = "a", From = EnThmMaterialSource.Fixed }, "names no material"),
    ];

    foreach ((ThmMaterialSlot slot, string expected) in cases)
    {
      // Act
      bool ok = SlotMaterials.TryResolveSlot(_map, _piece, Asset(slot), slot, out string? key, out string? problem);

      // Assert
      Assert.False(ok);
      Assert.Null(key);
      Assert.Contains(expected, problem);
    }
  }
}
