using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="FramingBounds"/>.
/// </summary>
public sealed class FramingBoundsTests
{
  /// <summary>An area box used by the tests.</summary>
  private static readonly LilBox AreaBounds = new(new LilPoint(0, 0, 0), new LilPoint(4, 3, 2));

  /// <summary>One live area with <see cref="AreaBounds"/>.</summary>
  private static readonly AreaOverlayItem[] Areas = [new AreaOverlayItem(1, 1, 0, AreaBounds, ["s.room"], 0)];

  /// <summary>
  /// Drawn chunks are merged, and the areas are then ignored.
  /// </summary>
  [Fact]
  public void Of_Chunks_MergedAreasIgnored()
  {
    // Arrange: Two chunk boxes far from the area.
    BoundingBox[] chunks =
    [
      new BoundingBox(new Vector3(10f, 0f, 0f), new Vector3(11f, 1f, 1f)),
      new BoundingBox(new Vector3(-5f, 2f, -3f), new Vector3(-4f, 3f, -2f)),
    ];

    // Act
    BoundingBox bounds = FramingBounds.Of(chunks, Areas);

    // Assert: Exactly the union of the chunks.
    Assert.Equal(new BoundingBox(new Vector3(-5f, 0f, -3f), new Vector3(11f, 3f, 1f)), bounds);
  }

  /// <summary>
  /// Without chunks the live areas are framed.
  /// </summary>
  [Fact]
  public void Of_NoChunks_AreaBounds()
  {
    // Act
    BoundingBox bounds = FramingBounds.Of([], Areas);

    // Assert: The area's cell bounds.
    Assert.Equal(OverlayLayout.CellBounds(AreaBounds), bounds);
  }

  /// <summary>
  /// Nothing drawn and no areas: nothing to frame.
  /// </summary>
  [Fact]
  public void Of_Nothing_Empty()
  {
    // Act + Assert: An empty box.
    Assert.Equal(BoundingBox.Empty, FramingBounds.Of([], []));
  }
}
