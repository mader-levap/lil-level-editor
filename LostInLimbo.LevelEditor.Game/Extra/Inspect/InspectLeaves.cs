using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Lists, opens and closes the leaves of doors and the casements of windows, as the key F does.
/// </summary>
public sealed class InspectLeaves : IInspectArea
{
  /// <summary>Route that lists them.</summary>
  public const string LeavesRoute = "leaves";

  /// <summary>Route that opens and closes them.</summary>
  public const string SetLeavesRoute = "set-leaves";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(LeavesRoute, "Leaves of doors and casements of windows that can be opened, and how far open they are, 0 (closed) to 1 (paged). " +
                                   "'opening' is the id of a door or window in map objects of the kind openings. Without what the height limit hides.",
                      "opening", "offset", "limit"),
    InspectRoute.Change(SetLeavesRoute, "Opens or closes leaves in the 3D view; the world stays as it is. 'open' is how far, 0 to 1. For all leaves, or those of one " +
                                        "'opening', or the one with the number 'leaf' of it. Answers with how many were told to.",
                        EnInspectBlock.Busy, "open", "opening", "leaf"),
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
  public InspectLeaves(InspectGate gate, InspectHost host)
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
    bool change = request.Route == SetLeavesRoute;
    int? opening = request.Text("opening") != null ? request.RequiredInt("opening") : null, number = request.Text("leaf") != null ? request.RequiredInt("leaf") : null;
    if (number != null && opening == null) throw new InspectException("Parameter 'leaf' needs 'opening' as well.");
    if (change && request.Text("open") == null) throw new InspectException("Parameter 'open' is missing.");
    float open = request.Float("open", 0.0f);
    if (open is not (>= 0.0f and <= 1.0f)) throw new InspectException("Parameter 'open' must be from 0 to 1.");

    return await _gate.RunAsync<object>(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi());
      Leaf[] leaves = [.. _host.LevelReal.Leaves.Where(leaf => (opening == null || leaf.OpeningId == opening) && (number == null || leaf.Number == number))];
      if (leaves.Length == 0 && opening != null)
      {
        throw new InspectException($"Opening {opening} has no {(number == null ? "leaf" : $"leaf {number}")} that can be opened, or it isn't shown. '{LeavesRoute}' lists those there are.",
                                   InspectResponse.NotFound);
      }
      if (!change) return WorldInspector.Page(request, leaves, leaf => new DatInspectLeaf(leaf.OpeningId, leaf.Number, leaf.Openness, leaf.Target, leaf.OpenAngle));
      foreach (Leaf leaf in leaves) leaf.MoveTo(open);
      return new DatInspectLeavesSet(leaves.Length, open, leaves.Length == 0 ? 0.0f : Leaf.SecondsToOpen);
    }).ConfigureAwait(false);
  }
}
