using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// A whole machinima: independent tracks played together, plus holds before and after the motion.
/// </summary>
/// <remarks>
/// Timeline: pre-roll (every track holds its first pose), then the tracks (waypoint times count from here),
/// then post-roll (every track holds its last pose).
/// </remarks>
public sealed record MchAnimation
{
  /// <summary>Default pre-roll in seconds: a short hold so a recording starts on a still frame.</summary>
  public const float DefaultPreRollSeconds = 0.5f;

  /// <summary>Default post-roll in seconds: a short hold so a recording ends on a still frame.</summary>
  public const float DefaultPostRollSeconds = 0.5f;

  /// <summary>
  /// Initializes a new instance of the <see cref="MchAnimation"/> class.
  /// </summary>
  /// <param name="name">Animation name, for logs.</param>
  /// <param name="tracks">At least one track. Copied.</param>
  /// <param name="preRollSeconds">Hold of the first poses before the motion starts; finite, at least 0.</param>
  /// <param name="postRollSeconds">Hold of the last poses after the motion ends; finite, at least 0.</param>
  /// <exception cref="ArgumentNullException">An argument or a track is null.</exception>
  /// <exception cref="ArgumentException">The name is empty or there is no track.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A roll is negative or not finite.</exception>
  public MchAnimation(
    string name,
    IReadOnlyList<MchTrack> tracks,
    float preRollSeconds = DefaultPreRollSeconds,
    float postRollSeconds = DefaultPostRollSeconds)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(name);
    ArgumentNullException.ThrowIfNull(tracks);
    if (!float.IsFinite(preRollSeconds) || preRollSeconds < 0f)
      throw new ArgumentOutOfRangeException(nameof(preRollSeconds), preRollSeconds, "Pre-roll must be finite and not negative.");
    if (!float.IsFinite(postRollSeconds) || postRollSeconds < 0f)
      throw new ArgumentOutOfRangeException(nameof(postRollSeconds), postRollSeconds, "Post-roll must be finite and not negative.");

    MchTrack[] copy = tracks.ToArray();
    if (copy.Length == 0) throw new ArgumentException($"Animation '{name}' needs at least one track.", nameof(tracks));
    for (int i = 0; i < copy.Length; i++)
    {
      if (copy[i] is null) throw new ArgumentNullException(nameof(tracks), $"Animation '{name}' has a null track at index {i}.");
    }

    Name = name;
    Tracks = copy;
    PreRollSeconds = preRollSeconds;
    PostRollSeconds = postRollSeconds;
  }

  /// <summary>Gets the animation name, for logs.</summary>
  public string Name { get; }

  /// <summary>Gets the tracks (at least one), each animating one object.</summary>
  public IReadOnlyList<MchTrack> Tracks { get; }

  /// <summary>Gets the hold of the first poses before the motion starts, in seconds.</summary>
  public float PreRollSeconds { get; }

  /// <summary>Gets the hold of the last poses after the motion ends, in seconds.</summary>
  public float PostRollSeconds { get; }

  /// <summary>Gets the length of the motion: the end of the longest track, in seconds.</summary>
  public float MotionSeconds => Tracks.Max(track => track.EndSeconds);

  /// <summary>Gets the whole length: pre-roll, motion and post-roll, in seconds.</summary>
  public float DurationSeconds => PreRollSeconds + MotionSeconds + PostRollSeconds;
}
