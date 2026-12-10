using System;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Evaluation;

/// <summary>
/// Playback clock of one animation: tracks elapsed time, pre-roll and post-roll, and samples tracks at the current time.
/// Engine-free; the player script feeds it frame time and applies the poses.
/// </summary>
public sealed class MchPlayback
{
  /// <summary>Gets the animation being played; null when nothing is playing.</summary>
  public MchAnimation? Animation { get; private set; }

  /// <summary>Gets whether an animation is playing (started and not stopped; may already be finished).</summary>
  public bool IsPlaying => Animation != null;

  /// <summary>
  /// Gets the time since the start, pre-roll included, in seconds; never beyond the animation's duration. For a looping
  /// animation it wraps back to the end of pre-roll after each pass of the motion.
  /// </summary>
  public float ElapsedSeconds { get; private set; }

  /// <summary>Gets whether the playing animation reached its end (post-roll included); never true for a looping animation.</summary>
  public bool IsFinished => Animation is { Loop: false } && ElapsedSeconds >= Animation.DurationSeconds;

  /// <summary>Gets the current track time (waypoint time base): elapsed time minus pre-roll; negative during pre-roll.</summary>
  public float TrackSeconds => Animation == null ? 0f : ElapsedSeconds - Animation.PreRollSeconds;

  /// <summary>
  /// Starts an animation from its beginning, replacing any playing one.
  /// </summary>
  /// <param name="animation">Animation to play.</param>
  /// <exception cref="ArgumentNullException">The animation is null.</exception>
  public void Start(MchAnimation animation)
  {
    Animation = animation ?? throw new ArgumentNullException(nameof(animation));
    ElapsedSeconds = 0f;
  }

  /// <summary>
  /// Stops playback. Does nothing when nothing is playing.
  /// </summary>
  public void Stop()
  {
    Animation = null;
    ElapsedSeconds = 0f;
  }

  /// <summary>
  /// Moves the clock forward; stops at the animation's end, or, for a looping animation, jumps back to the start of the
  /// motion (track time 0) each time the motion ends. Does nothing when nothing is playing.
  /// </summary>
  /// <param name="deltaSeconds">Frame time in seconds; finite, at least 0.</param>
  /// <exception cref="ArgumentOutOfRangeException">The delta is negative or not finite.</exception>
  public void Advance(float deltaSeconds)
  {
    if (!float.IsFinite(deltaSeconds) || deltaSeconds < 0f)
      throw new ArgumentOutOfRangeException(nameof(deltaSeconds), deltaSeconds, "Frame time must be finite and not negative.");
    if (Animation == null) return;

    if (!Animation.Loop)
    {
      ElapsedSeconds = Math.Min(ElapsedSeconds + deltaSeconds, Animation.DurationSeconds);
      return;
    }

    // Looping: pre-roll once, then the motion repeats. The remainder also handles a delta longer than a whole pass,
    // and keeps the clock small, so precision does not degrade during long recordings.
    float elapsed = ElapsedSeconds + deltaSeconds;
    float motionEnd = Animation.PreRollSeconds + Animation.MotionSeconds;
    if (elapsed >= motionEnd)
      elapsed = Animation.PreRollSeconds + (elapsed - Animation.PreRollSeconds) % Animation.MotionSeconds;
    ElapsedSeconds = elapsed;
  }

  /// <summary>
  /// Samples one track of the playing animation at the current time.
  /// </summary>
  /// <param name="trackIndex">Index into <see cref="MchAnimation.Tracks"/>.</param>
  /// <returns>Pose of the track's target.</returns>
  /// <exception cref="InvalidOperationException">Nothing is playing.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The index is out of range.</exception>
  public MchPose SampleTrack(int trackIndex)
  {
    MchAnimation animation = Animation ?? throw new InvalidOperationException("Nothing is playing.");
    if (trackIndex < 0 || trackIndex >= animation.Tracks.Count)
      throw new ArgumentOutOfRangeException(nameof(trackIndex), trackIndex, $"The animation has {animation.Tracks.Count} track(s).");

    return MchTrackSampler.Sample(animation.Tracks[trackIndex], TrackSeconds);
  }
}
