using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the editor's machinima animations (scripted camera clips).
/// </summary>
[McpServerToolType]
public sealed class MachinimaTools
{
  /// <summary>End of the description of every tool that is refused while something is open or a machinima plays.</summary>
  private const string AnswerNote =
    " Refused while the menu or a dialog is open, or a machinima plays. Answers with the same as machinima.";

  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public MachinimaTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Lists the animations.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "machinima", ReadOnly = true), Description(
    "Machinima animations (scripted camera clips, JSON files) of the running editor as of its last look into the folder: name, " +
    "description, length, loop, or why a file is unusable. Also the folder, the selected animation (the one that plays) and " +
    "whether one is playing. Works at any time.")]
  public Task<string> List(CancellationToken cancellationToken = default) => _client.Get("machinima", cancellationToken);

  /// <summary>Reads the folder again.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "machinima_refresh", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Reads the machinima folder again, for files added or changed since; the selection stays if its file is still there. Needed " +
    "before a changed file plays in its new form." + AnswerNote)]
  public Task<string> Refresh(CancellationToken cancellationToken = default) => _client.Post("machinima/refresh", cancellationToken);

  /// <summary>Selects an animation.</summary>
  /// <param name="file">File name.</param>
  /// <param name="deselect">Whether to select none.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "machinima_select", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Selects the machinima animation that machinima_play, and the F12 key of the user, play. The editor remembers it. Give either " +
    "file or deselect." + AnswerNote)]
  public Task<string> Select(
    [Description("File name from machinima, for example room-fly-in.json.")] string? file = null,
    [Description("true to select none.")] bool? deselect = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("machinima/select", cancellationToken, ("file", file), ("deselect", Text(deselect)));

  /// <summary>Plays the selected animation.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "machinima_play", ReadOnly = false, Destructive = false), Description(
    "Plays the selected machinima animation in the running editor, like F12. Answers once it began. Meanwhile the UI is hidden and " +
    "every other change is refused; screenshot works, and shows the clip. It ends by itself, but a looping one (loop) only with " +
    "machinima_stop: do not leave it running." + AnswerNote)]
  public Task<string> Play(CancellationToken cancellationToken = default) => _client.Post("machinima/play", cancellationToken);

  /// <summary>Stops playback.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "machinima_stop", ReadOnly = false, Destructive = false), Description(
    "Stops the playing machinima, also one the user started. The UI is back, and what it moved, usually the camera, is where it was " +
    "before. Fails with 409 when none plays. Answers with the same as machinima.")]
  public Task<string> Stop(CancellationToken cancellationToken = default) => _client.Post("machinima/stop", cancellationToken);

  /// <summary>Deletes an animation file.</summary>
  /// <param name="file">File name.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "machinima_delete", ReadOnly = false, Destructive = true), Description(
    "Deletes a machinima animation file from the disk. It is gone for good, not in the recycle bin, and the editor does not ask the " +
    "user: use it only when the user wants this very file deleted. The editor's status log tells the user." + AnswerNote)]
  public Task<string> Delete(
    [Description("File name from machinima, for example room-fly-in.json.")] string file,
    CancellationToken cancellationToken = default) =>
    _client.Post("machinima/delete", cancellationToken, ("file", file));
}
