using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Blender;

/// <summary>
/// Runs scripts in Blender.
/// </summary>
public interface IBlender
{
  /// <summary>
  /// Runs a script in a Blender without a window. A Blender that is open isn't touched.
  /// </summary>
  /// <param name="blendFile">File to open first; null for none.</param>
  /// <param name="script">Path of the script.</param>
  /// <param name="arguments">Arguments of the script.</param>
  /// <returns>What the script has to say to the user, line by line.</returns>
  /// <exception cref="AssetGenException">Blender is missing or the script failed.</exception>
  IReadOnlyList<string> Run(string? blendFile, string script, params IReadOnlyList<string> arguments);
}
