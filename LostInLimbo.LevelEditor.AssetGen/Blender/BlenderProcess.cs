using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.AssetGen.Blender;

/// <summary>
/// Runs scripts in the installed Blender, with factory settings: the result is the same on every computer.
/// </summary>
/// <param name="find">Finds the program; called at the first use.</param>
public sealed class BlenderProcess(Func<string> find) : IBlender
{
  /// <summary>Beginning of the lines that the scripts write for the user; everything else is Blender's own.</summary>
  private const string LinePrefix = "assetgen: ";

  /// <summary>How many of the last lines are shown when a script fails.</summary>
  private const int ErrorLines = 15;

  /// <summary>Longest time a script may take.</summary>
  private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

  /// <summary>Path of the program; null before the first use.</summary>
  private string? _program;

  /// <inheritdoc/>
  public IReadOnlyList<string> Run(string? blendFile, string script, params IReadOnlyList<string> arguments)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(script);
    ArgumentNullException.ThrowIfNull(arguments);
    var start = new ProcessStartInfo(_program ??= find()) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
    // Without the exit code, Blender reports success after an error in the script.
    string[] all = ["--background", "--factory-startup", "--python-exit-code", "1", .. blendFile != null ? [blendFile] : Array.Empty<string>(), "--python", script, "--", .. arguments];
    foreach (string argument in all) start.ArgumentList.Add(argument);

    using Process process = Process.Start(start) ?? throw new AssetGenException($"{_program} can't be started.");
    Task<string> output = process.StandardOutput.ReadToEndAsync(), errors = process.StandardError.ReadToEndAsync();
    if (!process.WaitForExit(Timeout))
    {
      process.Kill(entireProcessTree: true);
      throw new AssetGenException($"Blender took longer than {Timeout.TotalMinutes} minutes and was stopped.");
    }
    string[] lines = [.. Lines(output.GetAwaiter().GetResult()), .. Lines(errors.GetAwaiter().GetResult())];
    string[] messages = [.. lines.Where(line => line.StartsWith(LinePrefix, StringComparison.Ordinal)).Select(line => line[LinePrefix.Length..])];
    if (process.ExitCode == 0) return messages;
    // A script that knows what is wrong says it itself; otherwise the end of the output has the error.
    throw new AssetGenException(messages.Length > 0
      ? string.Join(Environment.NewLine, messages)
      : $"The Blender script failed:{Environment.NewLine}{string.Join(Environment.NewLine, lines.TakeLast(ErrorLines))}");
  }

  /// <summary>
  /// Splits text into lines.
  /// </summary>
  /// <param name="text">Text.</param>
  /// <returns>Lines that aren't empty.</returns>
  private static IEnumerable<string> Lines(string text) => text.ReplaceLineEndings("\n").Split('\n').Where(line => line.Length > 0);
}
