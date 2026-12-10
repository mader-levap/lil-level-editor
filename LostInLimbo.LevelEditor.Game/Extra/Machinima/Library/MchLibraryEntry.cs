using LostInLimbo.LevelEditor.Extra.Machinima.Data;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Library;

/// <summary>
/// One file of the machinima library: the parsed animation, or why it could not be read.
/// </summary>
/// <param name="FileName">File name inside the library folder (for example <c>room-circle-loop.json</c>); the entry's id.</param>
/// <param name="Animation">Parsed animation; null when the file is invalid.</param>
/// <param name="Error">Why the file could not be read; null when it is valid.</param>
public sealed record MchLibraryEntry(string FileName, MchAnimation? Animation, string? Error)
{
  /// <summary>Gets whether the file holds a valid animation.</summary>
  public bool IsValid => Animation != null;

  /// <summary>Gets the name to show: the animation's name, or the file name for invalid files.</summary>
  public string DisplayName => Animation?.Name ?? FileName;
}
