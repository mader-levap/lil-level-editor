using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for what the editor's 3D view shows.
/// </summary>
[McpServerToolType]
public sealed class ViewTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public ViewTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Tells what the view shows.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "view", ReadOnly = true), Description(
    "What the 3D view of the running editor shows: debug overlay and its parts (chunk borders, areas with labels, reservations, collision boxes " +
    "with surfaces and holders, points of interest), " +
    "the id of the level's theme catalog, the realizer that draws the level and the realizers to choose from (only those that can draw " +
    "levels of this catalog), screen-space ambient occlusion, whether near lamps get shadows first, whether the light of the sky comes in through windows only, and the scene lighting. 'height' is the chosen height, in cells, above which " +
    "the level is hidden, or 'all'. It is kept over levels that don't have it; 'heightInEffect' is what it means for this one, and with 'all' " +
    "nothing is hidden. 'heightRange' has the lowest and highest number possible for this level. 'wear' and 'corruption' are how damaged the " +
    "level is shown, 0 to 1. With 'wearFromLevel' they are the level's own and follow each new one: its wear (see summary), and corruption made from its degeneration. 'corruptionSet' is what corruption looks like, one of 'corruptionSets'; 'debugUv' is None, or Wear or Corruption while a test picture shows their place instead of both; 'wearUnevenness' is how much both differ from place to place, and 'wearScaleWalls' and 'wearScaleModels' are factors on the size of their patterns. 'problem' is there only when no level is shown " +
    "because the theme catalog picked in the forms can't be used; the level comes back when another one is picked with set_forms.")]
  public Task<string> View(CancellationToken cancellationToken = default) => _client.Get("view", cancellationToken);

  /// <summary>Changes what the view shows.</summary>
  /// <param name="debugOverlay">Debug overlay.</param>
  /// <param name="chunkBorders">Chunk borders in the overlay.</param>
  /// <param name="areas">Areas in the overlay.</param>
  /// <param name="reservations">Reservations in the overlay.</param>
  /// <param name="collisions">Collision boxes, surfaces and holders in the overlay.</param>
  /// <param name="pois">Points of interest in the overlay.</param>
  /// <param name="realizer">Realizer.</param>
  /// <param name="screenSpaceAo">Screen-space ambient occlusion.</param>
  /// <param name="lensFlare">Lens flare.</param>
  /// <param name="nearLampShadowsFirst">Shadows of near lamps first.</param>
  /// <param name="lightProfiles">Light profiles of lamps.</param>
  /// <param name="skyLightProbe">Light of the sky through windows only.</param>
  /// <param name="sceneLighting">Scene lighting.</param>
  /// <param name="height">Height above which the level is hidden.</param>
  /// <param name="wearFromLevel">Whether wear and corruption are the level's own.</param>
  /// <param name="wear">Natural ageing.</param>
  /// <param name="corruption">What should not be there.</param>
  /// <param name="corruptionSet">Look of corruption.</param>
  /// <param name="debugUv">Test picture.</param>
  /// <param name="wearUnevenness">Unevenness of the damage.</param>
  /// <param name="wearScaleWalls">Size of the patterns on walls.</param>
  /// <param name="wearScaleModels">Size of the patterns on models.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "set_view", ReadOnly = false, Destructive = false, Idempotent = true), Description(
    "Changes what the 3D view of the running editor shows, as its view toolbar and height slider do; they follow. The level itself " +
    "stays as it is. Give at least one value; what is omitted stays. One bad value refuses the whole request, and nothing changes. " +
    "Refused while the menu or a dialog is open, or a machinima plays. Answers with the same as view.")]
  public Task<string> SetView(
    [Description("Whether the debug overlay is shown.")] bool? debugOverlay = null,
    [Description("Whether the overlay has chunk borders. Seen only while the overlay is shown, like the other parts.")] bool? chunkBorders = null,
    [Description("Whether the overlay has the bounds of areas, with labels.")] bool? areas = null,
    [Description("Whether the overlay has reservations.")] bool? reservations = null,
    [Description("Whether the overlay has the boxes that count when things are placed in the level: a red outline around what is solid, a blue " +
                 "translucent box for space kept clear, such as in front of a toilet. Not what the game collides with. Also yellow rectangles where other things can be put: on surfaces (at the " +
                 "height where things stand, also in compartments), and around the point of each holder, always 16 cm wide.")] bool? collisions = null,
    [Description("Whether the overlay marks points of interest: so far the player spawn point, which is seen nowhere else.")] bool? pois = null,
    [Description("Name of the realizer that draws the level, one of 'realizers' in view. The level is drawn again. The choice " +
                 "is remembered for the level's theme catalog.")] string? realizer = null,
    [Description("Whether screen-space ambient occlusion darkens corners.")] bool? screenSpaceAo = null,
    [Description("Whether bright things such as lamps leave faint, blurry reflections across the image, as in the lens of a real camera. They can be " +
                 "mistaken for light on walls and furniture, so turn it off to judge light and shadows.")] bool? lensFlare = null,
    [Description("Whether the lamps nearest to the camera get shadows first, and those farther away coarser ones. Otherwise the limited room for " +
                 "shadows goes by the order of the lamps in the level. Lamps without room shine through walls. " +
                 "On after each start; the user has no checkbox for it.")] bool? nearLampShadowsFirst = null,
    [Description("Whether lamps shine as the light profiles in the level's theme catalog say, for example a pendant mostly through the open ends of its " +
                 "shade, and through the pictures of their lampshades, which show the pattern of the cloth on walls. Otherwise they are equally bright in all directions or in their cone, with the same light in total. " +
                 "On after each start; the user has no checkbox for it.")] bool? lightProfiles = null,
    [Description("Whether the light of the sky, and what is reflected of it, comes into rooms through windows and doors only. Otherwise it " +
                 "reaches everything, also rooms without windows. For Daylight and Bloodbox; Darkbox has no sky.")] bool? skyLightProbe = null,
    [Description("What surrounds the level: Daylight (sky and sun), Darkbox (a dark void, where only the level's own lights " +
                 "shine) or Bloodbox (like Darkbox, but a bloody red sky tints everything slightly red).")] string? sceneLighting = null,
    [Description("Hides everything of the level from this height up, for example to look into a room from above: a Z cell coordinate within " +
                 "'heightRange' in view, or 'all' to hide nothing. What starts below it is shown whole, such as a door. A room with its floor at 0 " +
                 "and 3 cells high loses its ceiling at 3, and at 2 the upper third of its walls as well. Hidden lamps give no light. The " +
                 "level itself, the camera and camera_views don't change. Same as the slider at the right edge.")] string? height = null,
    [Description("Whether the level is shown as damaged as it is by its own data, also each new one. Can't be true together with wear or corruption. With " +
                 "false the numbers stay as they are, for all levels.")] bool? wearFromLevel = null,
    [Description("How much natural ageing is shown, 0 (new) to 1: chips, cracks, grime. Only a way of looking at the level, whose own wear stays as it " +
                 "is. Turns wearFromLevel off. Shown by materials whose catalog entry names a way to wear out ('wear' in its params).")] float? wear = null,
    [Description("How much is shown of what should not be there, 0 (none) to 1, such as meat under the paint. Also turns wearFromLevel off. " +
                 "Nearly all materials can show it.")] float? corruption = null,
    [Description("What corruption looks like, one of 'corruptionSets' in view.")] string? corruptionSet = null,
    [Description("Shows a test picture instead of wear and corruption, to find seams: a grid with numbers that covers everything evenly, whatever the numbers for both and for " +
                 "unevenness are. Wear: it lies and repeats as the wear of each material does, on all that can wear out; on glass it is see-through. Corruption: as corruption " +
                 "does, on everything but glass. None: no test picture. Where its lines break, there is a seam; where the picture repeats, only its colors jump. Set it back to None afterwards.")]
    string? debugUv = null,
    [Description("How much wear and corruption differ from place to place, 0 (the same everywhere) to 1. On average there is as much damage.")]
    float? wearUnevenness = null,
    [Description("Factor on the size of the patterns of wear and corruption on walls, floors and the like, 0.5 to 4. Above 1 they repeat less often, but the damage gets larger and " +
                 "blurrier.")] float? wearScaleWalls = null,
    [Description("The same for models, 0.5 to 4.")] float? wearScaleModels = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-view", cancellationToken, ("debugOverlay", Text(debugOverlay)), ("chunkBorders", Text(chunkBorders)),
                 ("areas", Text(areas)), ("reservations", Text(reservations)), ("collisions", Text(collisions)), ("pois", Text(pois)),
                 ("realizer", realizer), ("screenSpaceAo", Text(screenSpaceAo)), ("lensFlare", Text(lensFlare)),
                 ("nearLampShadowsFirst", Text(nearLampShadowsFirst)), ("lightProfiles", Text(lightProfiles)),
                 ("skyLightProbe", Text(skyLightProbe)), ("sceneLighting", sceneLighting), ("height", height),
                 ("wearFromLevel", Text(wearFromLevel)), ("wear", Text(wear)), ("corruption", Text(corruption)), ("corruptionSet", corruptionSet), ("debugUv", debugUv),
                 ("wearUnevenness", Text(wearUnevenness)), ("wearScaleWalls", Text(wearScaleWalls)), ("wearScaleModels", Text(wearScaleModels)));
}
