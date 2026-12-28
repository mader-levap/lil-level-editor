using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Services.Settings.Data;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Data;
using LostInLimbo.LevelGen.Data.Config.Graph;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Tells and changes the values in the generation forms without starting a run, as the user does with the level generation
/// panel. Also reads form values for the commands that take some (<see cref="InspectCommands"/>).
/// </summary>
public sealed class InspectForms : IInspectArea
{
  /// <summary>Route that tells what is in the forms.</summary>
  public const string FormsRoute = "forms";

  /// <summary>Route that changes the forms.</summary>
  public const string SetFormsRoute = "set-forms";

  /// <summary>Parameter that leaves the seed box blank.</summary>
  internal const string RandomSeedParameter = "randomSeed";

  /// <summary>Parameter that switches the configuration override.</summary>
  internal const string OverrideActiveParameter = "overrideActive";

  /// <summary>Value of <c>graphBuilder</c>, and of what the map starts with, that leaves the choice to the library.</summary>
  private const string Auto = "auto";

  /// <summary>Gets the parameters that change form values.</summary>
  internal static IReadOnlyList<string> Parameters { get; } = ["seed", RandomSeedParameter, "difficulty", "manyThemes", "graphBuilder", "catalog",
    OverrideActiveParameter, "startBuilder", "startSize", "startTheme", "startSubtheme", "startZone", "startTags", "startGraph"];

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(FormsRoute, "Values in the generation forms, the values to choose from, and whether they can be changed now."),
    InspectRoute.Change(SetFormsRoute, "Changes the generation forms without starting a run. What isn't given stays. " +
                        $"{RandomSeedParameter}: blank seed box, so each run takes its seed from the current time. {Auto}, for the " +
                        "graph builder or one of 'start...', leaves the choice to the library. These count only while the configuration override is " +
                        $"on ({OverrideActiveParameter}); without that parameter, any other value for them switches it on. Not possible " +
                        $"during a run, also a paused one. Answers like '{FormsRoute}'.",
                        EnInspectBlock.Busy, [.. Parameters]),
  ];

  /// <summary>Way to the game thread.</summary>
  private readonly InspectGate _gate;

  /// <summary>Editor parts.</summary>
  private readonly InspectHost _host;

  /// <summary>
  /// Creates the area.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="host">Editor parts.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public InspectForms(InspectGate gate, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public async Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    LevelGenCommandInputs? inputs = null;
    if (request.Route == SetFormsRoute)
    {
      request.RequireValues();
      inputs = Read(request);
    }
    return await _gate.RunAsync(route.BlockedBy, () =>
    {
      ILevelGenControl control = InspectGate.Require(_host.FindLevelGen());
      if (inputs != null)
      {
        LevelGenCommandResult result = control.SetForms(inputs);
        if (result.Outcome != EnLevelGenCommandOutcome.Accepted) throw InspectCommands.Refusal(result);
      }
      return Describe(InspectGate.Require(control.Forms));
    }).ConfigureAwait(false);
  }

  /// <summary>
  /// Describes the forms.
  /// </summary>
  /// <param name="forms">Forms.</param>
  /// <returns>Answer.</returns>
  private static DatInspectForms Describe(LevelGenForms forms)
  {
    DatLevelGenSettings values = forms.Values;
    DatStartFormSettings start = values.Start;
    StartFormChoices choices = forms.StartChoices;
    string? seed = values.Properties.TextSeed;
    bool randomSeed = string.IsNullOrWhiteSpace(seed); // the library's rule for taking the current time
    return new DatInspectForms(
      forms.CanChange, randomSeed ? null : seed, randomSeed, values.Properties.Difficulty, values.Properties.ManyThemes,
      values.Configuration.Active, values.Configuration.GraphBuilder?.ToString() ?? Auto,
      values.Catalog, OrAuto(start.Builder), OrAuto(start.Size), OrAuto(start.Theme), OrAuto(start.Subtheme), OrAuto(start.Zone),
      OrAuto(start.Tags), StartGraphs[(int)start.Graph], DifficultyPresets.All, [Auto, .. Enum.GetNames<EnGraphBuilder>()], forms.Catalogs,
      WithAuto(choices.Builders), WithAuto(choices.Themes), WithAuto(choices.Subthemes), WithAuto(choices.Zones), StartGraphs);

    static string OrAuto(string value) => string.IsNullOrWhiteSpace(value) ? Auto : value;
    static IReadOnlyList<string> WithAuto(IReadOnlyList<string> keys) => [Auto, .. keys];
  }

  /// <summary>Values of <c>startGraph</c>, in the order of <see cref="EnStartGraph"/>.</summary>
  private static readonly string[] StartGraphs = [Auto, "yes", "no"];

  #region Reading requests

  /// <summary>
  /// Reads the form values to change.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Values; empty when none is given.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  internal static LevelGenCommandInputs Read(InspectRequest request)
  {
    // Not trimmed like other texts: spaces are part of a seed.
    string? seed = request.Query.GetValueOrDefault("seed");
    if (request.Bool(RandomSeedParameter, false))
      seed = seed == null ? string.Empty : throw new InspectException($"Give either 'seed' or '{RandomSeedParameter}', not both.");
    int? difficulty = request.Text("difficulty") == null ? null : request.Int("difficulty", 0);
    bool? manyThemes = request.Text("manyThemes") == null ? null : request.Bool("manyThemes", false);
    bool? overrideActive = request.Text(OverrideActiveParameter) == null ? null : request.Bool(OverrideActiveParameter, false);
    return new LevelGenCommandInputs(seed, difficulty, manyThemes, ReadOverrides(request), request.Text("catalog"), ReadStart(request), overrideActive);
  }

  /// <summary>
  /// Reads what the map starts with. Whether they can be used is said by the form.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Values; null when none is given.</returns>
  /// <exception cref="InspectException">Unknown graph choice.</exception>
  private static LevelGenStartInputs? ReadStart(InspectRequest request)
  {
    EnStartGraph? graph = null;
    if (request.Text("startGraph") is { } text)
    {
      int index = Array.FindIndex(StartGraphs, choice => choice.Equals(text, StringComparison.OrdinalIgnoreCase));
      if (index < 0) throw new InspectException($"Parameter 'startGraph' must be one of {string.Join(", ", StartGraphs)}, got '{text}'.");
      graph = (EnStartGraph)index;
    }

    var start = new LevelGenStartInputs(Read("startBuilder"), Read("startSize"), Read("startTheme"), Read("startSubtheme"), Read("startZone"),
                                        Read("startTags"), graph);
    return start == LevelGenStartInputs.None ? null : start;

    string? Read(string name) => request.Text(name) is not { } value ? null : value.Equals(Auto, StringComparison.OrdinalIgnoreCase) ? string.Empty : value;
  }

  /// <summary>
  /// Reads the graph builder.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Overrides; null when none is given.</returns>
  /// <exception cref="InspectException">Unknown graph builder.</exception>
  private static LevelGenConfigOverrides? ReadOverrides(InspectRequest request)
  {
    if (request.Text("graphBuilder") is not { } text) return null;
    if (text.Equals(Auto, StringComparison.OrdinalIgnoreCase)) return LevelGenConfigOverrides.None;

    // By name only; Enum.Parse would take numbers too.
    foreach (EnGraphBuilder builder in Enum.GetValues<EnGraphBuilder>())
    {
      if (text.Equals(builder.ToString(), StringComparison.OrdinalIgnoreCase)) return new LevelGenConfigOverrides(builder);
    }
    throw new InspectException(
      $"Parameter 'graphBuilder' must be {string.Join(", ", Enum.GetNames<EnGraphBuilder>())} or {Auto}, got '{text}'.");
  }

  #endregion
}
