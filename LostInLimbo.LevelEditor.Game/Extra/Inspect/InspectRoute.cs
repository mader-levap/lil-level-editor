using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// States of the editor in which a route is refused, because the user could not do the same then.
/// </summary>
[Flags]
public enum EnInspectBlock
{
  /// <summary>Always possible.</summary>
  None = 0,

  /// <summary>Refused while the main menu or a dialog is open: it covers the rest of the UI.</summary>
  Modal = 1,

  /// <summary>Refused while a machinima plays: the UI is hidden, and a change would spoil the clip.</summary>
  Machinima = 2,

  /// <summary>Refused in all of these states: the usual choice for a route that changes something.</summary>
  Busy = Modal | Machinima,
}

/// <summary>
/// Description of a route handled by an <see cref="IInspectArea"/>.
/// </summary>
/// <param name="Name">Route as in <see cref="InspectRequest.Route"/>.</param>
/// <param name="Description">What it does, for the help answer.</param>
/// <param name="Parameters">Known parameters. Others are refused: a misspelled one must not do something else than asked.</param>
/// <param name="Method">HTTP method it needs.</param>
/// <param name="BlockedBy">States of the editor in which it is refused.</param>
public sealed record InspectRoute(
  string Name, string Description, IReadOnlyList<string> Parameters, string Method, EnInspectBlock BlockedBy)
{
  /// <summary>Hint for routes that change something.</summary>
  private const string HeaderNote = $"Needs the header '{InspectRequestGuard.HeaderName}: {InspectRequestGuard.HeaderValue}'.";

  /// <summary>
  /// Describes a route that only reads. It is always possible.
  /// </summary>
  /// <param name="name">Route.</param>
  /// <param name="description">What it answers.</param>
  /// <param name="parameters">Known parameters.</param>
  /// <returns>Route.</returns>
  public static InspectRoute Read(string name, string description, params string[] parameters) =>
    new(name, description, parameters, InspectRequestGuard.ReadMethod, EnInspectBlock.None);

  /// <summary>
  /// Describes a route that changes something.
  /// </summary>
  /// <param name="name">Route.</param>
  /// <param name="description">What it does.</param>
  /// <param name="blockedBy">States of the editor in which it is refused.</param>
  /// <param name="parameters">Known parameters.</param>
  /// <returns>Route.</returns>
  public static InspectRoute Change(string name, string description, EnInspectBlock blockedBy, params string[] parameters) =>
    new(name, description, parameters, InspectRequestGuard.WriteMethod, blockedBy);

  /// <summary>
  /// Describes the route for the help answer.
  /// </summary>
  /// <returns>Route entry.</returns>
  public DatInspectRoute ToHelp() => new(
    Name,
    Method == InspectRequestGuard.WriteMethod ? $"{Description} {HeaderNote}" : Description,
    Parameters.Count > 0 ? string.Join(", ", Parameters) : null,
    Method);

  /// <summary>
  /// Refuses unknown parameters, and empty ones, which would be taken for ones that aren't given.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <exception cref="ArgumentNullException"><paramref name="request"/> is null.</exception>
  /// <exception cref="InspectException">Unknown or empty parameter.</exception>
  public void CheckParameters(InspectRequest request)
  {
    ArgumentNullException.ThrowIfNull(request);
    foreach (string name in request.Query.Keys)
    {
      if (Parameters.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
      string known = Parameters.Count > 0 ? string.Join(", ", Parameters) : "no parameters";
      throw new InspectException($"Unknown parameter '{name}' for '{Name}'. It takes {known}.");
    }
    request.RefuseEmptyValues();
  }
}
