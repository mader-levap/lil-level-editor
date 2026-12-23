using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Placeholder;

/// <summary>
/// Headless tests for <see cref="OpeningLayout"/>, using the library's panel rotations
/// (identity for Y faces, +90° about Z for X faces, −90° about X for Z faces).
/// </summary>
public sealed class OpeningLayoutTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Wall thickness used by the tests.</summary>
  private const float Depth = 0.2f;

  /// <summary>Finishes of the test walls: none. The layout doesn't need them.</summary>
  private static readonly OpeningFinishes Bare = OpeningFinishes.OfFace(EnDimension.Y, "", "");

  /// <summary>How far the frame stands out of each wall surface in the tests, meters.</summary>
  private const float Protrusion = 0.03f;

  /// <summary>
  /// Panel frames on each axis: axis, pivot (rect's minimum corner), panel rotation.
  /// </summary>
  public static TheoryData<EnDimension, NumVector3, NumQuaternion> Panels => new()
  {
    { EnDimension.X, new NumVector3(2, 3, 4), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f) },
    { EnDimension.Y, new NumVector3(2, 3, 4), NumQuaternion.Identity },
    { EnDimension.Z, new NumVector3(2, 3, 4), NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, -MathF.PI / 2.0f) },
  };

  /// <summary>
  /// A library-frame box: minimum and maximum corner.
  /// </summary>
  private readonly record struct LibraryBox(NumVector3 Min, NumVector3 Max);

  /// <summary>
  /// World bounds of a Stride box, in the library frame.
  /// </summary>
  private static LibraryBox Bounds(LevelBox box)
  {
    Matrix world = Matrix.Scaling(box.Scale) * Matrix.RotationQuaternion(box.Rotation) * Matrix.Translation(box.Center);
    var unit = new BoundingBox(new Vector3(-0.5f), new Vector3(0.5f));
    BoundingBox.Transform(ref unit, ref world, out BoundingBox bounds);
    // Library (x, y, z) = Stride (x, −z, y), so the Stride z extremes swap.
    return new LibraryBox(
      new NumVector3(bounds.Minimum.X, -bounds.Maximum.Z, bounds.Minimum.Y),
      new NumVector3(bounds.Maximum.X, -bounds.Minimum.Z, bounds.Maximum.Y));
  }

  /// <summary>Component of a library vector along an axis.</summary>
  private static float Along(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>
  /// In-plane axes of a panel: U and V, matching the library's panel frame (local X = U, local Z = V).
  /// </summary>
  private static (EnDimension U, EnDimension V) InPlaneAxes(EnDimension axis) => axis switch
  {
    EnDimension.X => (EnDimension.Y, EnDimension.Z),
    EnDimension.Y => (EnDimension.X, EnDimension.Z),
    _ => (EnDimension.X, EnDimension.Y),
  };

  /// <summary>
  /// Asserts a box spans the given panel-frame range along U, V and across the plane.
  /// </summary>
  private static void AssertSpan(LibraryBox box, EnDimension axis, NumVector3 pivot,
                                 (float Min, float Max) u, (float Min, float Max) v, float halfDepth)
  {
    (EnDimension uAxis, EnDimension vAxis) = InPlaneAxes(axis);
    Assert.Equal(Along(pivot, uAxis) + u.Min, Along(box.Min, uAxis), Tolerance);
    Assert.Equal(Along(pivot, uAxis) + u.Max, Along(box.Max, uAxis), Tolerance);
    Assert.Equal(Along(pivot, vAxis) + v.Min, Along(box.Min, vAxis), Tolerance);
    Assert.Equal(Along(pivot, vAxis) + v.Max, Along(box.Max, vAxis), Tolerance);
    Assert.Equal(Along(pivot, axis) - halfDepth, Along(box.Min, axis), Tolerance);
    Assert.Equal(Along(pivot, axis) + halfDepth, Along(box.Max, axis), Tolerance);
  }

  /// <summary>
  /// A door gets two full-height jambs and a lintel between them in the frame, its bottom band as the
  /// sill (threshold) between the jambs, and no glass.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_Door_JambsLintelAndThreshold(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange: 1 × 2 m door, 0.1 m jambs and lintel, 0.05 m threshold.
    var data = new OpeningPieceData(1, EnOpeningKind.Doorway, 1.0f, 2.0f, Depth, new LilInset(0.1f, 0.05f, 0.1f, 0.1f), Protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(pivot, rotation, data, withGlass: false);

    // Assert: Jambs and lintel in the frame, threshold as sill; frame stands proud of both wall surfaces.
    float halfDepth = Depth / 2.0f + Protrusion;
    Assert.Equal(3, boxes.Frame.Count);
    AssertSpan(Bounds(boxes.Frame[0]), axis, pivot, (0.0f, 0.1f), (0.0f, 2.0f), halfDepth);
    AssertSpan(Bounds(boxes.Frame[1]), axis, pivot, (0.9f, 1.0f), (0.0f, 2.0f), halfDepth);
    AssertSpan(Bounds(boxes.Frame[2]), axis, pivot, (0.1f, 0.9f), (1.9f, 2.0f), halfDepth);
    Assert.NotNull(boxes.Sill);
    AssertSpan(Bounds(boxes.Sill), axis, pivot, (0.1f, 0.9f), (0.0f, 0.05f), halfDepth);
    Assert.Null(boxes.Glass);
  }

  /// <summary>
  /// A trimmed piece (narrower than a cell, as at a corner by a thick wall) keeps every member within its width.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_TrimmedWindow_StaysWithinItsWidth(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange: 0.75 × 1 m window, 0.05 m frame all round.
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 0.75f, 1.0f, Depth, new LilInset(0.05f, 0.05f, 0.05f, 0.05f), Protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(pivot, rotation, data, withGlass: true);

    // Assert: The max-U jamb ends at the piece's width; the glass spans 0.05..0.7.
    float halfDepth = Depth / 2.0f + Protrusion;
    AssertSpan(Bounds(boxes.Frame[1]), axis, pivot, (0.7f, 0.75f), (0.0f, 1.0f), halfDepth);
    (EnDimension uAxis, _) = InPlaneAxes(axis);
    LibraryBox glass = Bounds(boxes.Glass!);
    Assert.Equal(Along(pivot, uAxis) + 0.05f, Along(glass.Min, uAxis), Tolerance);
    Assert.Equal(Along(pivot, uAxis) + 0.7f, Along(glass.Max, uAxis), Tolerance);
  }

  /// <summary>
  /// A zero bottom margin gives no sill.
  /// </summary>
  [Fact]
  public void Layout_NoBottomMargin_NoSill()
  {
    // Arrange
    var data = new OpeningPieceData(1, EnOpeningKind.Doorway, 1.0f, 2.0f, Depth, new LilInset(0.1f, 0.0f, 0.1f, 0.1f), Protrusion, Bare);

    // Act + Assert: Jambs and lintel only.
    OpeningBoxes boxes = OpeningLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, data, withGlass: false);
    Assert.Equal(3, boxes.Frame.Count);
    Assert.Null(boxes.Sill);
  }

  /// <summary>
  /// A window gets jambs, lintel and sill, and a glass pane covering exactly the clear area, centered on the plane.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_Window_FourMembersAndGlass(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange: 2 × 1 m window with distinct margins.
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 2.0f, 1.0f, Depth, new LilInset(0.1f, 0.2f, 0.15f, 0.25f), Protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(pivot, rotation, data, withGlass: true);

    // Assert: Jambs and lintel in the frame, sill on its own, glass.
    float halfDepth = Depth / 2.0f + Protrusion;
    Assert.Equal(3, boxes.Frame.Count);
    AssertSpan(Bounds(boxes.Frame[0]), axis, pivot, (0.0f, 0.1f), (0.0f, 1.0f), halfDepth);
    AssertSpan(Bounds(boxes.Frame[1]), axis, pivot, (1.85f, 2.0f), (0.0f, 1.0f), halfDepth);
    AssertSpan(Bounds(boxes.Frame[2]), axis, pivot, (0.1f, 1.85f), (0.75f, 1.0f), halfDepth);
    Assert.NotNull(boxes.Sill);
    AssertSpan(Bounds(boxes.Sill), axis, pivot, (0.1f, 1.85f), (0.0f, 0.2f), halfDepth);
    Assert.NotNull(boxes.Glass);
    AssertSpan(Bounds(boxes.Glass), axis, pivot, (0.1f, 1.85f), (0.2f, 0.75f), OpeningLayout.GlassThickness / 2.0f);
  }

  /// <summary>Inset of the wide-window part tests: 0.1 at min U, 0.2 at bottom, 0.15 at max U, 0.25 at top.</summary>
  private static readonly LilInset PartInset = new(0.1f, 0.2f, 0.15f, 0.25f);

  /// <summary>
  /// The left part of a wide window has a jamb at min U only; sill, lintel and glass reach its max-U edge.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_WindowLeftPart_NoJambAtMaxU(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange: 1 × 1 m window part.
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 1.0f, 1.0f, Depth, PartInset, Protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(pivot, rotation, data, withGlass: true, EnJoinedSides.MaxU);

    // Assert: Min-U jamb and lintel; sill, lintel and glass run from the jamb to U = 1.
    float halfDepth = Depth / 2.0f + Protrusion;
    Assert.Equal(2, boxes.Frame.Count);
    AssertSpan(Bounds(boxes.Frame[0]), axis, pivot, (0.0f, 0.1f), (0.0f, 1.0f), halfDepth);
    AssertSpan(Bounds(boxes.Frame[1]), axis, pivot, (0.1f, 1.0f), (0.75f, 1.0f), halfDepth);
    Assert.NotNull(boxes.Sill);
    AssertSpan(Bounds(boxes.Sill), axis, pivot, (0.1f, 1.0f), (0.0f, 0.2f), halfDepth);
    Assert.NotNull(boxes.Glass);
    AssertSpan(Bounds(boxes.Glass), axis, pivot, (0.1f, 1.0f), (0.2f, 0.75f), OpeningLayout.GlassThickness / 2.0f);
  }

  /// <summary>
  /// The right part of a wide window has a jamb at max U only; sill, lintel and glass reach its min-U edge.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_WindowRightPart_NoJambAtMinU(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange: 1 × 1 m window part.
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 1.0f, 1.0f, Depth, PartInset, Protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(pivot, rotation, data, withGlass: true, EnJoinedSides.MinU);

    // Assert: Max-U jamb and lintel; sill, lintel and glass run from U = 0 to the jamb.
    float halfDepth = Depth / 2.0f + Protrusion;
    Assert.Equal(2, boxes.Frame.Count);
    AssertSpan(Bounds(boxes.Frame[0]), axis, pivot, (0.85f, 1.0f), (0.0f, 1.0f), halfDepth);
    AssertSpan(Bounds(boxes.Frame[1]), axis, pivot, (0.0f, 0.85f), (0.75f, 1.0f), halfDepth);
    Assert.NotNull(boxes.Sill);
    AssertSpan(Bounds(boxes.Sill), axis, pivot, (0.0f, 0.85f), (0.0f, 0.2f), halfDepth);
    Assert.NotNull(boxes.Glass);
    AssertSpan(Bounds(boxes.Glass), axis, pivot, (0.0f, 0.85f), (0.2f, 0.75f), OpeningLayout.GlassThickness / 2.0f);
  }

  /// <summary>
  /// A middle part of a wide window has no jambs; sill, lintel and glass span its full width.
  /// </summary>
  [Theory]
  [MemberData(nameof(Panels))]
  public void Layout_WindowMiddlePart_NoJambs(EnDimension axis, NumVector3 pivot, NumQuaternion rotation)
  {
    // Arrange: 1 × 1 m window part.
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 1.0f, 1.0f, Depth, PartInset, Protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(pivot, rotation, data, withGlass: true, EnJoinedSides.MinU | EnJoinedSides.MaxU);

    // Assert: Lintel only in the frame; sill, lintel and glass run edge to edge.
    float halfDepth = Depth / 2.0f + Protrusion;
    Assert.Single(boxes.Frame);
    AssertSpan(Bounds(boxes.Frame[0]), axis, pivot, (0.0f, 1.0f), (0.75f, 1.0f), halfDepth);
    Assert.NotNull(boxes.Sill);
    AssertSpan(Bounds(boxes.Sill), axis, pivot, (0.0f, 1.0f), (0.0f, 0.2f), halfDepth);
    Assert.NotNull(boxes.Glass);
    AssertSpan(Bounds(boxes.Glass), axis, pivot, (0.0f, 1.0f), (0.2f, 0.75f), OpeningLayout.GlassThickness / 2.0f);
  }

  /// <summary>
  /// No inset gives no frame members at all.
  /// </summary>
  [Fact]
  public void Layout_NoInset_NoFrame()
  {
    // Arrange
    var data = new OpeningPieceData(1, EnOpeningKind.Doorway, 1.0f, 2.0f, Depth, default, Protrusion, Bare);

    // Act + Assert: Nothing to frame.
    Assert.Empty(OpeningLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, data, withGlass: false).Frame);
  }

  /// <summary>
  /// The map's value decides how far every frame member stands out of the wall, down to a flush frame; the glass stays.
  /// </summary>
  /// <param name="protrusion">The opening's frame protrusion.</param>
  [Theory]
  [InlineData(0.0f)]
  [InlineData(0.02f)]
  [InlineData(0.3f)]
  public void Layout_FrameProtrusion_SetsTheDepthOfEveryMember(float protrusion)
  {
    // Arrange: 1 × 1 m window, 0.1 m frame all round.
    var data = new OpeningPieceData(1, EnOpeningKind.Window, 1.0f, 1.0f, Depth, new LilInset(0.1f, 0.1f, 0.1f, 0.1f), protrusion, Bare);

    // Act
    OpeningBoxes boxes = OpeningLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, data, withGlass: true);

    // Assert: Jambs, lintel and sill reach that far out of both surfaces (Y = across the wall); the glass does not.
    Assert.Equal(3, boxes.Frame.Count);
    foreach (LevelBox member in boxes.Frame.Append(boxes.Sill!))
    {
      LibraryBox box = Bounds(member);
      Assert.Equal(-Depth / 2.0f - protrusion, box.Min.Y, Tolerance);
      Assert.Equal(Depth / 2.0f + protrusion, box.Max.Y, Tolerance);
    }
    Assert.Equal(OpeningLayout.GlassThickness / 2.0f, Bounds(boxes.Glass!).Max.Y, Tolerance);
  }

  /// <summary>
  /// A negative or non-finite frame protrusion is rejected.
  /// </summary>
  /// <param name="protrusion">Invalid protrusion.</param>
  [Theory]
  [InlineData(-0.01f)]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  public void Layout_BadFrameProtrusion_Throws(float protrusion)
  {
    // Arrange
    var data = new OpeningPieceData(1, EnOpeningKind.Doorway, 1.0f, 2.0f, Depth, default, protrusion, Bare);

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => OpeningLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, data, withGlass: false));
  }

  /// <summary>
  /// A non-positive depth is rejected.
  /// </summary>
  [Fact]
  public void Layout_ZeroDepth_Throws()
  {
    // Arrange
    var data = new OpeningPieceData(1, EnOpeningKind.Doorway, 1.0f, 2.0f, 0.0f, default, Protrusion, Bare);

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => OpeningLayout.Layout(NumVector3.Zero, NumQuaternion.Identity, data, withGlass: false));
  }
}
