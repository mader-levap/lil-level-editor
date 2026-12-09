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
}
