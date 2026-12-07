using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Info;

/// <summary>
/// Decides when the level information overlay shows stale data and must refresh.
/// </summary>
public static class LevelInfoRefreshCheck
{
  /// <summary>
  /// Checks whether the shown data is stale.
  /// </summary>
  /// <param name="shownResult">Generation result at the last refresh; null if never refreshed.</param>
  /// <param name="shownRunInputs">Run inputs at the last refresh; null if there was no run.</param>
  /// <param name="shownVersion">Command version at the last refresh (<c>ILevelGenService.CommandVersion</c>).</param>
  /// <param name="currentResult">Current generation result.</param>
  /// <param name="currentRunInputs">Current run inputs; null if there is no run.</param>
  /// <param name="currentVersion">Current command version.</param>
  /// <returns>True if the result changed, a different run is current or a command ran since.</returns>
  /// <remarks>
  /// A result check alone misses a run that started and ended between two checks (for example
  /// F5 with near-instant generation: <c>Finished</c> before and after, or a fast Step: <c>Paused</c>
  /// before and after, same run). The command version catches both. Run inputs are compared
  /// by reference: the service creates a new object for every run started from scratch and keeps
  /// it on pause, resume and step, while value equality would treat a re-run with the same inputs
  /// as unchanged.
  /// </remarks>
  public static bool IsStale(EnGenResult? shownResult, LevelGenRunInputs? shownRunInputs, long shownVersion,
                             EnGenResult currentResult, LevelGenRunInputs? currentRunInputs, long currentVersion)
    => currentResult != shownResult || !ReferenceEquals(currentRunInputs, shownRunInputs) || currentVersion != shownVersion;
}
