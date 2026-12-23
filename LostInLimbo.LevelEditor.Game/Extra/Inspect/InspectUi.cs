using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LostInLimbo.LevelEditor.Ui.Gum.App.Editor;
using LostInLimbo.LevelEditor.Ui.Gum.App.Menu;
using LostInLimbo.LevelEditor.Ui.Main;

namespace LostInLimbo.LevelEditor.Extra.Inspect;

/// <summary>
/// Tells what of the UI is open, answers dialogs, opens and closes the main menu and switches the overlay. Other changes are refused
/// while a dialog or the menu is open, so answering and closing are the way on.
/// </summary>
public sealed class InspectUi : IInspectArea
{
  /// <summary>Route that tells what is open.</summary>
  public const string StateRoute = "ui/state";

  /// <summary>Route that answers the open dialog.</summary>
  public const string AnswerRoute = "dialog/answer";

  /// <summary>Route that opens the main menu.</summary>
  public const string OpenMenuRoute = "menu/open";

  /// <summary>Route that closes the main menu.</summary>
  public const string CloseMenuRoute = "menu/close";

  /// <summary>Route that shows or closes an overlay.</summary>
  public const string OverlayRoute = "show-overlay";

  /// <summary>Answer that presses the confirming button.</summary>
  private const string ConfirmAnswer = "confirm";

  /// <summary>Answer that presses the cancel button.</summary>
  private const string CancelAnswer = "cancel";

  /// <summary>Pages the main menu can be opened on. Declared before <see cref="AllRoutes"/>, which uses it.</summary>
  private static readonly EnMenuPage[] MenuPages = [EnMenuPage.Main, EnMenuPage.Options, EnMenuPage.Maps];

  /// <summary>
  /// Gets the routes of this area. Nothing blocks those that answer a dialog or close the menu: they are there for the time
  /// something is open.
  /// </summary>
  public static IReadOnlyList<InspectRoute> AllRoutes { get; } =
  [
    InspectRoute.Read(StateRoute, "What is open: page of the main menu, dialog, overlay; whether a machinima plays."),
    InspectRoute.Change(AnswerRoute, $"Answers the open dialog: '{ConfirmAnswer}' or '{CancelAnswer}'. 'id' is the dialog's in " +
                                     $"'{StateRoute}', so that no other dialog than the one read is answered.",
                        EnInspectBlock.None, "id", "answer"),
    InspectRoute.Change(OpenMenuRoute, $"Opens the main menu on a 'page': {string.Join(", ", MenuPages)}. Other changes are refused until " +
                                       $"'{CloseMenuRoute}'.", EnInspectBlock.Busy, "page"),
    InspectRoute.Change(CloseMenuRoute, "Closes the main menu. Options that were not applied are dropped.", EnInspectBlock.None),
    InspectRoute.Change(OverlayRoute, $"Shows an overlay instead of the open one: {string.Join(", ", Enum.GetNames<EnOverlay>())}.",
                        EnInspectBlock.Busy, "overlay"),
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
  public InspectUi(InspectGate gate, InspectHost host)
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
    Func<IEditorUiControl, string?> action = Parse(request);
    return await _gate.RunAsync(route.BlockedBy, () =>
    {
      IEditorUiControl ui = InspectGate.Require(_host.FindUi());
      if (action(ui) is { } refusal) throw new InspectException(refusal, InspectResponse.Conflict);
      return ui.State; // after the action: an answered dialog may have opened another one
    }).ConfigureAwait(false);
  }

  /// <summary>
  /// Reads what to do.
  /// </summary>
  /// <param name="request">Request.</param>
  /// <returns>Action on the game thread; returns why it was refused, null when it was done.</returns>
  /// <exception cref="InspectException">Bad parameter.</exception>
  private static Func<IEditorUiControl, string?> Parse(InspectRequest request)
  {
    switch (request.Route)
    {
      case AnswerRoute:
        int id = request.RequiredInt("id");
        bool confirm = request.Text("answer")?.ToLowerInvariant() switch
        {
          ConfirmAnswer => true,
          CancelAnswer => false,
          var other => throw new InspectException($"Parameter 'answer' must be '{ConfirmAnswer}' or '{CancelAnswer}', got '{other}'."),
        };
        return ui => ui.AnswerDialog(id, confirm);
      case OpenMenuRoute:
        EnMenuPage page = request.Choice<EnMenuPage>("page") ?? throw new InspectException("Parameter 'page' is required.");
        if (!MenuPages.Contains(page)) throw new InspectException($"Parameter 'page' must be one of {string.Join(", ", MenuPages)}, got '{page}'.");
        return ui => ui.OpenMenu(page);
      case CloseMenuRoute:
        return ui => ui.CloseMenu();
      case OverlayRoute:
        EnOverlay overlay = request.Choice<EnOverlay>("overlay") ?? throw new InspectException("Parameter 'overlay' is required.");
        return ui =>
        {
          ui.ShowOverlay(overlay);
          return null;
        };
      default:
        return _ => null;
    }
  }
}
