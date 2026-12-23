using System;
using System.Diagnostics.CodeAnalysis;
using LostInLimbo.LevelEditor.Extra.Machinima.Data;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Playback;

/// <summary>
/// Shared machinima playback flag, registered as a service in <c>LostInLimboEditor.PrepareContext</c>. Lets other code
/// react to playback (camera controller ignores input, UI hides) and ask it to play or stop, without knowing the player.
/// </summary>
/// <remarks>
/// Only <see cref="MchPlayerScript"/> sets <see cref="IsPlaying"/>. Play and stop requests are picked up by the player
/// on its next update.
/// </remarks>
public sealed class MchPlaybackState
{
  /// <summary>Raised after <see cref="IsPlaying"/> changed; the argument is the new value.</summary>
  public event EventHandler<bool>? IsPlayingChanged;

  /// <summary>Gets whether a machinima is playing.</summary>
  public bool IsPlaying { get; private set; }

  /// <summary>Gets whether a stop was requested and not yet handled by the player.</summary>
  public bool IsStopRequested { get; private set; }

  /// <summary>Animation waiting to be started by the player, or null.</summary>
  private MchAnimation? _playRequest;

  /// <summary>Gets whether a play request waits for the player.</summary>
  public bool IsPlayRequested => _playRequest != null;

  /// <summary>
  /// Asks the player to play an animation on its next update (replacing an animation that plays, if any). A later
  /// request replaces one that was not picked up yet.
  /// </summary>
  /// <param name="animation">Animation to play.</param>
  /// <exception cref="ArgumentNullException"><paramref name="animation"/> is null.</exception>
  public void RequestPlay(MchAnimation animation)
  {
    _playRequest = animation ?? throw new ArgumentNullException(nameof(animation));
  }

  /// <summary>
  /// Takes the pending play request, if any, so it is handled once. Called by the player; anybody else only takes back a
  /// request of its own.
  /// </summary>
  /// <param name="animation">The requested animation, when there was a request.</param>
  /// <returns>True when a request was pending.</returns>
  public bool TryTakePlayRequest([NotNullWhen(true)] out MchAnimation? animation)
  {
    animation = _playRequest;
    _playRequest = null;
    return animation != null;
  }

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
