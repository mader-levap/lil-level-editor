using System;
using LostInLimbo.LevelEditor.Services.Settings.Data;

namespace LostInLimbo.LevelEditor.Services.LevelGen.Data;

/// <summary>
/// Form values to change, on their own or before a new run starts. A null member leaves the form as it is.
/// </summary>
/// <param name="Seed">Seed text; empty for a random level (the library then takes the seed from the current time).</param>
/// <param name="Difficulty">Difficulty; the form offers only some values.</param>
/// <param name="ManyThemes">Whether the map may use different themes.</param>
/// <param name="Overrides">
/// Overrides of the Configuration form; <see cref="LevelGenConfigOverrides.None"/> switches it off. Their start isn't looked at:
/// <paramref name="Start"/> says it.
/// </param>
/// <param name="Catalog">Id of the theme catalog; the form offers only the editor's own ones.</param>
/// <param name="Start">Values of the Start form.</param>
public sealed record LevelGenCommandInputs(
  string? Seed = null, int? Difficulty = null, bool? ManyThemes = null, LevelGenConfigOverrides? Overrides = null,
  string? Catalog = null, LevelGenStartInputs? Start = null)
{
  /// <summary>Gets whether no form value is changed.</summary>
  public bool IsEmpty => Seed == null && Difficulty == null && ManyThemes == null && Overrides == null && Catalog == null
    && (Start == null || Start == LevelGenStartInputs.None);

  /// <summary>
  /// Puts the values into the state of the forms.
  /// </summary>
  /// <param name="settings">Current state of the forms.</param>
  /// <returns>New state of the forms.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="settings"/> is null.</exception>
  public DatLevelGenSettings ApplyTo(DatLevelGenSettings settings)
  {
    ArgumentNullException.ThrowIfNull(settings);

    DatConfigFormSettings configuration = settings.Configuration;
    if (Overrides != null)
    {
      // Switched off, the form keeps the builder picked last, as when the user switches it off.
      configuration = configuration with
      {
        Active = Overrides.GraphBuilder != null,
        GraphBuilder = Overrides.GraphBuilder ?? configuration.GraphBuilder,
      };
    }

    return settings with
    {
      Catalog = Catalog ?? settings.Catalog,
      Properties = settings.Properties with
      {
        TextSeed = Seed ?? settings.Properties.TextSeed,
        Difficulty = Difficulty ?? settings.Properties.Difficulty,
        ManyThemes = ManyThemes ?? settings.Properties.ManyThemes,
      },
      Configuration = configuration,
      Start = Start?.ApplyTo(settings.Start) ?? settings.Start,
    };
  }
}
