using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Tests for <see cref="LeafMotion"/>.
/// </summary>
public sealed class LeafMotionTests
{
  /// <summary>
  /// Something moves if it turns or slides, by numbers that make sense.
  /// </summary>
  /// <param name="angle">Angle.</param>
  /// <param name="slide">Way along X.</param>
  /// <param name="expected">Whether it moves.</param>
  [Theory]
  [InlineData(90, 0, true)]
  [InlineData(-180, 0, true)]
  [InlineData(0, -0.4f, true)]
  [InlineData(30, 0.4f, true)]
  [InlineData(0, 0, false)]
  [InlineData(181, 0.4f, false)]
  [InlineData(float.NaN, 0.4f, false)]
  [InlineData(90, float.NaN, false)]
  [InlineData(90, float.PositiveInfinity, false)]
  public void Moves_NeedsSoundNumbers(float angle, float slide, bool expected) =>
    // Act + Assert
    Assert.Equal(expected, new LeafMotion(EnDimension.Z, angle, new NumVector3(slide, 0, 0)).Moves);

  /// <summary>
  /// A hinge only turns; a moving part of an entity does what it says.
  /// </summary>
  [Fact]
  public void Of_ReadsCatalog()
  {
    // Arrange
    var part = new ThmMovingPart { Axis = EnDimension.X, OpenAngle = -45, Slide = new NumVector3(1, 2, 3) };

    // Act + Assert
    Assert.Equal(new LeafMotion(EnDimension.Y, 70, NumVector3.Zero), LeafMotion.Of(new ThmHinge { Axis = EnDimension.Y, OpenAngle = 70 }));
    Assert.Equal(new LeafMotion(EnDimension.X, -45, new NumVector3(1, 2, 3)), LeafMotion.Of(part));
  }

  /// <summary>
  /// The way grows with the openness and is given in Stride's axes: +Y of the library is -Z, and +Z is up.
  /// </summary>
  [Fact]
  public void SlideAt_IsInStrideAxes()
  {
    // Arrange
    var motion = new LeafMotion(EnDimension.Z, 0, new NumVector3(0.4f, 0.2f, 1.0f));

    // Act + Assert
    Assert.Equal(Vector3.Zero, motion.SlideAt(0));
    Assert.True(Vector3.Distance(new Vector3(0.2f, 0.5f, -0.1f), motion.SlideAt(0.5f)) < 1e-6f, $"Half open it is at {motion.SlideAt(0.5f)}.");
    Assert.Equal(Quaternion.Identity, motion.TurnAt(1));
  }
}
