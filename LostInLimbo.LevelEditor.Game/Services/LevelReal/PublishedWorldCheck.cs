using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Services.LevelReal;

/// <summary>
/// Decides when the level realization should look for a newly published world. Engine-free.
/// </summary>
/// <remarks>
/// <c>ILevelGenService.World()</c> deep-copies the world on every call, so it must not be polled every
/// frame. A run publishes a world when its result changes (every Step passes through Running back to
/// Paused, a Start ends as Finished), and a new run from scratch brings new run inputs. Same idea as
/// <c>LevelInfoRefreshCheck</c> of the Level Info panel.
/// </remarks>
public static class PublishedWorldCheck
{
  /// <summary>
  /// Whether the generation state changed since it was last looked at.
  /// </summary>
  /// <param name="seenResult">Result seen last time; null before the first look.</param>
  /// <param name="seenRunInputs">Run inputs seen last time (compared by reference).</param>
  /// <param name="currentResult">Current result.</param>
  /// <param name="currentRunInputs">Current run inputs.</param>
  /// <returns>True when the world should be fetched again.</returns>
  public static bool HasChanged(EnGenResult? seenResult, LevelGenRunInputs? seenRunInputs,
                                EnGenResult currentResult, LevelGenRunInputs? currentRunInputs)
    => currentResult != seenResult || !ReferenceEquals(currentRunInputs, seenRunInputs);
}
