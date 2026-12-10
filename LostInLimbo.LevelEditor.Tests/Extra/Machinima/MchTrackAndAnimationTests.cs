using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for the validation of <see cref="MchTrack"/>, <see cref="MchTarget"/> and <see cref="MchAnimation"/>.
/// </summary>
public sealed class MchTrackAndAnimationTests
{
  /// <summary>Creates a waypoint at a time with identity rotation.</summary>
  /// <param name="time">Time in seconds.</param>
  /// <returns>Waypoint.</returns>
  private static MchWaypoint At(float time) => new(time, new Vector3(time, 0f, 0f), Quaternion.Identity);

  /// <summary>A track without waypoints is rejected.</summary>
  [Fact]
  public void Track_NoWaypoints_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => new MchTrack("t", MchTarget.MainCamera, []));
  }

  /// <summary>Waypoint times must strictly rise; equal times are rejected too.</summary>
  [Theory]
  [InlineData(1f, 0.5f)]
  [InlineData(1f, 1f)]
  public void Track_TimesNotRising_Throws(float first, float second)
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => new MchTrack("t", MchTarget.MainCamera, [At(first), At(second)]));
  }

  /// <summary>A negative first time is rejected.</summary>
  [Fact]
  public void Track_NegativeTime_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => new MchTrack("t", MchTarget.MainCamera, [At(-1f), At(1f)]));
  }

  /// <summary>The track copies the waypoint list, so changing the caller's list later has no effect.</summary>
  [Fact]
  public void Track_CopiesWaypoints()
  {
    // Arrange: A mutable list.
    var list = new List<MchWaypoint> { At(0f), At(1f) };

    // Act: Build the track, then change the list.
    var track = new MchTrack("t", MchTarget.MainCamera, list);
    list.Add(At(2f));

    // Assert: Track unchanged.
    Assert.Equal(2, track.Waypoints.Count);
    Assert.Equal(1f, track.EndSeconds);
  }

  /// <summary>
  /// Look-at and plain waypoints can be mixed: the track is accepted, reports that it uses look-at, and lists only the
  /// look-at waypoints in <see cref="MchTrack.LookAtWaypoints"/>, in time order.
  /// </summary>
  [Fact]
  public void Track_MixedLookAt_IsAllowed()
  {
    // Arrange: Plain, look-at, plain, look-at.
    MchWaypoint firstAimed = MchWaypoint.FromLookAt(1f, Vector3.Zero, new Vector3(0f, 0f, -1f));
    MchWaypoint secondAimed = MchWaypoint.FromLookAt(3f, Vector3.Zero, new Vector3(1f, 0f, -1f));

    // Act: Build the track.
    var track = new MchTrack("t", MchTarget.MainCamera, [At(0f), firstAimed, At(2f), secondAimed]);

    // Assert: Accepted; only the look-at waypoints are listed.
    Assert.True(track.UsesLookAt);
    Assert.Equal([firstAimed, secondAimed], track.LookAtWaypoints);
  }

  /// <summary>A track of look-at waypoints reports it; a track of plain ones does not and lists none.</summary>
  [Fact]
  public void Track_UsesLookAt_ReflectsWaypoints()
  {
    // Act: Build one track of each kind.
    var aimedTrack = new MchTrack(
      "a", MchTarget.MainCamera, [MchWaypoint.FromLookAt(0f, Vector3.Zero, new Vector3(0f, 0f, -1f))]);
    var plainTrack = new MchTrack("p", MchTarget.MainCamera, [At(0f)]);

    // Assert: Flag and list are correct.
    Assert.True(aimedTrack.UsesLookAt);
    Assert.Single(aimedTrack.LookAtWaypoints);
    Assert.False(plainTrack.UsesLookAt);
    Assert.Empty(plainTrack.LookAtWaypoints);
  }

  /// <summary>An entity target needs a name.</summary>
  [Fact]
  public void Target_EntityWithoutName_Throws()
  {
    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => MchTarget.Entity(" "));
  }

  /// <summary>The duration is pre-roll + the longest track + post-roll.</summary>
  [Fact]
  public void Animation_Duration_IncludesRollsAndLongestTrack()
  {
    // Arrange: Two tracks ending at 2 s and 5 s.
    var shortTrack = new MchTrack("a", MchTarget.MainCamera, [At(0f), At(2f)]);
    var longTrack = new MchTrack("b", MchTarget.Entity("Box"), [At(1f), At(5f)]);

    // Act: Build with 0.5 s pre-roll and 1 s post-roll.
    var animation = new MchAnimation("anim", [shortTrack, longTrack], preRollSeconds: 0.5f, postRollSeconds: 1f);

    // Assert: Duration is correct.
    Assert.Equal(5f, animation.MotionSeconds, MchTestHelpers.Tolerance);
    Assert.Equal(6.5f, animation.DurationSeconds, MchTestHelpers.Tolerance);
  }

  /// <summary>An animation without tracks or with a negative roll is rejected.</summary>
  [Fact]
  public void Animation_Invalid_Throws()
  {
    // Arrange: One valid track.
    var track = new MchTrack("a", MchTarget.MainCamera, [At(0f)]);

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentException>(() => new MchAnimation("anim", []));
    Assert.Throws<ArgumentOutOfRangeException>(() => new MchAnimation("anim", [track], preRollSeconds: -1f));
  }

  /// <summary>Animations do not loop unless asked to.</summary>
  [Fact]
  public void Animation_Loop_DefaultsToFalse()
  {
    // Arrange + Act: Build without the loop option.
    var animation = new MchAnimation("anim", [new MchTrack("a", MchTarget.MainCamera, [At(0f), At(1f)])]);

    // Assert: Not looping.
    Assert.False(animation.Loop);
  }

  /// <summary>A looping animation without motion (every track ends at 0 s) is rejected: there is nothing to wrap at.</summary>
  [Fact]
  public void Animation_LoopWithoutMotion_Throws()
  {
    // Arrange: A single-waypoint track at 0 s.
    var track = new MchTrack("a", MchTarget.MainCamera, [At(0f)]);

    // Act + Assert: Rejected when looping, accepted otherwise.
    Assert.Throws<ArgumentException>(() => new MchAnimation("anim", [track], loop: true));
    Assert.False(new MchAnimation("anim", [track]).Loop);
  }
}
