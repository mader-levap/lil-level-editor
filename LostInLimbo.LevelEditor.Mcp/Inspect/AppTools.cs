using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the editor as an application: what runs, which map files there are, restoring its window, quitting.
/// </summary>
[McpServerToolType]
public sealed class AppTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public AppTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Describes the application.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "app_info", ReadOnly = true), Description(
    "The running editor itself: name, version, build, frames per second and milliseconds per frame (measured once a second), size " +
    "of the drawn area in pixels, whether the window is minimized or has the focus, and the UI scale in effect in percent. " +
    "Without the focus the frame rate may be kept low (limitOnDefocus in options), and a cap or VSync may limit it too, so a low " +
    "one does not have to mean a slow level.")]
  public Task<string> Info(CancellationToken cancellationToken = default) => _client.Get("app-info", cancellationToken);

  /// <summary>Lists a folder.</summary>
  /// <param name="folder">Folder.</param>
  /// <param name="offset">Entries to skip.</param>
  /// <param name="limit">Most entries to return.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "map_files", ReadOnly = true), Description(
    "Subfolders and map files (.lilmap) of a folder on the user's computer, folders first, with full paths as import_world takes " +
    "them, and the folder above. Other files are not listed. Without a folder: the editor's own map folder, also the place for " +
    "a map to export when the user named none. A folder that is missing or cannot be read is refused; no other is listed instead. " +
    "lastImported is the map imported last, by the user or a tool, in whatever folder: the editor loads it at its next start. Absent when there is none.")]
  public Task<string> MapFiles(
    [Description("Absolute path of the folder; omit for the editor's map folder.")] string? folder = null,
    [Description("Entries to skip.")] int? offset = null,
    [Description("Most entries to return (default 100, up to 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("map-files", cancellationToken, ("folder", folder), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Restores the window.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "window_restore", ReadOnly = false, Destructive = false), Description(
    "Restores the minimized window of the running editor, for example because screenshot needs it. It does not get the focus, but may " +
    "cover other windows of the user. Always possible; fails with 409 when the window is not minimized (see app_info). Answers with the same as " +
    "app_info.")]
  public Task<string> RestoreWindow(CancellationToken cancellationToken = default) => _client.Post("window/restore", cancellationToken);

  /// <summary>Quits.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "editor_quit", ReadOnly = false, Destructive = true), Description(
    "Closes the running editor, like Quit in its menu: at once, without a question. Settings are saved, but the level on screen " +
    "is lost unless it was exported. No tool can start the editor again, so use this only when the user wants it closed. Refused " +
    "while the menu or a dialog is open, or a machinima plays.")]
  public Task<string> Quit(CancellationToken cancellationToken = default) => _client.Post("editor/quit", cancellationToken);
}
