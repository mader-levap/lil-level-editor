using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools that move the editor's main camera.
/// </summary>
[McpServerToolType]
public sealed class CameraTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public CameraTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Puts the camera somewhere.</summary>
  /// <param name="position">Position.</param>
  /// <param name="lookAt">Point to look at.</param>
  /// <param name="yaw">Yaw.</param>
  /// <param name="pitch">Pitch.</param>
  /// <param name="coordinates">Coordinates.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "set_camera", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Moves the main camera of the running editor, for example to look at a room before taking a screenshot. Give a position, a " +
    "direction (yaw and pitch, or a point to look at), or both; what is omitted stays. The camera goes through walls and always " +
    "stands upright. The view the user had is gone: read it with camera first if it should come back. Refused while the menu or a " +
    "dialog is open, or a machinima plays. Answers with the same as camera.")]
  public Task<string> SetCamera(
    [Description("Position as 'x,y,z' in metres. The eyes of someone standing on a floor are about 1.7 above it.")] string? position = null,
    [Description("Point to look at as 'x,y,z'. Not together with yaw or pitch.")] string? lookAt = null,
    [Description("Degrees, -360 to 360: 0 looks along +Y of the map, 90 along -X, 180 along -Y, 270 along +X.")] float? yaw = null,
    [Description("Degrees, -90 (straight down) to 90 (straight up); 0 is level.")] float? pitch = null,
    [Description("Coordinates of position and lookAt: level (default; as in the map, Z is up, a cell is 1 m) or stride (as in " +
                 "machinima files, Y is up).")] string? coordinates = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-camera", cancellationToken, ("position", position), ("lookAt", lookAt), ("yaw", Text(yaw)), ("pitch", Text(pitch)),
                 ("coordinates", coordinates));

  /// <summary>Shows something as a whole.</summary>
  /// <param name="kind">Kind of a map object.</param>
  /// <param name="id">Id of the map object.</param>
  /// <param name="box">Box of cells.</param>
  /// <param name="yaw">Yaw.</param>
  /// <param name="pitch">Pitch.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "camera_frame", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Moves the main camera of the running editor so that it shows something as a whole: a map object (kind and id), a box of cells, or " +
    "without these the whole level. Looks diagonally from above unless yaw or pitch is given. It looks from outside, so walls and " +
    "ceilings may hide the inside of a room; use set_camera to stand in it. The view the user had is gone: read it with camera first " +
    "if it should come back. Refused while the menu or a dialog is open, or a machinima plays. Answers with the same as camera.")]
  public Task<string> Frame(
    [Description("Kind of the map object: spaces, areas, openings, features, passages, portals, entities, objectLinks or pieces.")] string? kind = null,
    [Description("Id of the map object, as in map_object.")] int? id = null,
    [Description("Box as 'x,y,z,sizeX,sizeY,sizeZ' in cells. Not together with kind and id.")] string? box = null,
    [Description("Direction to look in, degrees, -360 to 360 (default 45): 0 looks along +Y of the map, 90 along -X.")] float? yaw = null,
    [Description("Degrees, -90 (straight down) to 90 (straight up); default -35.")] float? pitch = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("camera/frame", cancellationToken, ("kind", kind), ("id", Text(id)), ("box", box), ("yaw", Text(yaw)), ("pitch", Text(pitch)));
}
