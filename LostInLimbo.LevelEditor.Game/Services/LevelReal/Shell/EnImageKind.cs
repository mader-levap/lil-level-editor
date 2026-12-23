namespace LostInLimbo.LevelEditor.Services.LevelReal.Shell;

/// <summary>
/// What the pixels of an image stand for. It decides how they are averaged and how the graphics card reads them.
/// </summary>
public enum EnImageKind
{
  /// <summary>Colours, stored as sRGB.</summary>
  Color,

  /// <summary>Plain numbers.</summary>
  Data,

  /// <summary>Unit vectors, each component stored as 0 to 255 for −1 to 1.</summary>
  Normal,
}
