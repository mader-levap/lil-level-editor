namespace LostInLimbo.LevelEditor.Mcp.Inspect;

/// <summary>
/// What an AI assistant should know before it uses any of the tools. What only one tool does belongs in its description.
/// </summary>
public static class ServerGuide
{
  /// <summary>Text sent to the client when it connects.</summary>
  public const string Text =
    "Inspects and operates a running Lost in Limbo level editor (Debug build). Start with status. " +
    "The editor belongs to the user, who sees every change: look freely, but change only what the task needs. " +
    "Tools that change something are refused while the main menu or a dialog is open (ui_state tells; dialog_answer and menu_close " +
    "are the way out) or a machinima plays (machinima_stop). " +
    "To look at a single object, ask camera_views for a free view of it, then set_camera and screenshot. " +
    "Lists are paged with offset and limit; total tells how many there are. " +
    "Assets and materials are named by key; catalog_entry tells what a key stands for ('assets/<key>', 'materials/<key>'). " +
    "Map data has Z up and cells of 1 m: points are [x, y, z], boxes min and size. Machinima files use the coordinates of Stride, Y up: " +
    "map (x, y, z) is Stride (x, z, -y). A cell owns its -X, -Y and -Z faces.";
}
