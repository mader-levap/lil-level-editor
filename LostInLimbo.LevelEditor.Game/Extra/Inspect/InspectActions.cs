using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Gives requests that operate the editor, or look at its UI, to the area that handles their route.
/// <see cref="WorldInspector"/> answers the requests about the world.
/// </summary>
public sealed class InspectActions
{
  /// <summary>Gets the routes of all areas.</summary>
  public static IReadOnlyList<InspectRoute> Routes { get; } =
  [
    .. InspectExport.AllRoutes,
    .. InspectCommands.AllRoutes,
    .. InspectForms.AllRoutes,
    .. InspectStatusLog.AllRoutes,
    .. InspectUi.AllRoutes,
    .. InspectScreenshot.AllRoutes,
    .. InspectView.AllRoutes,
    .. InspectLeaves.AllRoutes,
    .. InspectOptions.AllRoutes,
    .. InspectCameraCommands.AllRoutes,
    .. InspectMachinima.AllRoutes,
    .. InspectMapFiles.AllRoutes,
    .. InspectGraphView.AllRoutes,
    .. InspectApp.AllRoutes,
  ];

  /// <summary>Areas by route.</summary>
  private readonly Dictionary<string, (IInspectArea Area, InspectRoute Route)> _areas;

  /// <summary>
  /// Creates the dispatcher.
  /// </summary>
  /// <param name="areas">Areas; each route belongs to one of them.</param>
  /// <exception cref="ArgumentNullException"><paramref name="areas"/> is null.</exception>
  /// <exception cref="ArgumentException">Two areas have the same route.</exception>
  public InspectActions(params IInspectArea[] areas)
  {
    ArgumentNullException.ThrowIfNull(areas);
    _areas = areas.SelectMany(area => area.Routes.Select(route => (area, route))).ToDictionary(pair => pair.route.Name);
  }

  /// <summary>
  /// Creates the dispatcher with all areas.
  /// </summary>
  /// <param name="gate">Way to the game thread.</param>
  /// <param name="takeSnapshot">Takes a snapshot of the generation state (called on the game thread).</param>
  /// <param name="host">Editor parts.</param>
  /// <returns>Dispatcher.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static InspectActions Create(InspectGate gate, Func<InspectSnapshot> takeSnapshot, InspectHost host) => new(
    new InspectExport(gate, takeSnapshot, host),
    new InspectCommands(gate, takeSnapshot, host),
    new InspectForms(gate, host),
    new InspectStatusLog(gate, host),
    new InspectUi(gate, host),
    new InspectScreenshot(gate, host),
    new InspectView(gate, host),
    new InspectLeaves(gate, host),
    new InspectOptions(gate, host),
    new InspectCameraCommands(gate, takeSnapshot, host),
    new InspectMachinima(gate, host),
    new InspectMapFiles(gate, host),
    new InspectGraphView(gate, host),
    new InspectApp(gate, host));

  /// <summary>
  /// Tells whether an area handles a route.
  /// </summary>
  /// <param name="route">Route, normalized (see <see cref="InspectRequest.Route"/>).</param>
  /// <returns>True for a route that <see cref="HandleAsync"/> answers.</returns>
  public bool Handles(string route) => _areas.ContainsKey(route);

  /// <summary>
  /// Answers a request. Pool thread.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <param name="stopping">Canceled on shutdown.</param>
  /// <returns>Answer; an error answer for bad parameters or something that is not possible now.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
  /// <exception cref="TimeoutException">The game thread did not answer in time.</exception>
  /// <exception cref="OperationCanceledException">The editor is shutting down.</exception>
  /// <exception cref="ObjectDisposedException">The editor is shutting down.</exception>
  public async Task<InspectResponse> HandleAsync(InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(request);
    try
    {
      if (!_areas.TryGetValue(request.Route, out (IInspectArea Area, InspectRoute Route) found))
        throw new InspectException($"Unknown route '{request.Route}'. See 'help'.", InspectResponse.NotFound);

      found.Route.CheckParameters(request);
      return InspectResponse.Success(await found.Area.HandleAsync(found.Route, request, stopping).ConfigureAwait(false));
    }
    catch (InspectException exception)
    {
      return InspectResponse.Error(exception.StatusCode, exception.Message);
    }
  }
}
