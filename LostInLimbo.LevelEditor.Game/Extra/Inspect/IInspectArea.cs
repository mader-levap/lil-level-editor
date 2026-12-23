using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Handles the routes of one part of the editor, for example level generation or the camera. Engine- and transport-free.
/// Its routes also have to be listed in <see cref="InspectActions.Routes"/>.
/// </summary>
public interface IInspectArea
{
  /// <summary>Gets the routes it handles.</summary>
  IReadOnlyList<InspectRoute> Routes { get; }

  /// <summary>
  /// Carries out a request. Pool thread; what touches the editor goes through <see cref="InspectGate"/>.
  /// </summary>
  /// <param name="route">Route of the request, one of <see cref="Routes"/>.</param>
  /// <param name="request">Request; its parameter names are already checked.</param>
  /// <param name="stopping">Cancelled on shutdown.</param>
  /// <returns>Answer, to be serialized.</returns>
  /// <exception cref="InspectException">Bad parameter, or not possible now.</exception>
  /// <exception cref="TimeoutException">The game thread did not answer in time.</exception>
  /// <exception cref="OperationCanceledException">The editor is shutting down.</exception>
  /// <exception cref="ObjectDisposedException">The editor is shutting down.</exception>
  Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping);
}
