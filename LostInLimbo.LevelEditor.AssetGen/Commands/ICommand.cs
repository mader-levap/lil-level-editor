using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// One command of the program.
/// </summary>
public interface ICommand
{
  /// <summary>Name, as typed.</summary>
  string Name { get; }

  /// <summary>Arguments and options after the name, for the help.</summary>
  string Usage { get; }

  /// <summary>What it does, in one sentence.</summary>
  string Description { get; }

  /// <summary>Fewest arguments without options.</summary>
  int MinArguments { get; }

  /// <summary>Most arguments without options.</summary>
  int MaxArguments { get; }

  /// <summary>Its options besides those of all commands; true for one that has a value.</summary>
  IReadOnlyDictionary<string, bool> Options { get; }

  /// <summary>
  /// Runs the command.
  /// </summary>
  /// <param name="context">What it works with.</param>
  /// <param name="line">What was typed; already checked against the other members.</param>
  /// <returns>False when there are errors to correct.</returns>
  /// <exception cref="AssetGenException">The command can't be done.</exception>
  bool Run(CommandContext context, CommandLine line);
}
