using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LostInLimbo.LevelEditor.AssetGen.Blender;
using LostInLimbo.LevelEditor.AssetGen.Repo;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// The program: finds the command and runs it.
/// </summary>
/// <param name="blender">Blender.</param>
/// <param name="output">Gets what the user should see.</param>
/// <param name="folder">Folder the program was started in; the repository is looked for from there.</param>
/// <param name="isGameStudioOpen">Tells whether Game Studio is running.</param>
public sealed class AssetGenApp(IBlender blender, TextWriter output, string folder, Func<bool> isGameStudioOpen)
{
  /// <summary>Exit code when all went well.</summary>
  public const int Success = 0;

  /// <summary>Exit code when there are errors to correct.</summary>
  public const int Failure = 1;

  /// <summary>Exit code when the program was called in a wrong way.</summary>
  public const int WrongUsage = 2;

  /// <summary>Words that ask for the help.</summary>
  private static readonly string[] HelpWords = ["help", "--help", "-h"];

  /// <summary>All commands, in the order of use.</summary>
  public static IReadOnlyList<ICommand> Commands { get; } =
    [new BriefCommand(), new NewCommand(), new ExportCommand(), new LookCommand(), new LightCommand(), new MaterialCommand(), new AssetsCommand(), new CheckCommand()];

  /// <summary>
  /// Runs the program.
  /// </summary>
  /// <param name="words">Arguments of the program.</param>
  /// <returns>Exit code.</returns>
  public int Run(string[] words)
  {
    ArgumentNullException.ThrowIfNull(words);
    if (words.Length == 1 && HelpWords.Contains(words[0]))
    {
      WriteHelp();
      return Success;
    }
    try
    {
      if (words.Length == 0) throw new UsageException("Which command?");
      ICommand command = Commands.FirstOrDefault(candidate => candidate.Name == words[0]) ?? throw new UsageException($"There is no command \"{words[0]}\".");
      CommandLine line = CommandLine.Parse(command, words.AsSpan(1));
      RepoPaths paths = line.Value(CommandLine.Root) is { } root ? new RepoPaths(Path.Combine(folder, root)) : RepoPaths.Find(folder);
      return command.Run(new CommandContext(paths, line.Value(CommandLine.Catalog), blender, output, isGameStudioOpen), line) ? Success : Failure;
    }
    catch (UsageException exception)
    {
      output.WriteLine($"error: {exception.Message}");
      WriteHelp();
      return WrongUsage;
    }
    catch (Exception exception) when (exception is AssetGenException or IOException or UnauthorizedAccessException)
    {
      output.WriteLine($"error: {exception.Message}");
      return Failure;
    }
  }

  /// <summary>
  /// Writes the help.
  /// </summary>
  private void WriteHelp()
  {
    output.WriteLine("Commands:");
    foreach (ICommand command in Commands)
    {
      output.WriteLine($"  {command.Name} {command.Usage}".TrimEnd());
      output.WriteLine($"      {command.Description}");
    }
    output.WriteLine($"All commands have the options {CommandLine.Root} <root of the repository> and {CommandLine.Catalog} <folder of the catalog, e.g. AdvPlaceholder>.");
  }
}
