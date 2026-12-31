using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for opening doors, windows and moving parts of furniture in the editor's 3D view.
/// </summary>
[McpServerToolType]
public sealed class LeafTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public LeafTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Lists what can be opened.</summary>
  /// <param name="opening">Door or window.</param>
  /// <param name="entity">Entity with moving parts.</param>
  /// <param name="offset">First leaf.</param>
  /// <param name="limit">Page size.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "leaves", ReadOnly = true), Description(
    "What can be opened in the running editor. Leaves of doors and casements of windows have 'opening', the id of the door or window as in " +
    "map_objects of the kind openings; one with two casements has the leaves 1 and 2. Moving parts of furniture, such as the sliding door of a " +
    "shower, have 'entity' instead, the id as in map_objects of the kind entities. 'openness' is how far open it is now, 0 (closed) to 1; " +
    "'target' is where it is moving to; 1 is an angle ('openAngle', degrees), a way ('slide', meters) or both. " +
    "Fixed windows aren't listed, nor is what the height limit hides.")]
  public Task<string> Leaves(
    [Description("Id of a door or window; only its leaves are listed.")] int? opening = null,
    [Description("Id of an entity; only its moving parts are listed. Not together with 'opening'.")] int? entity = null,
    [Description("Leaves to skip (default 0).")] int? offset = null,
    [Description("Page size (default 100, max 1000).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("leaves", cancellationToken, ("opening", Text(opening)), ("entity", Text(entity)), ("offset", Text(offset)), ("limit", Text(limit)));

  /// <summary>Opens or closes.</summary>
  /// <param name="open">How far.</param>
  /// <param name="opening">Door or window.</param>
  /// <param name="entity">Entity with moving parts.</param>
  /// <param name="leaf">Number of the leaf.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "set_leaves", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Opens or closes doors, windows and moving parts of furniture in the 3D view of the running editor, as the user does with the key F. Only a way of looking at the level: " +
    "its data stays as it is, also locks don't matter, and what is drawn anew is closed again. They take 'seconds' to get there; wait that long " +
    "before a screenshot. The light of the sky is that of closed doors. Refused while the menu or a dialog is open, or a machinima plays. " +
    "Answers with the number of leaves that were told to move.")]
  public Task<string> SetLeaves(
    [Description("How far open: 0 closes, 1 opens fully.")] float open,
    [Description("Id of a door or window, see leaves. Without it and 'entity', all leaves that are shown, of doors, windows and furniture.")] int? opening = null,
    [Description("Id of an entity with moving parts, see leaves. Not together with 'opening'.")] int? entity = null,
    [Description("Number of one leaf of that door, window or entity. Without it, all of them.")] int? leaf = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-leaves", cancellationToken, ("open", Text(open)), ("opening", Text(opening)), ("entity", Text(entity)), ("leaf", Text(leaf)));
}
