using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;

/// <summary>
/// Projects world points to canvas pixels for <see cref="GumWorldLabels"/> (see <c>Docs/Stride/STRIDE-RENDERING.md</c>,
/// section 5). Engine-free.
/// </summary>
public static class WorldLabelProjection
{
  /// <summary>
  /// Projects a world point onto the canvas.
  /// </summary>
  /// <param name="world">World point.</param>
  /// <param name="viewProjection">Camera view matrix times projection matrix.</param>
  /// <param name="canvasWidth">Canvas width, pixels.</param>
  /// <param name="canvasHeight">Canvas height, pixels.</param>
  /// <param name="screen">Canvas position (origin top-left, Y down) when projectable; otherwise zero.</param>
  /// <returns>False when the point lies behind the camera (or on its plane).</returns>
  public static bool TryProject(Vector3 world, Matrix viewProjection, float canvasWidth, float canvasHeight, out Vector2 screen)
  {
    Vector4 clip = Vector3.Transform(world, viewProjection);
    if (clip.W <= 0.0f)
    {
      screen = Vector2.Zero;
      return false;
    }

    float x = (clip.X / clip.W * 0.5f + 0.5f) * canvasWidth;
    float y = (0.5f - clip.Y / clip.W * 0.5f) * canvasHeight;
    screen = new Vector2(x, y);
    return true;
  }
}
