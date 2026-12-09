using System;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Playback;

/// <summary>
/// Shared machinima playback flag, registered as a service in <c>LostInLimboEditor.PrepareContext</c>. Lets other code
/// react to playback (camera controller ignores input, UI hides) and ask it to stop, without knowing the player.
/// </summary>
/// <remarks>
/// Only <see cref="MchPlayerScript"/> sets <see cref="IsPlaying"/>. A stop request is picked up by the player on its
/// next update.
/// </remarks>
public sealed class MchPlaybackState
{
  /// <summary>Raised after <see cref="IsPlaying"/> changed; the argument is the new value.</summary>
  public event EventHandler<bool>? IsPlayingChanged;

  /// <summary>Gets whether a machinima is playing.</summary>
  public bool IsPlaying { get; private set; }

  /// <summary>Gets whether a stop was requested and not yet handled by the player.</summary>
  public bool IsStopRequested { get; private set; }

  /// <summary>
  /// Asks the player to stop on its next update. Does nothing when nothing is playing.
  /// </summary>
  public void RequestStop()
  {
    if (IsPlaying) IsStopRequested = true;
  }

  /// <summary>
  /// Sets the playing flag and clears a pending stop request; raises <see cref="IsPlayingChanged"/> when it changed.
  /// Called by the player only (public so tests can drive it).
  /// </summary>
  /// <param name="isPlaying">Whether a machinima is playing now.</param>
  public void SetPlaying(bool isPlaying)
  {
    IsStopRequested = false;
    if (IsPlaying == isPlaying) return;

    IsPlaying = isPlaying;
    IsPlayingChanged?.Invoke(this, isPlaying);
  }
}
