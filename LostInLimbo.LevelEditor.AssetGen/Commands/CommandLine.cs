using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelEditor.AssetGen.Commands;

/// <summary>
/// What was typed after the name of a command.
/// </summary>
/// <param name="Arguments">Arguments without options.</param>
/// <param name="Options">Options with their values; null for one without.</param>
public sealed record CommandLine(IReadOnlyList<string> Arguments, IReadOnlyDictionary<string, string?> Options)
{
  /// <summary>Option of all commands: root of the repository.</summary>
  public const string Root = "--root";

  /// <summary>Option of all commands: folder of the theme catalog.</summary>
  public const string Catalog = "--catalog";

  /// <summary>Beginning of every option.</summary>
  private const string OptionPrefix = "-";

  /// <summary>
  /// Checks whether an option was given.
  /// </summary>
  /// <param name="option">Option.</param>
  /// <returns>True when it was.</returns>
  public bool Has(string option) => Options.ContainsKey(option);

  /// <summary>
  /// Value of an option.
  /// </summary>
  /// <param name="option">Option.</param>
  /// <returns>Value; null when it wasn't given.</returns>
  public string? Value(string option) => Options.TryGetValue(option, out string? value) ? value : null;

  /// <summary>
  /// Reads what was typed. Anything unknown is refused.
  /// </summary>
  /// <param name="command">Command.</param>
  /// <param name="words">Words after its name.</param>
  /// <returns>Arguments and options.</returns>
  /// <exception cref="UsageException">Something doesn't belong there, or is missing.</exception>
  public static CommandLine Parse(ICommand command, ReadOnlySpan<string> words)
  {
    ArgumentNullException.ThrowIfNull(command);
    var arguments = new List<string>();
    var options = new Dictionary<string, string?>(StringComparer.Ordinal);
    for (int i = 0; i < words.Length; i++)
    {
      string word = words[i];
      if (!word.StartsWith(OptionPrefix, StringComparison.Ordinal))
      {
        arguments.Add(word);
        continue;
      }
      bool hasValue = word is Root or Catalog;
      if (!hasValue && !command.Options.TryGetValue(word, out hasValue)) throw new UsageException($"\"{command.Name}\" has no option {word}.");
      string? value = null;
      if (hasValue)
      {
        if (i + 1 >= words.Length || words[i + 1].StartsWith(OptionPrefix, StringComparison.Ordinal)) throw new UsageException($"{word} needs a value.");
        value = words[++i];
      }
      if (!options.TryAdd(word, value)) throw new UsageException($"{word} is given twice.");
    }
    if (arguments.Count < command.MinArguments || arguments.Count > command.MaxArguments)
      throw new UsageException($"Wrong number of arguments. Usage: {command.Name} {command.Usage}".TrimEnd());
    return new CommandLine(arguments, options);
  }
}
