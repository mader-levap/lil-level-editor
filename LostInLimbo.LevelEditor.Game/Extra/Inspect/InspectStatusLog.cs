using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Reads and clears the status log of the level generation panel.
/// </summary>
public sealed class InspectStatusLog : IInspectArea
{
  /// <summary>Route that reads the log.</summary>
  public const string LogRoute = "status-log";

  /// <summary>Route that clears the log.</summary>
  public const string ClearRoute = "status-log/clear";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(LogRoute, $"Lines of the status log, newest first (paged). The editor keeps the last {StatusLog.DefaultMaxEntries}.",
                      "offset", "limit"),
    InspectRoute.Change(ClearRoute, "Clears the status log.", EnInspectBlock.Busy),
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
  public InspectStatusLog(InspectGate gate, InspectHost host)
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
    return await _gate.RunAsync<object>(route.BlockedBy, () =>
    {
      ILevelGenControl control = InspectGate.Require(_host.FindLevelGen());
      return request.Route == ClearRoute
        ? new DatInspectLogCleared(control.ClearLog())
        : WorldInspector.Page(request, control.LogLines.Reverse().ToArray(), line => line);
    }).ConfigureAwait(false);
  }
}
