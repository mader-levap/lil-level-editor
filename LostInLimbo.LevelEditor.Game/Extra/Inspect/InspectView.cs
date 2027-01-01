using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Ui.Gum.App.LevelGen.Helpers;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Tells and changes what the 3D view shows, as the buttons of the view toolbar do. The buttons follow.
/// </summary>
public sealed class InspectView : IInspectArea
{
  /// <summary>Route that tells what the view shows.</summary>
  public const string ViewRoute = "view";

  /// <summary>Route that changes what the view shows.</summary>
  public const string SetViewRoute = "set-view";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(ViewRoute, "What the 3D view shows: debug overlay and its parts, theme catalog of the level, realizer and those to choose from, " +
                                 "screen-space AO, lens flare, whether near lamps get shadows first, whether lamps have light profiles, whether the sky's light comes in through windows only, scene lighting, height above which the level is hidden, how damaged the level is shown (wear, corruption, 0 to 1, and whether they are the level's own; their unevenness, the sizes of their patterns, and whether a test picture shows their place instead), " +
                                 "and why no level is shown (problem), if so."),
    InspectRoute.Change(SetViewRoute, $"Changes what the 3D view shows. What isn't given stays. Answers like '{ViewRoute}'.",
                        EnInspectBlock.Busy, "debugOverlay", "chunkBorders", "areas", "reservations", "collisions", "pois",
                        "realizer", "screenSpaceAo", "lensFlare", "nearLampShadowsFirst", "lightProfiles", "skyLightProbe", "sceneLighting", "height", "wearFromLevel", "wear", "corruption", "corruptionSet", "debugUv",
                        "wearUnevenness", "wearScaleWalls", "wearScaleModels"),
  ];

  /// <summary>Height that hides nothing.</summary>
  public const string AllHeights = "all";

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
  public InspectView(InspectGate gate, InspectHost host)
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
    bool change = request.Route == SetViewRoute;
    if (change) request.RequireValues();
    return await _gate.RunAsync(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi());
      if (change) Change(request);
      return Describe();
    }).ConfigureAwait(false);
  }

  /// <summary>
  /// Changes what is given. Game thread.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <exception cref="InspectException">Bad parameter; nothing was changed.</exception>
  private void Change(InspectRequest request)
  {
    ILevelRealService level = _host.LevelReal;
    DebugOverlayParts parts = level.DebugOverlayParts;

    // Everything is read before anything is set, so a bad parameter leaves the view as it was.
    bool debugOverlay = request.Bool("debugOverlay", level.DebugOverlayVisible);
    parts = parts with
    {
      ChunkBorders = request.Bool("chunkBorders", parts.ChunkBorders),
      Areas = request.Bool("areas", parts.Areas),
      Reservations = request.Bool("reservations", parts.Reservations),
      Collisions = request.Bool("collisions", parts.Collisions),
      Pois = request.Bool("pois", parts.Pois),
    };
    string realizer = ReadRealizer(request);
    RenderingEffects effects = _host.RenderingEffects.Effects;
    effects = effects with
    {
      ScreenSpaceAmbientOcclusion = request.Bool("screenSpaceAo", effects.ScreenSpaceAmbientOcclusion),
      LensFlare = request.Bool("lensFlare", effects.LensFlare),
      NearLampShadowsFirst = request.Bool("nearLampShadowsFirst", effects.NearLampShadowsFirst),
      LightProfiles = request.Bool("lightProfiles", effects.LightProfiles),
      SkyLightProbe = request.Bool("skyLightProbe", effects.SkyLightProbe),
    };
    EnSceneLighting sceneLighting = request.Choice<EnSceneLighting>("sceneLighting") ?? _host.SceneLighting.Lighting;
    int? height = ReadHeight(request);
    LevelWear wear = ReadWear(request);

    level.DebugOverlayVisible = debugOverlay;
    level.DebugOverlayParts = parts;
    level.SelectedRealizer = realizer;
    _host.RenderingEffects.Effects = effects;
    _host.SceneLighting.Lighting = sceneLighting;
    level.HeightLimit = height;
    level.Wear = wear;
  }

  /// <summary>
  /// Reads the realizer.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Name of a realizer; the current one when none is given.</returns>
  /// <exception cref="InspectException">There is no such realizer, or it doesn't draw the level shown.</exception>
  private string ReadRealizer(InspectRequest request)
  {
    if (request.Text("realizer") is not { } name) return _host.LevelReal.SelectedRealizer;
    return _host.LevelReal.RealizerNames.FirstOrDefault(known => known.Equals(name, StringComparison.OrdinalIgnoreCase))
      ?? throw new InspectException(
        $"No realizer '{name}' draws levels of the theme catalog '{_host.LevelReal.CatalogId}'. " +
        $"Possible: {string.Join(", ", _host.LevelReal.RealizerNames)}.");
  }

  /// <summary>
  /// Reads how damaged the level is shown.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>The values; what isn't given is as now.</returns>
  /// <exception cref="InspectException">
  /// A number is out of range, there is no such look of corruption or test picture, or numbers are given although those of the level are asked for.
  /// </exception>
  private LevelWear ReadWear(InspectRequest request)
  {
    LevelWear current = _host.LevelReal.Wear;
    string set = current.CorruptionSet;
    if (request.Text("corruptionSet") is { } name)
    {
      set = WearSets.FindCorruption(name)?.Name
        ?? throw new InspectException($"There is no corruptionSet '{name}'. Possible: {string.Join(", ", WearSets.Corruptions.Select(known => known.Name))}.");
    }
    EnDebugUv debugUv = request.Choice<EnDebugUv>("debugUv") ?? current.DebugUv;
    // A number of one's own ends following the level, as moving a slider does.
    bool isOwn = request.Text("wear") != null || request.Text("corruption") != null;
    bool isFromLevel = request.Bool("wearFromLevel", current.IsFromLevel && !isOwn);
    if (isFromLevel && isOwn) throw new InspectException("With wearFromLevel=true wear and corruption are those of the level, so they can't be given.");

    var wear = new LevelWear(request.Float("wear", current.Wear), request.Float("corruption", current.Corruption), set)
    {
      IsFromLevel = isFromLevel,
      DebugUv = debugUv,
      Unevenness = request.Float("wearUnevenness", current.Unevenness),
      WallPatternScale = request.Float("wearScaleWalls", current.WallPatternScale),
      ModelPatternScale = request.Float("wearScaleModels", current.ModelPatternScale),
    };
    return wear.Problem() is { } problem ? throw new InspectException(problem) : wear;
  }

  /// <summary>
  /// Reads the height above which the level is hidden.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Height, null for none; the current one when none is given.</returns>
  /// <exception cref="InspectException">It isn't a height of the level shown, or there is no level.</exception>
  private int? ReadHeight(InspectRequest request)
  {
    if (request.Text("height") is not { } text) return _host.LevelReal.HeightLimit;
    if (text.Equals(AllHeights, StringComparison.OrdinalIgnoreCase)) return null;
    if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int height))
      throw new InspectException($"Parameter 'height' must be a whole number or '{AllHeights}', got '{text}'.");
    if (_host.LevelReal.Heights is not { } heights)
      throw new InspectException($"No level is shown, so there is no height {height} to hide it above. Without a level only '{AllHeights}' is possible.");
    return height >= heights.LowestLimit && height <= heights.HighestLimit
      ? height
      : throw new InspectException($"The level has no height {height}. Possible: {heights.LowestLimit} to {heights.HighestLimit}, or '{AllHeights}'.");
  }

  /// <summary>Writes a height the way it is read.</summary>
  private static string HeightText(int? height) => height?.ToString(CultureInfo.InvariantCulture) ?? AllHeights;

  /// <summary>
  /// Describes what the view shows. Game thread.
  /// </summary>
  /// <returns>Answer.</returns>
  private DatInspectView Describe()
  {
    ILevelRealService level = _host.LevelReal;
    LevelWear wear = level.Wear;
    return new DatInspectView(
      level.DebugOverlayVisible, level.DebugOverlayParts.ChunkBorders, level.DebugOverlayParts.Areas, level.DebugOverlayParts.Reservations,
      level.DebugOverlayParts.Collisions, level.DebugOverlayParts.Pois, level.SelectedRealizer,
      _host.RenderingEffects.Effects.ScreenSpaceAmbientOcclusion, _host.RenderingEffects.Effects.LensFlare, _host.RenderingEffects.Effects.NearLampShadowsFirst,
      _host.RenderingEffects.Effects.LightProfiles, _host.RenderingEffects.Effects.SkyLightProbe, _host.SceneLighting.Lighting,
      HeightText(level.HeightLimit), HeightText(level.ShownHeightLimit),
      level.Heights is { } heights ? new DatInspectHeightRange(heights.LowestLimit, heights.HighestLimit) : null,
      wear.IsFromLevel, wear.Wear, wear.Corruption, wear.CorruptionSet, [.. WearSets.Corruptions.Select(set => set.Name)], wear.DebugUv,
      wear.Unevenness, wear.WallPatternScale, wear.ModelPatternScale,
      level.RealizerNames, level.CatalogId, LevelGenStatusMessages.CatalogReason(level.Problems));
  }
}
