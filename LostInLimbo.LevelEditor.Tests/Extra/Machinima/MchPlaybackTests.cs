using LostInLimbo.LevelEditor.Extra.Machinima.Data;
using LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;
using LostInLimbo.LevelEditor.Extra.Machinima.Playback;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Extra.Machinima;

/// <summary>
/// Headless tests for <see cref="MchPlayback"/> (playback clock) and <see cref="MchPlaybackState"/> (shared flag).
/// </summary>
public sealed class MchPlaybackTests
{
  /// <summary>Animation with 1 s pre-roll, a 2 s move from X = 0 to X = 10, and 1 s post-roll.</summary>
  /// <returns>Animation.</returns>
  private static MchAnimation Animation() => new(
    "anim",
    [
      new MchTrack(
        "t",
        MchTarget.MainCamera,
        [new MchWaypoint(0f, Vector3.Zero, Quaternion.Identity), new MchWaypoint(2f, new Vector3(10f, 0f, 0f), Quaternion.Identity)],
        EnMchInterpolation.Linear),
    ],
    preRollSeconds: 1f,
    postRollSeconds: 1f);

  /// <summary>Same as <see cref="Animation"/>, but looping (1 s pre-roll, 2 s motion; post-roll unused).</summary>
  /// <returns>Looping animation.</returns>
  private static MchAnimation LoopingAnimation()
  {
    MchAnimation once = Animation();
    return new MchAnimation(once.Name, once.Tracks, once.PreRollSeconds, once.PostRollSeconds, loop: true);
  }

  /// <summary>A looping animation never finishes, however long it plays.</summary>
  [Fact]
  public void Advance_Looping_NeverFinishes()
  {
    // Arrange: Started looping playback.
    var playback = new MchPlayback();
    playback.Start(LoopingAnimation());

    // Act: Many frames, far past the one-pass duration (4 s).
    for (int i = 0; i < 1000; i++) playback.Advance(1f / 60f);

    // Assert: Still playing, not finished.
    Assert.True(playback.IsPlaying);
    Assert.False(playback.IsFinished);
  }

  /// <summary>
  /// At the end of the motion, track time jumps back to 0 instantly; pre-roll is not played again.
  /// </summary>
  /// <param name="delta">Single advance from the start, in seconds.</param>
  /// <param name="expectedTrackSeconds">Track time after it.</param>
  [Theory]
  [InlineData(2.5f, 1.5f)]   // inside the first pass
  [InlineData(3.5f, 0.5f)]   // just after the first wrap (pre-roll 1 + motion 2 = 3)
  [InlineData(8.25f, 1.25f)] // several passes in one delta
  public void Advance_Looping_WrapsTrackTime(float delta, float expectedTrackSeconds)
  {
    // Arrange: Started looping playback.
    var playback = new MchPlayback();
    playback.Start(LoopingAnimation());

    // Act: One big step.
    playback.Advance(delta);

    // Assert: Wrapped track time and matching pose (X moves 5 units per second).
    Assert.Equal(expectedTrackSeconds, playback.TrackSeconds, MchTestHelpers.Tolerance);
    MchTestHelpers.AssertNear(new Vector3(5f * expectedTrackSeconds, 0f, 0f), playback.SampleTrack(0).Position);
  }

  /// <summary>After a wrap the clock never goes back into pre-roll: track time stays in [0, motion).</summary>
  [Fact]
  public void Advance_Looping_PreRollOnlyOnce()
  {
    // Arrange: Started looping playback, already past the first wrap.
    var playback = new MchPlayback();
    playback.Start(LoopingAnimation());
    playback.Advance(3.1f);

    for (int i = 0; i < 500; i++)
    {
      // Act: Small frames.
      playback.Advance(0.033f);

      // Assert: Never in pre-roll again, never at or past the motion's end.
      Assert.InRange(playback.TrackSeconds, 0f, 2f - 1e-6f);
    }
  }

  /// <summary>During pre-roll the track holds its first pose.</summary>
  [Fact]
  public void Advance_DuringPreRoll_HoldsFirstPose()
  {
    // Arrange: Started playback.
    var playback = new MchPlayback();
    playback.Start(Animation());

    // Act: Half of the pre-roll.
    playback.Advance(0.5f);

    // Assert: First pose, still playing.
    MchTestHelpers.AssertNear(Vector3.Zero, playback.SampleTrack(0).Position);
    Assert.True(playback.IsPlaying);
    Assert.False(playback.IsFinished);
  }

  /// <summary>After pre-roll, track time counts from the end of pre-roll.</summary>
  [Fact]
  public void Advance_AfterPreRoll_MovesAlongTrack()
  {
    // Arrange: Started playback.
    var playback = new MchPlayback();
    playback.Start(Animation());

    // Act: 1 s pre-roll + 1 s of motion.
    playback.Advance(2f);

    // Assert: Half way.
    Assert.Equal(1f, playback.TrackSeconds, MchTestHelpers.Tolerance);
    MchTestHelpers.AssertNear(new Vector3(5f, 0f, 0f), playback.SampleTrack(0).Position);
  }

  /// <summary>The clock stops at the duration and reports finished.</summary>
  [Fact]
  public void Advance_PastDuration_FinishesAndClamps()
  {
    // Arrange: Started playback (duration 4 s).
    var playback = new MchPlayback();
    playback.Start(Animation());

    // Act: Advance well past the end.
    playback.Advance(3f);
    bool finishedEarly = playback.IsFinished;
    playback.Advance(10f);

    // Assert: Finished only at the end; elapsed clamped; last pose.
    Assert.False(finishedEarly);
    Assert.True(playback.IsFinished);
    Assert.Equal(4f, playback.ElapsedSeconds, MchTestHelpers.Tolerance);
    MchTestHelpers.AssertNear(new Vector3(10f, 0f, 0f), playback.SampleTrack(0).Position);
  }

  /// <summary>Stop ends playback; sampling then throws.</summary>
  [Fact]
  public void Stop_EndsPlayback()
  {
    // Arrange: Started playback.
    var playback = new MchPlayback();
    playback.Start(Animation());

    // Act: Stop.
    playback.Stop();

    // Assert: Not playing; sampling is invalid.
    Assert.False(playback.IsPlaying);
    Assert.False(playback.IsFinished);
    Assert.Throws<InvalidOperationException>(() => playback.SampleTrack(0));
  }

  /// <summary>A negative frame time is rejected.</summary>
  [Fact]
  public void Advance_NegativeDelta_Throws()
  {
    // Arrange: Started playback.
    var playback = new MchPlayback();
    playback.Start(Animation());

    // Act + Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => playback.Advance(-0.1f));
  }

  /// <summary>The shared flag raises its event on change only, and a stop request is cleared when the flag is set.</summary>
  [Fact]
  public void State_SetPlaying_RaisesOnChangeAndClearsRequest()
  {
    // Arrange: State with an event counter.
    var state = new MchPlaybackState();
    var raised = new List<bool>();
    state.IsPlayingChanged += (_, isPlaying) => raised.Add(isPlaying);

    // Act: Request stop while idle (ignored), start twice, request stop, stop.
    state.RequestStop();
    bool requestedWhileIdle = state.IsStopRequested;
    state.SetPlaying(true);
    state.SetPlaying(true);
    state.RequestStop();
    bool requestedWhilePlaying = state.IsStopRequested;
    state.SetPlaying(false);

    // Assert: Request only while playing; two events; request cleared.
    Assert.False(requestedWhileIdle);
    Assert.True(requestedWhilePlaying);
    Assert.Equal([true, false], raised);
    Assert.False(state.IsStopRequested);
  }

  /// <summary>A play request is taken once; a later request replaces one not yet taken.</summary>
  [Fact]
  public void State_PlayRequest_TakenOnceLatestWins()
  {
    // Arrange: State and two animations.
    var state = new MchPlaybackState();
    MchAnimation first = OneWaypointAnimation("First");
    MchAnimation second = OneWaypointAnimation("Second");

    // Act: Request twice, then take twice.
    state.RequestPlay(first);
    state.RequestPlay(second);
    bool pendingBefore = state.IsPlayRequested;
    bool tookFirst = state.TryTakePlayRequest(out MchAnimation? taken);
    bool tookAgain = state.TryTakePlayRequest(out MchAnimation? takenAgain);

    // Assert: The later request is taken once; nothing is left.
    Assert.True(pendingBefore);
    Assert.True(tookFirst);
    Assert.Same(second, taken);
    Assert.False(tookAgain);
    Assert.Null(takenAgain);
    Assert.False(state.IsPlayRequested);
  }

  /// <summary>Builds an animation of one still camera waypoint.</summary>
  /// <param name="name">Animation name.</param>
  /// <returns>Animation.</returns>
  private static MchAnimation OneWaypointAnimation(string name) =>
    new(name, [new MchTrack("Camera", MchTarget.MainCamera, [new MchWaypoint(0f, Vector3.Zero, Quaternion.Identity)])]);
}
