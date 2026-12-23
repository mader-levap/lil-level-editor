namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// Command of <see cref="ILevelGenControl"/>; each stands for a button of the level generation panel, or a key.
/// </summary>
public enum EnLevelGenCommand
{
  /// <summary>Generate in one go, or continue a paused run to its end.</summary>
  Start,
  /// <summary>Make one generation step.</summary>
  Step,
  /// <summary>Pause the running run.</summary>
  Pause,
  /// <summary>Stop the running run, or discard a paused one.</summary>
  Stop,
  /// <summary>Clear the generated map.</summary>
  Clear,
  /// <summary>Start generating maps in a loop.</summary>
  LoopOn,
  /// <summary>Stop the loop.</summary>
  LoopOff,
  /// <summary>
  /// Generate one map (F5): with the seed in the form if it was not generated yet, otherwise with the next one.
  /// </summary>
  Next,
}
