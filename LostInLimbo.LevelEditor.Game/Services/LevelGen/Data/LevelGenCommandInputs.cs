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
/// Overrides of the Configuration form; <see cref="LevelGenConfigOverrides.None"/> leaves the graph builder to the library. Their
/// start isn't looked at: <paramref name="Start"/> says it.
/// </param>
/// <param name="Catalog">Id of the theme catalog; the form offers only the editor's own ones.</param>
/// <param name="Start">What the map starts with, also in the Configuration form.</param>
/// <param name="OverrideActive">
/// Whether the Configuration form is active. When null, a value given for it (other than "left to the library") makes it active, and
/// otherwise it stays as it is.
/// </param>
public sealed record LevelGenCommandInputs(
  string? Seed = null, int? Difficulty = null, bool? ManyThemes = null, LevelGenConfigOverrides? Overrides = null,
  string? Catalog = null, LevelGenStartInputs? Start = null, bool? OverrideActive = null)
{
  /// <summary>Gets whether no form value is changed.</summary>
  public bool IsEmpty => Seed == null && Difficulty == null && ManyThemes == null && Overrides == null && Catalog == null && OverrideActive == null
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

    // A value that has no effect would surprise the caller.
    bool picksSomething = Overrides?.GraphBuilder != null || Start?.PicksSomething == true;
    return settings with
    {
      Catalog = Catalog ?? settings.Catalog,
      Properties = settings.Properties with
      {
        TextSeed = Seed ?? settings.Properties.TextSeed,
        Difficulty = Difficulty ?? settings.Properties.Difficulty,
        ManyThemes = ManyThemes ?? settings.Properties.ManyThemes,
      },
      Configuration = new DatConfigFormSettings
      {
        Active = OverrideActive ?? (picksSomething || settings.Configuration.Active),
        GraphBuilder = Overrides != null ? Overrides.GraphBuilder : settings.Configuration.GraphBuilder,
      },
      Start = Start?.ApplyTo(settings.Start) ?? settings.Start,
    };
  }
}
