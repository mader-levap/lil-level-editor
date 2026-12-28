using System;
using LostInLimbo.LevelEditor.Services.Settings.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// Values to change of what the map starts with, in the Configuration form. A null member leaves the form as it is, an
/// empty text leaves the choice to the library.
/// </summary>
/// <param name="Builder">Name of the map builder.</param>
/// <param name="Size">Size in cells, as typed.</param>
/// <param name="Theme">Key of the theme.</param>
/// <param name="Subtheme">Key of the subtheme.</param>
/// <param name="Zone">Key of the zone.</param>
/// <param name="Tags">Tags, as typed.</param>
/// <param name="Graph">Whether the level graph decides about the map.</param>
public sealed record LevelGenStartInputs(
  string? Builder = null, string? Size = null, string? Theme = null, string? Subtheme = null, string? Zone = null, string? Tags = null,
  EnStartGraph? Graph = null)
{
  /// <summary>Changes nothing.</summary>
  public static LevelGenStartInputs None { get; } = new();

  /// <summary>Gets whether a value is given that doesn't leave the choice to the library.</summary>
  public bool PicksSomething =>
    Graph is { } graph && graph != EnStartGraph.Automatic
    || !(string.IsNullOrWhiteSpace(Builder) && string.IsNullOrWhiteSpace(Size) && string.IsNullOrWhiteSpace(Theme)
      && string.IsNullOrWhiteSpace(Subtheme) && string.IsNullOrWhiteSpace(Zone) && string.IsNullOrWhiteSpace(Tags));

  /// <summary>
  /// Puts the values into the state of the form.
  /// </summary>
  /// <param name="settings">Current state of the form.</param>
  /// <returns>New state of the form.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public DatStartFormSettings ApplyTo(DatStartFormSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);
    return settings with
    {
      Builder = Builder ?? settings.Builder,
      Size = Size ?? settings.Size,
      Theme = Theme ?? settings.Theme,
      Subtheme = Subtheme ?? settings.Subtheme,
      Zone = Zone ?? settings.Zone,
      Tags = Tags ?? settings.Tags,
      Graph = Graph ?? settings.Graph,
    };
  }
}
