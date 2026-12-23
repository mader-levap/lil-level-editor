using System;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen;

/// <summary>
/// State of continuous (loop) generation: whether a loop is active and which seed its current
/// iteration uses. Engine- and UI-independent; driven by <see cref="LevelGenTransport"/>.
/// </summary>
/// <remarks>
/// <para>
/// The first iteration uses the form seed (see <see cref="LevelGenLoopSeed.First"/>), every next
/// one increments it by 1, so any failing iteration can be reproduced from its seed alone, provided
/// the other form settings are the same.
/// </para>
/// <para>
/// The loop ends on the first result other than <see cref="EnGenResult.Finished"/>, or on <see cref="End"/>.
/// </para>
/// <para>
/// After a finished run the loop waits until the level realization has shown its map, then the next
/// run starts: generate, realize, generate next.
/// </para>
/// </remarks>
public sealed class LevelGenLoop
{
  /// <summary>Whether a loop is in progress.</summary>
  public bool IsActive { get; private set; }

  /// <summary>
  /// Seed of the current iteration while active; after a failure, the seed of the failed
  /// iteration.
  /// </summary>
  public string CurrentSeed { get; private set; } = LevelGenLoopSeed.FallbackSeed;

  /// <summary>
  /// Whether the last run finished and the loop waits for the level realization to show its map
  /// before the next run starts (see <see cref="TryAdvance"/>).
  /// </summary>
  public bool IsAwaitingRealization { get; private set; }

  /// <summary>
  /// Starts a loop.
  /// </summary>
  /// <param name="seedText">Seed text box content; non-numeric text starts from <see cref="LevelGenLoopSeed.FallbackSeed"/>.</param>
  /// <exception cref="InvalidOperationException">A loop is already active.</exception>
  public void Begin(string? seedText)
  {
    if (IsActive) throw new InvalidOperationException("Generation loop is already active.");

    CurrentSeed = LevelGenLoopSeed.First(seedText);
    IsActive = true;
  }

  /// <summary>
  /// Reports that the current iteration's run ended and decides what happens next.
  /// </summary>
  /// <param name="result">Result the run reached.</param>
  /// <returns>
  /// <see cref="EnLoopDecision.Continue"/> for <see cref="EnGenResult.Finished"/>
  /// (<see cref="CurrentSeed"/> is advanced to the next seed and the loop awaits realization); otherwise
  /// <see cref="EnLoopDecision.Failed"/> (the loop ends and <see cref="CurrentSeed"/> keeps the
  /// failed seed).
  /// </returns>
  /// <exception cref="InvalidOperationException">No loop is active.</exception>
  /// <exception cref="ArgumentException"><paramref name="result"/> is <see cref="EnGenResult.Running"/>.</exception>
  public EnLoopDecision OnRunEnded(EnGenResult result)
  {
    if (!IsActive) throw new InvalidOperationException("Generation loop is not active.");
    if (result == EnGenResult.Running)
      throw new ArgumentException("A running generation has not ended.", nameof(result));

    if (result == EnGenResult.Finished)
    {
      CurrentSeed = LevelGenLoopSeed.Next(CurrentSeed);
      IsAwaitingRealization = true;
      return EnLoopDecision.Continue;
    }

    IsActive = false;
    return EnLoopDecision.Failed;
  }

  /// <summary>
  /// Ends the loop (stopped by the user, or the next run could not be started). Does nothing
  /// when no loop is active.
  /// </summary>
  public void End()
  {
    IsActive = false;
    IsAwaitingRealization = false;
  }

  /// <summary>
  /// Checks whether the next iteration may start: the loop is active, awaits realization, and the
  /// realization has shown the finished map. Clears the wait when it returns true.
  /// </summary>
  /// <param name="realizationInSync">Whether the level realization shows the latest published world.</param>
  /// <returns><see langword="true"/> when the caller should start the next iteration now.</returns>
  public bool TryAdvance(bool realizationInSync)
  {
    if (!IsActive || !IsAwaitingRealization || !realizationInSync) return false;
    IsAwaitingRealization = false;
    return true;
  }
}
