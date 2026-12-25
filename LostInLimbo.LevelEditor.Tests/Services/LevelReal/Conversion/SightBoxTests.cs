using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="SightBox"/>.
/// </summary>
public sealed class SightBoxTests
{
  /// <summary>Tolerance for float comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>A box of 2 x 4 x 6 m around (10, 0, 0).</summary>
  private static readonly SightBox Straight = new(new LevelBox(new Vector3(10, 0, 0), Quaternion.Identity, new Vector3(2, 4, 6)));

  /// <summary>The same box, turned by 45° about the vertical axis.</summary>
  private static readonly SightBox Turned =
    new(new LevelBox(new Vector3(10, 0, 0), Quaternion.RotationY(MathUtil.PiOverFour), new Vector3(2, 4, 6)));

  /// <summary>
  /// A line through the box tells where it enters, also when it runs along the sides.
  /// </summary>
  [Fact]
  public void EntryOf_LineThroughBox_IsWhereItEnters()
  {
    // Act + Assert: The side at x = 9, halfway to 18.
    Assert.Equal(0.5f, Straight.EntryOf(Vector3.Zero, new Vector3(18, 0, 0))!.Value, Tolerance);
    // Act + Assert: The top, from above.
    Assert.Equal(0.8f, Straight.EntryOf(new Vector3(10, 10, 0), new Vector3(10, 0, 0))!.Value, Tolerance);
  }

  /// <summary>
  /// A line that passes by, ends before the box or starts behind it misses.
  /// </summary>
  [Fact]
  public void EntryOf_LineBesideBeforeOrBehind_IsNull()
  {
    // Act + Assert
    Assert.Null(Straight.EntryOf(new Vector3(0, 3, 0), new Vector3(20, 3, 0)));
    Assert.Null(Straight.EntryOf(Vector3.Zero, new Vector3(8.9f, 0, 0)));
    Assert.Null(Straight.EntryOf(new Vector3(11.1f, 0, 0), new Vector3(20, 0, 0)));
  }

  /// <summary>
  /// A line that starts inside is in the box at once.
  /// </summary>
  [Fact]
  public void EntryOf_StartInside_IsZero()
  {
    // Act + Assert
    Assert.Equal(0.0f, Straight.EntryOf(new Vector3(10, 0, 0), new Vector3(20, 0, 0)));
  }

  /// <summary>
  /// The rotation counts: a turned box is hit where the straight one isn't, and the other way round.
  /// </summary>
  [Fact]
  public void EntryOf_TurnedBox_FollowsTheRotation()
  {
    // Arrange: Beside the box at x = 12, up to where a corner of the turned one reaches (z = 2.83 at x = 10 + 1.41).
    (Vector3 Start, Vector3 End) beside = (new Vector3(12, 0, -5), new Vector3(12, 0, 5));
    (Vector3 Start, Vector3 End) atEnd = (new Vector3(9.1f, 0, 2.9f), new Vector3(9.1f, 5, 2.9f));

    // Act + Assert
    Assert.Null(Straight.EntryOf(beside.Start, beside.End));
    Assert.NotNull(Turned.EntryOf(beside.Start, beside.End));
    Assert.NotNull(Straight.EntryOf(atEnd.Start, atEnd.End));
    Assert.Null(Turned.EntryOf(atEnd.Start, atEnd.End));
  }

  /// <summary>
  /// The distance is that to the nearest side, edge or corner; inside it is 0.
  /// </summary>
  [Fact]
  public void DistanceTo_SideCornerAndInside()
  {
    // Act + Assert
    Assert.Equal(4.0f, Straight.DistanceTo(new Vector3(5, 0, 0)), Tolerance);
    Assert.Equal(5.0f, Straight.DistanceTo(new Vector3(11 + 3, 2 + 4, 0)), Tolerance);
    Assert.Equal(0.0f, Straight.DistanceTo(new Vector3(10.5f, 1, 2)));
    Assert.Equal(MathF.Sqrt(200.0f) - 1.0f, Turned.DistanceTo(new Vector3(0, 0, 10)), Tolerance);
  }

  /// <summary>
  /// A flat box, like an opening, can still be hit.
  /// </summary>
  [Fact]
  public void EntryOf_FlatBox_IsHit()
  {
    // Arrange
    var flat = new SightBox(new LevelBox(Vector3.Zero, Quaternion.Identity, new Vector3(1, 2, 0)));

    // Act + Assert
    Assert.Equal(0.5f, flat.EntryOf(new Vector3(0, 0, -1), new Vector3(0, 0, 1))!.Value, Tolerance);
    Assert.Null(flat.EntryOf(new Vector3(1, 0, -1), new Vector3(1, 0, 1)));
  }
}
