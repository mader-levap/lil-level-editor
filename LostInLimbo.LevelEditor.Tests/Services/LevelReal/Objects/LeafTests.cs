using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;

/// <summary>
/// Tests for <see cref="Leaf"/>.
/// </summary>
public sealed class LeafTests
{
  /// <summary>Makes a closed leaf.</summary>
  private static Leaf Make(float angle = 90, EnDimension axis = EnDimension.Z) => new(5, 2, new ThmHinge { Axis = axis, OpenAngle = angle });

  /// <summary>
  /// A new leaf is closed and at rest.
  /// </summary>
  [Fact]
  public void New_IsClosed()
  {
    // Act
    Leaf leaf = Make();

    // Assert
    Assert.Equal((5, 2, 90.0f), (leaf.OpeningId, leaf.Number, leaf.OpenAngle));
    Assert.Equal((0.0f, 0.0f, false), (leaf.Openness, leaf.Target, leaf.IsMoving));
    Assert.False(leaf.Advance(1.0f));
    Assert.Equal(Quaternion.Identity, leaf.Turn);
  }

  /// <summary>
  /// It opens little by little, never back, and ends exactly where it was told to after its time.
  /// </summary>
  [Fact]
  public void MoveTo_OpensSlowly()
  {
    // Arrange
    Leaf leaf = Make();
    var seen = new List<float> { 0.0f };

    // Act: A little longer than it needs.
    leaf.MoveTo(1.0f);
    for (int i = 0; i < 12; i++)
      if (leaf.Advance(Leaf.SecondsToOpen / 10)) seen.Add(leaf.Openness);

    // Assert
    Assert.InRange(seen.Count, 11, 12);
    Assert.Equal(seen.Order(), seen);
    Assert.InRange(seen[5], 0.45f, 0.55f);
    Assert.Equal((1.0f, false), (leaf.Openness, leaf.IsMoving));
    Assert.False(leaf.Advance(1.0f));
  }

  /// <summary>
  /// Told otherwise on its way, it turns back from where it is and doesn't jump. A short way takes less time.
  /// </summary>
  [Fact]
  public void MoveTo_WhileMoving_StartsFromWhereItIs()
  {
    // Arrange
    Leaf leaf = Make();
    leaf.MoveTo(1.0f);
    leaf.Advance(Leaf.SecondsToOpen / 2);
    float middle = leaf.Openness;

    // Act + Assert
    leaf.MoveTo(0.0f);
    Assert.Equal(middle, leaf.Openness);
    leaf.Advance(Leaf.SecondsToOpen / 20);
    Assert.InRange(leaf.Openness, middle - 0.1f, middle);
    leaf.Advance(Leaf.SecondsToOpen / 2);
    Assert.Equal((0.0f, false), (leaf.Openness, leaf.IsMoving));
  }

  /// <summary>
  /// Toggling opens what is closed or closing, and closes what is open at all.
  /// </summary>
  [Fact]
  public void Toggle_GoesTheOtherWay()
  {
    // Arrange
    Leaf leaf = Make();
    var targets = new List<float>();

    // Act: The last one from half open.
    for (int i = 0; i < 3; i++)
    {
      leaf.Toggle();
      targets.Add(leaf.Target);
    }
    leaf.MoveTo(0.5f);
    leaf.Toggle();
    targets.Add(leaf.Target);

    // Assert
    Assert.Equal([1.0f, 0.0f, 1.0f, 0.0f], targets);
  }

  /// <summary>
  /// The angle is right-handed about the axis of the library, seen in Stride's axes: about Z, +X turns to +Y of the library, which is -Z; about
  /// X, +Z turns to -Y, which is up to +Z.
  /// </summary>
  /// <param name="axis">Axis.</param>
  /// <param name="angle">Angle.</param>
  /// <param name="from">Direction before.</param>
  /// <param name="expected">The same when it is open.</param>
  [Theory]
  [InlineData(EnDimension.Z, 90, "1 0 0", "0 0 -1")]
  [InlineData(EnDimension.Z, -90, "1 0 0", "0 0 1")]
  [InlineData(EnDimension.X, 90, "0 1 0", "0 0 1")]
  public void Turn_Open_IsRightHanded(EnDimension axis, float angle, string from, string expected)
  {
    // Arrange
    Leaf leaf = Make(angle, axis);

    // Act
    leaf.MoveTo(1.0f);
    leaf.Advance(10.0f);

    // Assert
    Vector3 turned = Vector3.Transform(Parse(from), leaf.Turn);
    Assert.True(Vector3.Distance(Parse(expected), turned) < 1e-5f, $"It points to {turned}.");

    static Vector3 Parse(string text)
    {
      float[] numbers = [.. text.Split(' ').Select(float.Parse)];
      return new Vector3(numbers[0], numbers[1], numbers[2]);
    }
  }

  /// <summary>
  /// What makes no sense is refused.
  /// </summary>
  [Fact]
  public void Wrong_IsRefused()
  {
    // Act + Assert
    Assert.Throws<ArgumentException>(() => Make(angle: 0));
    Assert.Throws<ArgumentException>(() => Make(angle: float.NaN));
    Assert.Throws<ArgumentOutOfRangeException>(() => Make().MoveTo(1.1f));
    Assert.Throws<ArgumentOutOfRangeException>(() => Make().MoveTo(float.NaN));
  }
}
