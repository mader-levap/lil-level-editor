using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Lists, opens and closes the leaves of doors, the casements of windows and the moving parts of entities, as the key F does.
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
    InspectRoute.Read(LeavesRoute, "What can be opened, and how far open it is, 0 (closed) to 1 (paged): leaves of doors and casements of windows ('opening' is their " +
                                   "id in map objects of the kind openings), and moving parts of furniture, such as sliding doors of showers ('entity' is its id in those " +
                                   "of the kind entities). Without what the height limit hides.",
                      "opening", "entity", "offset", "limit"),
    InspectRoute.Change(SetLeavesRoute, "Opens or closes leaves in the 3D view; the world stays as it is. 'open' is how far, 0 to 1. For all leaves, or those of one " +
                                        "'opening' or 'entity', or the one with the number 'leaf' of it. Answers with how many were told to.",
                        EnInspectBlock.Busy, "open", "opening", "entity", "leaf"),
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
    int? opening = OptionalInt("opening"), entity = OptionalInt("entity"), number = OptionalInt("leaf");
    if (opening != null && entity != null) throw new InspectException("Give 'opening' or 'entity', not both.");
    if (number != null && opening == null && entity == null) throw new InspectException("Parameter 'leaf' needs 'opening' or 'entity' as well.");
    EnPieceSource owner = entity != null ? EnPieceSource.Entity : EnPieceSource.Opening;
    int? id = opening ?? entity;
    if (change && request.Text("open") == null) throw new InspectException("Parameter 'open' is missing.");
    float open = request.Float("open", 0.0f);
    if (open is not (>= 0.0f and <= 1.0f)) throw new InspectException("Parameter 'open' must be from 0 to 1.");

    return await _gate.RunAsync<object>(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi());
      Leaf[] leaves = [.. _host.LevelReal.Leaves.Where(leaf => (id == null || (leaf.Owner == owner && leaf.OwnerId == id)) && (number == null || leaf.Number == number))];
      if (leaves.Length == 0 && id != null)
      {
        throw new InspectException($"{owner} {id} has no {(number == null ? "leaf" : $"leaf {number}")} that can be opened, or it isn't shown. '{LeavesRoute}' lists those there are.",
                                   InspectResponse.NotFound);
      }
      if (!change) return WorldInspector.Page(request, leaves, Describe);
      foreach (Leaf leaf in leaves) leaf.MoveTo(open);
      return new DatInspectLeavesSet(leaves.Length, open, leaves.Length == 0 ? 0.0f : Leaf.SecondsToOpen);
    }).ConfigureAwait(false);

    int? OptionalInt(string name) => request.Text(name) != null ? request.RequiredInt(name) : null;
  }

  /// <summary>Tells about a leaf what clients may know.</summary>
  private static DatInspectLeaf Describe(Leaf leaf)
  {
    bool isOpening = leaf.Owner == EnPieceSource.Opening;
    float slide = leaf.Motion.Slide.Length();
    return new DatInspectLeaf(isOpening ? leaf.OwnerId : null, isOpening ? null : leaf.OwnerId, leaf.Number, leaf.Openness, leaf.Target,
                              leaf.Motion.OpenAngle != 0.0f ? leaf.Motion.OpenAngle : null, slide > 0.0f ? slide : null);
  }
}
