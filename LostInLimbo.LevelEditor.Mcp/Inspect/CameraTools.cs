using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools that move the editor's main camera, and find places to put it.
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
    [Description("Position as 'x,y,z' in meters. The eyes of someone standing on a floor are about 1.7 above it.")] string? position = null,
    [Description("Point to look at as 'x,y,z'. Not together with yaw or pitch.")] string? lookAt = null,
    [Description("Degrees, -360 to 360: 0 looks along +Y of the map, 90 along -X, 180 along -Y, 270 along +X.")] float? yaw = null,
    [Description("Degrees, -90 (straight down) to 90 (straight up); 0 is level.")] float? pitch = null,
    [Description("Coordinates of position and lookAt: level (default; as in the map, Z is up, a cell is 1 m) or stride (as in " +
                 "machinima files, Y is up).")] string? coordinates = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-camera", cancellationToken, ("position", position), ("lookAt", lookAt), ("yaw", Text(yaw)), ("pitch", Text(pitch)),
                 ("coordinates", coordinates));

  /// <summary>Tells from where an object can be seen.</summary>
  /// <param name="kind">Kind of the map object.</param>
  /// <param name="id">Id of the map object.</param>
  /// <param name="limit">Largest number of views.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "camera_views", ReadOnly = true), Description(
    "Tells from where a map object can be seen without walls or furniture in between: camera poses from different directions, best " +
    "first. Doesn't move the camera: give position, yaw and pitch of a view to set_camera, then take a screenshot. side is the side of " +
    "the object that is seen (Front, Back, Left and Right are its own; Above, Below); ladders, ropes and trapdoors have none. visible is " +
    "the share, 0 to 1, of the sides toward the camera that is in the picture and not hidden; hiddenBy names what hides the rest. " +
    "pictureHeight is the object's height as a share of the picture's. Without any view, views is empty and hiddenBy tells what is in " +
    "the way. Furniture hides as much as its whole box, so what stands under a table counts as hidden. Darkness and the UI are not " +
    "considered; take the screenshot with ui=false when the UI covers the object.")]
  public Task<string> Views(
    [Description("Kind of the map object: entities, openings (doors, windows and so on) or features (stairs, ladders and so on).")] string kind,
    [Description("Id of the map object, as in map_object.")] int id,
    [Description("Largest number of views, 1 to 8 (default 3).")] int? limit = null,
    CancellationToken cancellationToken = default) =>
    _client.Get("camera/views", cancellationToken, ("kind", kind), ("id", Text(id)), ("limit", Text(limit)));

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
    "ceilings may hide the inside of a room; use camera_views to see a single object there, or set_camera to stand in it. The view the " +
    "user had is gone: read it with camera first if it should come back. Refused while the menu or a dialog is open, or a machinima plays. Answers with the same as camera.")]
  public Task<string> Frame(
    [Description("Kind of the map object: spaces, areas, openings, features, passages, portals, entities, objectLinks or pieces.")] string? kind = null,
    [Description("Id of the map object, as in map_object.")] int? id = null,
    [Description("Box as 'x,y,z,sizeX,sizeY,sizeZ' in cells. Not together with kind and id.")] string? box = null,
    [Description("Direction to look in, degrees, -360 to 360 (default 45): 0 looks along +Y of the map, 90 along -X.")] float? yaw = null,
    [Description("Degrees, -90 (straight down) to 90 (straight up); default -35.")] float? pitch = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("camera/frame", cancellationToken, ("kind", kind), ("id", Text(id)), ("box", box), ("yaw", Text(yaw)), ("pitch", Text(pitch)));
}
