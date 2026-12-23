using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="FinishKeys"/>: finish index to asset key.
/// </summary>
public sealed class FinishKeysTests
{
  /// <summary>Key of the test finish.</summary>
  private const string FacadeKey = "debug.fin.facade";

  /// <summary>
  /// Builds a map with one finish.
  /// </summary>
  /// <returns>The map and the finish index.</returns>
  private static (LilMap Map, ushort Finish) BuildMap()
  {
    var map = new LilMap();
    var editor = new LevelMapEditor(map, 1L);
    ushort finish = editor.AddFinish(FacadeKey);
    return (map, finish);
  }

  /// <summary>
  /// A known finish resolves to its key.
  /// </summary>
  [Fact]
  public void TryResolve_KnownFinish_ReturnsKey()
  {
    // Arrange
    (LilMap map, ushort finish) = BuildMap();

    // Act
    bool ok = FinishKeys.TryResolve(map, finish, out string? key);

    // Assert: The finish's key.
    Assert.True(ok);
    Assert.Equal(FacadeKey, key);
  }

  /// <summary>
  /// "No finish" resolves to an empty key.
  /// </summary>
  [Fact]
  public void TryResolve_NoFinish_EmptyKey()
  {
    // Arrange
    (LilMap map, _) = BuildMap();

    // Act
    bool ok = FinishKeys.TryResolve(map, FinishKeys.NoFinish, out string? key);

    // Assert: Resolved, to an empty key.
    Assert.True(ok);
    Assert.Equal(string.Empty, key);
  }

  /// <summary>
  /// A finish index outside the finish table is rejected.
  /// </summary>
  [Fact]
  public void TryResolve_FinishOutOfRange_False()
  {
    // Arrange
    (LilMap map, _) = BuildMap();

    // Act
    bool ok = FinishKeys.TryResolve(map, (ushort)map.Finishes.Count, out string? key);

    // Assert: Rejected, no key.
    Assert.False(ok);
    Assert.Null(key);
  }

  /// <summary>
  /// A finish whose key points outside the string table is rejected, not guessed.
  /// </summary>
  /// <param name="badKey">Corrupt string index; int.MaxValue stands for "past the end".</param>
  [Theory]
  [InlineData(-1)]
  [InlineData(int.MaxValue)]
  public void TryResolve_BadStringIndex_False(int badKey)
  {
    // Arrange: Corrupt the finish's key index after it was added.
    (LilMap map, ushort finish) = BuildMap();
    map.Finishes[finish].Key = badKey == int.MaxValue ? map.Strings.Count : badKey;

    // Act
    bool ok = FinishKeys.TryResolve(map, finish, out string? key);

    // Assert: Rejected, no key.
    Assert.False(ok);
    Assert.Null(key);
  }

  /// <summary>
  /// A null map is rejected.
  /// </summary>
  [Fact]
  public void TryResolve_NullMap_Throws()
  {
    // Act + Assert: null! deliberately breaks the non-null contract to test the guard.
    Assert.Throws<ArgumentNullException>(() => FinishKeys.TryResolve(null!, 1, out _));
  }
}
