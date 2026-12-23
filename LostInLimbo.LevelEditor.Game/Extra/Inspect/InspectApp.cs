using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Extra.Inspect.Data;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Tells about the application itself, restores its minimized window, and quits it.
/// </summary>
public sealed class InspectApp : IInspectArea
{
  /// <summary>Route that describes the application.</summary>
  public const string InfoRoute = "app-info";

  /// <summary>Route that quits.</summary>
  public const string QuitRoute = "editor/quit";

  /// <summary>Route that restores the minimized window.</summary>
  public const string RestoreRoute = "window/restore";

  /// <summary>Gets the routes of this area.</summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(InfoRoute, "Name, version and build, frame rate, size and state of the window, UI scale."),
    InspectRoute.Change(QuitRoute, "Closes the editor, like Quit in the main menu. Settings are saved, the level is not.",
                        EnInspectBlock.Busy),
    // The taskbar works for the user at any time, too.
    InspectRoute.Change(RestoreRoute, $"Restores the minimized window, without giving it the focus. Answers like '{InfoRoute}'.",
                        EnInspectBlock.None),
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
  public InspectApp(InspectGate gate, InspectHost host)
  {
    _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    _host = host ?? throw new ArgumentNullException(nameof(host));
  }

  /// <inheritdoc />
  public IReadOnlyList<InspectRoute> Routes => AllRoutes;

  /// <inheritdoc />
  public Task<object> HandleAsync(InspectRoute route, InspectRequest request, CancellationToken stopping)
  {
    ArgumentNullException.ThrowIfNull(route);
    ArgumentNullException.ThrowIfNull(request);
    return _gate.RunAsync<object>(route.BlockedBy, () =>
    {
      InspectGate.Require(_host.FindUi()); // it saves the settings on exit
      if (request.Route == RestoreRoute && !_host.Window.Restore())
        throw new InspectException("The window is not minimized.", InspectResponse.Conflict);
      return request.Route == QuitRoute
        ? new InspectLastAnswer(new DatInspectQuit(true), QuitAsync)
        : _host.ReadApp();
    });
  }

  /// <summary>
  /// Quits. Not refused anymore, whatever the user opened in the meantime: the caller was told that the editor closes.
  /// </summary>
  /// <returns>Task that ends once the editor was told to close.</returns>
  private Task QuitAsync() => _gate.RunAsync(EnInspectBlock.None, () =>
  {
    _host.Quit();
    return true;
  });
}
