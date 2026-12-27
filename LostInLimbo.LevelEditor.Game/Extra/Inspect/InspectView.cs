using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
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
                                 "screen-space AO, scene lighting, and why no level is shown (problem), if so."),
    InspectRoute.Change(SetViewRoute, $"Changes what the 3D view shows. What isn't given stays. Answers like '{ViewRoute}'.",
                        EnInspectBlock.Busy, "debugOverlay", "chunkBorders", "areas", "reservations", "collisions", "pois",
                        "realizer", "screenSpaceAo", "sceneLighting"),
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
    bool screenSpaceAo = request.Bool("screenSpaceAo", _host.RenderingEffects.Effects.ScreenSpaceAmbientOcclusion);
    EnSceneLighting sceneLighting = request.Choice<EnSceneLighting>("sceneLighting") ?? _host.SceneLighting.Lighting;

    level.DebugOverlayVisible = debugOverlay;
    level.DebugOverlayParts = parts;
    level.SelectedRealizer = realizer;
    _host.RenderingEffects.Effects = _host.RenderingEffects.Effects with { ScreenSpaceAmbientOcclusion = screenSpaceAo };
    _host.SceneLighting.Lighting = sceneLighting;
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
  /// Describes what the view shows. Game thread.
  /// </summary>
  /// <returns>Answer.</returns>
  private DatInspectView Describe()
  {
    ILevelRealService level = _host.LevelReal;
    return new DatInspectView(
      level.DebugOverlayVisible, level.DebugOverlayParts.ChunkBorders, level.DebugOverlayParts.Areas, level.DebugOverlayParts.Reservations,
      level.DebugOverlayParts.Collisions, level.DebugOverlayParts.Pois, level.SelectedRealizer,
      _host.RenderingEffects.Effects.ScreenSpaceAmbientOcclusion, _host.SceneLighting.Lighting,
      level.RealizerNames, level.CatalogId, LevelGenStatusMessages.CatalogReason(level.Problems));
  }
}
