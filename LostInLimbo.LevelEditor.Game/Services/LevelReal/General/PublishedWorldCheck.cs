using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Services.LevelReal.General;

/// <summary>
/// Decides when the level realization should look for a newly published world. Engine-free.
/// </summary>
/// <remarks>
/// <c>ILevelGenService.World()</c> copies the world once per published state; this cheap check still decides
/// when a redraw is due. A run publishes a world when its result changes (every Step passes through Running back to
/// Paused, a Start ends as Finished), and a new run from scratch brings new run inputs. A fast Step can pass
/// through Running between two polls, so the service's command version is compared too. Same idea as
/// <c>LevelInfoRefreshCheck</c> of the Level Info panel.
/// </remarks>
public static class PublishedWorldCheck
{
  /// <summary>
  /// Whether the generation state changed since it was last looked at.
  /// </summary>
  /// <param name="seenResult">Result seen last time; null before the first look.</param>
  /// <param name="seenRunInputs">Run inputs seen last time (compared by reference).</param>
  /// <param name="seenVersion">Command version seen last time (<c>ILevelGenService.CommandVersion</c>).</param>
  /// <param name="currentResult">Current result.</param>
  /// <param name="currentRunInputs">Current run inputs.</param>
  /// <param name="currentVersion">Current command version.</param>
  /// <returns>True when the world should be fetched again.</returns>
  public static bool HasChanged(EnGenResult? seenResult, LevelGenRunInputs? seenRunInputs, long seenVersion,
                                EnGenResult currentResult, LevelGenRunInputs? currentRunInputs, long currentVersion)
    => currentResult != seenResult || !ReferenceEquals(currentRunInputs, seenRunInputs) || currentVersion != seenVersion;

  /// <summary>
  /// What to do with the shown level once the generation state changed (see <see cref="HasChanged"/>).
  /// </summary>
  /// <param name="hasWorld">Whether generation publishes a world now.</param>
  /// <param name="result">Current result.</param>
  /// <param name="runInputsChanged">Whether the run inputs changed since the last look (a new run, or a Clear).</param>
  /// <returns>
  /// <see cref="EnSyncAction.Draw"/> when there is a world. Without one, <see cref="EnSyncAction.Keep"/> while the same
  /// run is running (every Step and Resume passes through that state, and the level must not flicker); otherwise
  /// <see cref="EnSyncAction.Clear"/>: a new run has no world yet, and after a Clear, a cancel or an error it is gone.
  /// </returns>
  public static EnSyncAction Decide(bool hasWorld, EnGenResult result, bool runInputsChanged)
  {
    if (hasWorld) return EnSyncAction.Draw;
    return result == EnGenResult.Running && !runInputsChanged ? EnSyncAction.Keep : EnSyncAction.Clear;
  }
}

/// <summary>
/// What the level realization does after the generation state changed.
/// </summary>
public enum EnSyncAction
{
  /// <summary>Keep the shown level as it is.</summary>
  Keep,
  /// <summary>Remove the shown level.</summary>
  Clear,
  /// <summary>Draw the published world (fully or only its changed chunks).</summary>
  Draw,
}
