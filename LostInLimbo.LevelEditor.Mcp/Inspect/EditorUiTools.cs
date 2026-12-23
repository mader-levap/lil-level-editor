using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the editor's menu, dialogs and overlays.
/// </summary>
[McpServerToolType]
public sealed class EditorUiTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public EditorUiTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Tells what is open.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "ui_state", ReadOnly = true), Description(
    "What is open in the running editor: page of the main menu (Closed, Main, Options, Maps), dialog with id, title, message and " +
    "buttons (absent when none is open), overlay, and whether a machinima plays. While the menu or a dialog is open, tools that " +
    "change something are refused, just as the user cannot click anything else then.")]
  public Task<string> State(CancellationToken cancellationToken = default) => _client.Get("ui/state", cancellationToken);

  /// <summary>Answers the dialog.</summary>
  /// <param name="id">Dialog id.</param>
  /// <param name="answer">Answer.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "dialog_answer", ReadOnly = false, Destructive = true), Description(
    "Presses a button of the dialog that is open in the running editor. Confirming does what the dialog asks about, for example " +
    "overwriting or deleting a file, so read it with ui_state first. The user may have opened it: confirm only what the user " +
    "wants. Answers with the same as ui_state.")]
  public Task<string> AnswerDialog(
    [Description("Id of the dialog, from ui_state.")] int id,
    [Description("confirm (the confirming button, also OK of a notice) or cancel.")] string answer,
    CancellationToken cancellationToken = default) =>
    _client.Post("dialog/answer", cancellationToken, ("id", Text(id)), ("answer", answer));

  /// <summary>Opens the main menu.</summary>
  /// <param name="page">Page.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "menu_open", ReadOnly = false, Destructive = false), Description(
    "Opens the main menu of the running editor on one of its pages, for a screenshot of it or for the user. Not needed for anything " +
    "else: options, maps and quitting have their own tools, which are refused while the menu is open, like all other changes. So close " +
    "it with menu_close afterwards, also to go to another page. Refused while the menu or a dialog is open, or a machinima plays. " +
    "Answers with the same as ui_state.")]
  public Task<string> OpenMenu(
    [Description("Main (the menu's own buttons), Options or Maps.")] string page,
    CancellationToken cancellationToken = default) => _client.Post("menu/open", cancellationToken, ("page", page));

  /// <summary>Closes the main menu.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "menu_close", ReadOnly = false, Destructive = true), Description(
    "Closes the main menu of the running editor, with its Options or Maps panel. Options the user changed but did not apply yet " +
    "are dropped. Refused while a map is imported or exported, or a dialog is open. Answers with the same as ui_state.")]
  public Task<string> CloseMenu(CancellationToken cancellationToken = default) => _client.Post("menu/close", cancellationToken);

  /// <summary>Shows or closes an overlay.</summary>
  /// <param name="overlay">Overlay.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "show_overlay", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Shows one of the panels over the 3D view of the running editor instead of the open one, like the buttons of its toolbar, or " +
    "closes it. No tool needs a panel to be open; it is for the user, or for a screenshot. Refused while the menu or a dialog " +
    "is open, or a machinima plays. Answers with the same as ui_state.")]
  public Task<string> ShowOverlay(
    [Description("LevelGen (generation forms and status log), LevelInfo (statistics and graph of the level), Machinima (list of " +
                 "animations) or None.")] string overlay,
    CancellationToken cancellationToken = default) => _client.Post("show-overlay", cancellationToken, ("overlay", overlay));
}
