using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using Stride.Core.Mathematics;
using Stride.Engine;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchPoseWriter"/>: entities reach their world poses whatever their parents do.
/// </summary>
public sealed class MchPoseWriterTests
{
  /// <summary>World pose the tests ask for.</summary>
  private static readonly MchPose Wanted = new(new Vector3(10f, 4f, 7f), Rotation(35f, -20f, 5f));

  /// <summary>
  /// Without a parent the pose is written as it is, without any rounding.
  /// </summary>
  [Fact]
  public void Write_WithoutParent_KeepsPoseExactly()
  {
    // Arrange
    var entity = new Entity("Root");

    // Act
    MchPoseWriter.Write(entity.Transform, Wanted);

    // Assert: Local pose is the world pose.
    Assert.Equal(Wanted.Position, entity.Transform.Position);
    Assert.Equal(Wanted.Rotation, entity.Transform.Rotation);
  }

  /// <summary>
  /// Below one or two parents that are moved, turned and evenly scaled the entity reaches its world pose and keeps its
  /// own scale.
  /// </summary>
  /// <param name="parents">Number of nested parents.</param>
  /// <param name="yaw">Yaw of each parent, in degrees.</param>
  /// <param name="scale">Scale of each parent.</param>
  [Theory]
  [InlineData(1, 0f, 1f)]
  [InlineData(1, 90f, 1f)]
  [InlineData(1, 0f, 2f)]
  [InlineData(1, 130f, 0.01f)]
  [InlineData(2, 40f, 1.5f)]
  public void Write_BelowParents_ReachesWorldPose(int parents, float yaw, float scale)
  {
    // Arrange: A chain of parents with the entity at its end.
    var entity = new Entity("Child");
    entity.Transform.Scale = new Vector3(3f);
    Entity top = entity;
    for (int i = 0; i < parents; i++) top = Parent(top, new Vector3(5f, 2f, -3f), Rotation(yaw, 15f, 0f), new Vector3(scale));

    // Act
    MchPoseWriter.Write(entity.Transform, Wanted);

    // Assert: At the world pose, own scale kept.
    AssertWorldPose(Wanted, entity);
    Assert.Equal(new Vector3(3f), entity.Transform.Scale);
  }

  /// <summary>
  /// Below an unevenly scaled parent the entity is still at its world position.
  /// </summary>
  [Fact]
  public void Write_BelowUnevenlyScaledParent_ReachesWorldPosition()
  {
    // Arrange
    var entity = new Entity("Child");
    Parent(entity, new Vector3(5f, 2f, -3f), Rotation(50f, 0f, 0f), new Vector3(1f, 2f, 0.5f));

    // Act
    MchPoseWriter.Write(entity.Transform, Wanted);

    // Assert: The position is right. The skewed matrix has no plain rotation to compare.
    entity.Transform.UpdateWorldMatrix();
    MchTestHelpers.AssertNear(Wanted.Position, entity.Transform.WorldMatrix.TranslationVector);
  }

  /// <summary>
  /// A parent that moved since the matrices were computed counts with its new place.
  /// </summary>
  [Fact]
  public void Write_AfterParentMoved_UsesItsNewPlace()
  {
    // Arrange: Matrices of the old place, then a move of the topmost parent.
    var entity = new Entity("Child");
    Entity parent = Parent(entity, Vector3.Zero, Quaternion.Identity, Vector3.One);
    Entity top = Parent(parent, Vector3.Zero, Quaternion.Identity, Vector3.One);
    entity.Transform.UpdateWorldMatrix();
    top.Transform.Position = new Vector3(0f, 8f, 0f);
    top.Transform.Rotation = Rotation(70f, 0f, 0f);

    // Act
    MchPoseWriter.Write(entity.Transform, Wanted);

    // Assert: At the world pose, seen from the parents' new places.
    AssertWorldPose(Wanted, entity);
  }

  /// <summary>
  /// The offset of the scene is taken into account, with and without a parent.
  /// </summary>
  /// <param name="hasParent">Whether the entity has a parent.</param>
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Write_InSceneWithOffset_ReachesWorldPose(bool hasParent)
  {
    // Arrange
    var entity = new Entity("Child");
    Entity top = hasParent ? Parent(entity, new Vector3(1f, 0f, 0f), Rotation(45f, 0f, 0f), Vector3.One) : entity;
    var scene = new Scene { Offset = new Vector3(100f, 0f, -50f) };
    scene.Entities.Add(top);

    // Act
    MchPoseWriter.Write(entity.Transform, Wanted);

    // Assert: At the world pose, offset included.
    AssertWorldPose(Wanted, entity);
  }

  /// <summary>
  /// When parent and child are both animated, both reach their poses although the child's track comes first.
  /// </summary>
  [Fact]
  public void ParentsFirst_ChildTrackFirst_BothReachTheirPoses()
  {
    // Arrange
    var child = new Entity("Child");
    Entity parent = Parent(child, Vector3.Zero, Quaternion.Identity, Vector3.One);
    TransformComponent[] targets = [child.Transform, parent.Transform];
    MchPose[] poses = [Wanted, new(new Vector3(-6f, 1f, 2f), Rotation(110f, 10f, 0f))];

    // Act
    IReadOnlyList<int> order = MchPoseWriter.ParentsFirst(targets);
    foreach (int index in order) MchPoseWriter.Write(targets[index], poses[index]);

    // Assert: The parent is written first.
    Assert.Equal([1, 0], order);
    AssertWorldPose(poses[0], child);
    AssertWorldPose(poses[1], parent);
  }

  /// <summary>
  /// Tracks without a target are left out, and tracks at the same depth keep their order.
  /// </summary>
  [Fact]
  public void ParentsFirst_SkipsMissingTargets_KeepsTrackOrder()
  {
    // Arrange: Child, nothing, another root, the parent, the other root again.
    var child = new Entity("Child");
    Entity parent = Parent(child, Vector3.Zero, Quaternion.Identity, Vector3.One);
    var other = new Entity("Other");

    // Act
    IReadOnlyList<int> order = MchPoseWriter.ParentsFirst([child.Transform, null, other.Transform, parent.Transform, other.Transform]);

    // Assert: Roots in track order, then the child.
    Assert.Equal([2, 3, 4, 0], order);
  }

  /// <summary>
  /// Null arguments are refused.
  /// </summary>
  [Fact]
  public void NullArguments_Throw()
  {
    // Act + Assert: Both methods refuse null.
    Assert.Throws<ArgumentNullException>(() => MchPoseWriter.Write(null!, Wanted));
    Assert.Throws<ArgumentNullException>(() => MchPoseWriter.ParentsFirst(null!));
  }

  /// <summary>Builds a rotation from angles.</summary>
  /// <param name="yaw">Yaw in degrees.</param>
  /// <param name="pitch">Pitch in degrees.</param>
  /// <param name="roll">Roll in degrees.</param>
  /// <returns>Rotation.</returns>
  private static Quaternion Rotation(float yaw, float pitch, float roll) => Quaternion.RotationYawPitchRoll(
    MathUtil.DegreesToRadians(yaw), MathUtil.DegreesToRadians(pitch), MathUtil.DegreesToRadians(roll));

  /// <summary>Puts an entity below a new parent.</summary>
  /// <param name="child">Entity to put below the parent.</param>
  /// <param name="position">Position of the parent.</param>
  /// <param name="rotation">Rotation of the parent.</param>
  /// <param name="scale">Scale of the parent.</param>
  /// <returns>The parent.</returns>
  private static Entity Parent(Entity child, Vector3 position, Quaternion rotation, Vector3 scale)
  {
    var parent = new Entity("Parent");
    parent.Transform.Position = position;
    parent.Transform.Rotation = rotation;
    parent.Transform.Scale = scale;
    parent.AddChild(child);
    return parent;
  }

  /// <summary>Asserts that an entity has a pose in the world, from freshly computed matrices.</summary>
  /// <param name="expected">Expected world pose.</param>
  /// <param name="entity">Entity.</param>
  private static void AssertWorldPose(MchPose expected, Entity entity)
  {
    entity.Transform.UpdateWorldMatrix();
    entity.Transform.WorldMatrix.Decompose(out _, out Quaternion rotation, out Vector3 position);
    MchTestHelpers.AssertNear(expected.Position, position);
    MchTestHelpers.AssertSameRotation(expected.Rotation, rotation);
  }
}
