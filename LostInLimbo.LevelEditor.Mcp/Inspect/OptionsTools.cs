using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tools for the options of the editor's Options panel.
/// </summary>
[McpServerToolType]
public sealed class OptionsTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public OptionsTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Tells the options.</summary>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "options", ReadOnly = true), Description(
    "Options of the running editor (Controls and Graphics tabs of its Options panel): mouse sensitivity, window mode, resolution, " +
    "FPS cap, limit on defocus, VSync, UI scale. 'choices' lists the values set_options accepts.")]
  public Task<string> Options(CancellationToken cancellationToken = default) => _client.Get("options", cancellationToken);

  /// <summary>Changes options.</summary>
  /// <param name="mouseSensitivityX">Horizontal mouse sensitivity.</param>
  /// <param name="mouseSensitivityY">Vertical mouse sensitivity.</param>
  /// <param name="windowMode">Window mode.</param>
  /// <param name="resolution">Resolution.</param>
  /// <param name="fpsCap">FPS cap.</param>
  /// <param name="limitOnDefocus">Limit on defocus.</param>
  /// <param name="vSync">VSync.</param>
  /// <param name="uiScale">UI scale.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>JSON answer.</returns>
  [McpServerTool(Name = "set_options", ReadOnly = false, Destructive = true, Idempotent = true), Description(
    "Changes options of the running editor. They take effect at once and replace the user's saved settings, so change only what the " +
    "user asked for, or put it back afterwards. Give at least one value; what is omitted stays. Other values than 'choices' in " +
    "options lists are refused; one bad value refuses the whole request, and nothing changes. The editor's status log tells the user " +
    "what was changed. Refused while the menu or a dialog is open, or a machinima plays. Answers with the same as options.")]
  public Task<string> SetOptions(
    [Description("Multiplier of the horizontal mouse-look speed, 0.25 to 3 in steps of 0.05; 1 is normal.")] float? mouseSensitivityX = null,
    [Description("Multiplier of the vertical mouse-look speed, 0.25 to 3 in steps of 0.05; 1 is normal.")] float? mouseSensitivityY = null,
    [Description("Windowed or Borderless (covers the whole monitor).")] string? windowMode = null,
    [Description("Size of the window, for example 1920x1080. Only in windowed mode.")] string? resolution = null,
    [Description("Highest frame rate: 30, 60, 75, 90, 120, 144, 165, 240, or 0 for none.")] int? fpsCap = null,
    [Description("Whether the frame rate is kept low while another window has the focus.")] bool? limitOnDefocus = null,
    [Description("Whether each frame waits for the monitor.")] bool? vSync = null,
    [Description("Scale of the user interface in percent: 100, 125, 150, 175, or 0 to follow Windows.")] int? uiScale = null,
    CancellationToken cancellationToken = default) =>
    _client.Post("set-options", cancellationToken, ("mouseSensitivityX", Text(mouseSensitivityX)),
                 ("mouseSensitivityY", Text(mouseSensitivityY)), ("windowMode", windowMode), ("resolution", resolution),
                 ("fpsCap", Text(fpsCap)), ("limitOnDefocus", Text(limitOnDefocus)), ("vSync", Text(vSync)), ("uiScale", Text(uiScale)));
}
