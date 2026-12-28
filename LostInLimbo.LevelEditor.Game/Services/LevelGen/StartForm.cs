using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Linq;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Services.LevelGen;

/// <summary>
/// Logic of the "Map" part of the Configuration form: what it offers for a theme catalog, and what a level starts with for the values in it. Engine-free.
/// </summary>
public static class StartForm
{
  /// <summary>Name of the builder that the library uses when a map doesn't name one.</summary>
  public const string LibraryBuilder = "placeholder";

  /// <summary>Numbers in a size: X, Y and Z.</summary>
  private const int SizeAxes = 3;

  /// <summary>What may stand between the numbers of a size.</summary>
  private static readonly char[] SizeSeparators = ['x', 'X', '\u00d7', ',', ' '];

  #region Lists

  /// <summary>
  /// Tells what the lists offer.
  /// </summary>
  /// <param name="state">State of the form.</param>
  /// <param name="source">Picked theme catalog.</param>
  /// <param name="catalog">Its content; null when it can't be used, which offers only the builders.</param>
  /// <returns>Names and keys as the catalog writes them, sorted; the builders in the order of the catalog's source.</returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> is null.</exception>
  public static StartFormChoices ChoicesOf(DatStartFormSettings state, ThemeCatalogSource source, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(source);
    // The library takes a theme of weight 0 only when the level's style names it, which the editor never does.
    IReadOnlyList<string> themes = catalog == null ? [] : Sorted(catalog.Themes.Where(theme => theme.Value.Weight > 0).Select(theme => theme.Key));
    if (catalog == null || FindIn(themes, state.Theme) is not { } themeKey) return new StartFormChoices(source.Builders, themes, [], []);

    ThmTheme theme = catalog.Themes[themeKey];
    IReadOnlyList<string> subthemes = Sorted(theme.Subthemes.Keys), zones = Sorted(theme.Zones.Keys);
    if (FindIn(subthemes, state.Subtheme) is { } subtheme && theme.Subthemes[subtheme].Zones is { Count: > 0 } allowed)
      zones = [.. zones.Where(zone => FindIn(allowed, zone) != null)];
    return new StartFormChoices(source.Builders, themes, subthemes, zones);
  }

  /// <summary>
  /// Makes the values fit a theme catalog: what its lists don't offer goes back to automatic. Size, tags and graph stay.
  /// </summary>
  /// <param name="state">State of the form.</param>
  /// <param name="source">Picked theme catalog.</param>
  /// <param name="catalog">
  /// Its content; null when it can't be used. Theme, subtheme and zone stay then, so that they are still there when its files are
  /// right again.
  /// </param>
  /// <returns>State of the form, with keys as the catalog writes them.</returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> is null.</exception>
  public static DatStartFormSettings Fit(DatStartFormSettings state, ThemeCatalogSource source, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(source);
    state = state with { Builder = FindIn(source.Builders, state.Builder) ?? string.Empty };
    if (catalog == null) return state;

    // From the outside in: each choice decides what the next list offers.
    state = state with { Theme = FindIn(ChoicesOf(state, source, catalog).Themes, state.Theme) ?? string.Empty };
    state = state with { Subtheme = FindIn(ChoicesOf(state, source, catalog).Subthemes, state.Subtheme) ?? string.Empty };
    return state with { Zone = FindIn(ChoicesOf(state, source, catalog).Zones, state.Zone) ?? string.Empty };
  }

  /// <summary>
  /// Finds a key in a list.
  /// </summary>
  /// <param name="keys">The list.</param>
  /// <param name="key">Key in any case; empty for none.</param>
  /// <returns>The key as the list has it; null when it is not there.</returns>
  private static string? FindIn(IReadOnlyList<string> keys, string key) =>
    keys.FirstOrDefault(candidate => candidate.Equals(key, StringComparison.OrdinalIgnoreCase));

  /// <summary>Sorts keys, so that a list doesn't depend on the order in a file.</summary>
  private static IReadOnlyList<string> Sorted(IEnumerable<string> keys) => [.. keys.Order(StringComparer.OrdinalIgnoreCase)];

  #endregion

  #region Reading

  /// <summary>
  /// Reads what a level starts with.
  /// </summary>
  /// <param name="state">State of the form, fitted to the catalog (<see cref="Fit"/>).</param>
  /// <param name="source">Picked theme catalog.</param>
  /// <param name="start">The start, valid in itself; null when it can't be read. Its builder is always named.</param>
  /// <param name="problem">Why it can't be read, as a sentence; otherwise null.</param>
  /// <returns>True when it was read.</returns>
  /// <remarks>
  /// Whether the size, the tags and the graph suit the builder is for the library to say when the run starts.
  /// </remarks>
  /// <exception cref="ArgumentNullException"><paramref name="state"/> or <paramref name="source"/> is null.</exception>
  public static bool TryRead(DatStartFormSettings state, ThemeCatalogSource source, [NotNullWhen(true)] out CnfMapStart? start,
                             [NotNullWhen(false)] out string? problem)
  {
    ArgumentNullException.ThrowIfNull(state);
    ArgumentNullException.ThrowIfNull(source);
    start = null;
    if (!TryReadSize(state.Size, out LilPoint? size))
    {
      problem = $"The start size \"{state.Size.Trim()}\" can't be read. Write three whole numbers of cells, like 4 x 7 x 3, or leave it empty.";
      return false;
    }

    var read = new CnfMapStart
    {
      Builder = state.Builder.Length > 0 ? state.Builder : source.Builders[0],
      Size = size,
      Theme = OrNull(state.Theme),
      Subtheme = OrNull(state.Subtheme),
      Zone = OrNull(state.Zone),
      Tags = state.Tags.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
      UseGraph = state.Graph switch { EnStartGraph.Yes => true, EnStartGraph.No => false, _ => null },
    };
    try
    {
      read.Validate();
    }
    catch (ArgumentException exception)
    {
      // Without what .NET appends to the message (parameter name, and the actual value on a second line).
      problem = exception.Message.Split(" (Parameter ")[0];
      return false;
    }

    start = read;
    problem = null;
    return true;

    static string? OrNull(string key) => key.Length > 0 ? key : null;
  }

  /// <summary>
  /// Reads a size.
  /// </summary>
  /// <param name="text">Text as typed.</param>
  /// <param name="size">The size; null for an empty text, and when it can't be read.</param>
  /// <returns>False when the text is not three whole numbers.</returns>
  private static bool TryReadSize(string text, out LilPoint? size)
  {
    size = null;
    string[] parts = text.Split(SizeSeparators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    if (string.IsNullOrWhiteSpace(text)) return true;
    if (parts.Length != SizeAxes) return false;

    var cells = new int[SizeAxes];
    for (int axis = 0; axis < SizeAxes; axis++)
    {
      if (!int.TryParse(parts[axis], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out cells[axis])) return false;
    }
    size = new LilPoint(cells[0], cells[1], cells[2]);
    return true;
  }

  /// <summary>
  /// Tells why values given by a tool can't be used. The user's own texts may be wrong; what a tool gives is refused at once.
  /// </summary>
  /// <param name="inputs">Values given.</param>
  /// <param name="state">State of the form with them, not fitted yet.</param>
  /// <param name="source">Theme catalog the form has with them.</param>
  /// <param name="catalog">Its content; null when it can't be used, which allows no theme, subtheme or zone.</param>
  /// <returns>Reason, as a sentence; null when all can be used.</returns>
  /// <exception cref="ArgumentNullException">An argument other than <paramref name="catalog"/> is null.</exception>
  public static string? FindProblem(LevelGenStartInputs inputs, DatStartFormSettings state, ThemeCatalogSource source, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(inputs);
    // What is in the form stays only as far as it fits: a new theme takes the old subtheme away, so that one limits no zones.
    DatStartFormSettings fitted = Fit(state, source, catalog);
    StartFormChoices choices = ChoicesOf(fitted, source, catalog);
    string? listed = ProblemOf("builder", inputs.Builder, choices.Builders)
      ?? ProblemOf("theme", inputs.Theme, choices.Themes)
      ?? ProblemOf("subtheme", inputs.Subtheme, choices.Subthemes)
      ?? ProblemOf("zone", inputs.Zone, choices.Zones);
    if (listed != null) return listed;

    // Only what is given: another text may be wrong as long as no run starts.
    DatStartFormSettings given = new() { Size = inputs.Size ?? string.Empty, Tags = inputs.Tags ?? string.Empty };
    return TryRead(given, source, out _, out string? problem) ? null : problem;

    string? ProblemOf(string name, string? value, IReadOnlyList<string> offered)
    {
      if (string.IsNullOrEmpty(value) || FindIn(offered, value) != null) return null;
      string reason = offered.Count > 0 ? $"only {string.Join(", ", offered)}"
        : fitted.Theme.Length == 0 && name is "subtheme" or "zone" ? "because no start theme is picked"
        : "none at all";
      return $"The form offers no start {name} \"{value}\", {reason}.";
    }
  }

  #endregion

  #region Maps

  /// <summary>
  /// Finds the state of the form for a map.
  /// </summary>
  /// <param name="start">What the map started with.</param>
  /// <returns>State of the form, not fitted to any catalog; a map without a builder counts as made with the library's default one.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="start"/> is null.</exception>
  public static DatStartFormSettings Of(CnfMapStart start)
  {
    ArgumentNullException.ThrowIfNull(start);
    return new DatStartFormSettings
    {
      Builder = start.Builder ?? LibraryBuilder,
      Size = start.Size is { } size ? string.Create(CultureInfo.InvariantCulture, $"{size.X} x {size.Y} x {size.Z}") : string.Empty,
      Theme = start.Theme ?? string.Empty,
      Subtheme = start.Subtheme ?? string.Empty,
      Zone = start.Zone ?? string.Empty,
      Tags = string.Join(", ", start.Tags),
      Graph = start.UseGraph switch { true => EnStartGraph.Yes, false => EnStartGraph.No, _ => EnStartGraph.Automatic },
    };
  }

  #endregion
}
