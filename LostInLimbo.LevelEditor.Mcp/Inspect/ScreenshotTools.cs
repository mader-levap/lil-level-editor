using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using static LostInLimbo.LevelEditor.Mcp.Inspect.ToolRequests;

namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// MCP tool that shows the running editor.
/// </summary>
[McpServerToolType]
public sealed class ScreenshotTools
{
  /// <summary>Client of the editor endpoint.</summary>
  private readonly EditorInspectClient _client;

  /// <summary>
  /// Creates the tools.
  /// </summary>
  /// <param name="client">Client of the editor endpoint.</param>
  public ScreenshotTools(EditorInspectClient client)
  {
    _client = client;
  }

  /// <summary>Takes a picture.</summary>
  /// <param name="ui">Whether the UI is in it.</param>
  /// <param name="maxWidth">Largest width.</param>
  /// <param name="cancellationToken">Cancels the call.</param>
  /// <returns>Picture.</returns>
  [McpServerTool(Name = "screenshot", ReadOnly = true), Description(
    "Picture of what the running editor shows right now: the 3D view with the UI over it. Works while the window is behind " +
    "others, not while it is minimized (window_restore helps). After a change of the lighting the brightness needs a moment to adapt.")]
  public async Task<ContentBlock> Screenshot(
    [Description("Whether the UI is in the picture (default true). Without it the labels in the level are missing, too.")] bool? ui = null,
    [Description("Largest width in pixels, 100 to 7680 (default 1600). A wider picture is made smaller, a narrower one stays.")] int? maxWidth = null,
    CancellationToken cancellationToken = default)
  {
    (byte[] bytes, string mimeType) = await _client.GetImage("screenshot", cancellationToken, ("ui", Text(ui)), ("maxWidth", Text(maxWidth)))
      .ConfigureAwait(false);
    return ImageContentBlock.FromBytes(bytes, mimeType);
  }
}
