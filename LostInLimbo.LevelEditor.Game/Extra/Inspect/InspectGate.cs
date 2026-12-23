using System;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// The way of the inspection areas to the editor: runs their work on the game thread, and only when the editor is in a
/// state in which the user could do the same.
/// </summary>
public sealed class InspectGate
{
  /// <summary>Work for the game thread.</summary>
  private readonly GameThreadQueue _gameThread;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>Longest wait for the game thread to begin.</summary>
  private readonly TimeSpan _timeout;

  /// <summary>
  /// Creates the gate.
  /// </summary>
  /// <param name="gameThread">Work for the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <param name="timeout">Longest wait for the game thread to begin.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectGate(GameThreadQueue gameThread, InspectHost host, TimeSpan timeout)
  {
    _gameThread = gameThread ?? throw new ArgumentNullException(nameof(gameThread));
    _host = host ?? throw new ArgumentNullException(nameof(host));
    _timeout = timeout;
  }

  /// <summary>
  /// Runs work on the game thread, unless the state of the editor forbids it. Checked right before the work, in the same
  /// frame.
  /// </summary>
  /// <typeparam name="T">Result type.</typeparam>
  /// <param name="blockedBy">States in which the work is refused.</param>
  /// <param name="work">Work.</param>
  /// <returns>Result of the work.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="work"/> is null.</exception>
  /// <exception cref="InspectException">Not possible now, or thrown by the work.</exception>
  /// <exception cref="TimeoutException">The game thread did not answer in time.</exception>
  /// <exception cref="ObjectDisposedException">The editor is shutting down.</exception>
  public Task<T> RunAsync<T>(EnInspectBlock blockedBy, Func<T> work)
  {
    ArgumentNullException.ThrowIfNull(work);
    return _gameThread.Run(() =>
    {
      Check(blockedBy);
      return work();
    }, _timeout);
  }

  /// <summary>
  /// Returns a part of the editor that exists only together with the UI.
  /// </summary>
  /// <typeparam name="T">Type of the part.</typeparam>
  /// <param name="part">Part; null while there is no UI.</param>
  /// <returns>Part.</returns>
  /// <exception cref="InspectException">There is no UI yet.</exception>
  public static T Require<T>(T? part) where T : class =>
    part ?? throw new InspectException("The editor is still loading. Try again in a few seconds.", InspectResponse.Unavailable);

  /// <summary>
  /// Refuses in the given states. Game thread.
  /// </summary>
  /// <param name="blockedBy">States in which to refuse.</param>
  /// <exception cref="InspectException">The editor is in one of them.</exception>
  private void Check(EnInspectBlock blockedBy)
  {
    if (blockedBy.HasFlag(EnInspectBlock.Machinima) && _host.MachinimaPlayback.IsPlaying)
      throw new InspectException($"Not possible while a machinima plays. '{InspectMachinima.StopRoute}' stops it.", InspectResponse.Conflict);
    if (blockedBy.HasFlag(EnInspectBlock.Modal) && _host.IsModalOpen())
    {
      throw new InspectException(
        $"Not possible while the main menu or a dialog is open. '{InspectUi.StateRoute}' tells which; '{InspectUi.AnswerRoute}' " +
        $"answers a dialog, '{InspectUi.CloseMenuRoute}' closes the menu.", InspectResponse.Conflict);
    }
  }
}
