using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the editor's status log.
/// </summary>
[McpServerToolType]
public sealed class StatusLogTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public StatusLogTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Reads the log.</summary>
  /// <param name="offset">First line.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "status_log", ReadOnly = true), Description(
    "Status log the user sees in the level generation overlay of the running editor: runs and their outcome, errors, imports, exports, " +
    "and what tools asked for (severity Tool). Newest line first, unlike in the answers of generation commands. The editor " +
    "keeps the last 200 lines.")]
  public Task<string> Read(
    [Description("Lines to skip, counted from the newest (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("status-log", cancellationToken, ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Clears the log.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "status_log_clear", ReadOnly = false, Destructive = true), Description(
    "Clears the status log of the running editor, like the Clear button next to it. The lines are gone for the user too; one line " +
    "that says a tool did it is left. Answers with the number of lines removed. Refused while the menu or a dialog is open, or a " +
    "machinima plays.")]
  public Task<string> Clear(CancellationToken cancellationToken = default) => _client.Post("status-log/clear", cancellationToken);
}
