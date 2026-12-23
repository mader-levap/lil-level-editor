using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="PieceKeys"/>.
/// </summary>
public sealed class PieceKeysTests
{
  /// <summary>
  /// Builds a map whose string table holds one key after the empty string.
  /// </summary>
  /// <returns>The map.</returns>
  private static LilMap BuildMap()
  {
    var map = new LilMap();
    map.Strings.Add("debug.wall");
    return map;
  }

  /// <summary>
  /// A valid index gives its string.
  /// </summary>
  [Fact]
  public void Resolve_ValidIndex_ReturnsKey()
  {
    // Arrange
    LilMap map = BuildMap();
    var piece = new LilPiece { AssetKey = map.Strings.Count - 1 };

    // Act + Assert: The key.
    Assert.Equal("debug.wall", PieceKeys.Resolve(map, piece));
  }

  /// <summary>
  /// An index outside the string table gives a placeholder naming it, never throws.
  /// </summary>
  /// <param name="index">Bad index; 99 is past the end.</param>
  [Theory]
  [InlineData(-1)]
  [InlineData(99)]
  public void Resolve_BadIndex_Placeholder(int index)
  {
    // Arrange
    var piece = new LilPiece { AssetKey = index };

    // Act + Assert: The index is named.
    Assert.Equal($"<bad key index {index}>", PieceKeys.Resolve(BuildMap(), piece));
  }
}
