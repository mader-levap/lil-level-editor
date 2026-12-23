using LostInLimbo.LevelEditor.Services.SystemInfo.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.Log;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using SkiaSharp;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.Theme;

/// <summary>
/// Headless tests for <see cref="EditorPalette"/> and the pure parts of <see cref="EditorTheme"/>.
/// </summary>
public sealed class EditorPaletteTests
{
  /// <summary>
  /// Verifies that text colors of the default palette are fully opaque (readable over 3D).
  /// </summary>
  [Fact]
  public void Default_TextColors_AreOpaque()
  {
    // Arrange: Default palette.
    EditorPalette palette = EditorPalette.Default;

    // Assert: Text and icon colors have full alpha.
    Assert.Equal(byte.MaxValue, palette.TextPrimary.Alpha);
    Assert.Equal(byte.MaxValue, palette.TextMuted.Alpha);
    Assert.Equal(byte.MaxValue, palette.IconDefault.Alpha);
  }

  /// <summary>
  /// Verifies that the separator color is half-translucent: visible, but see-through.
  /// </summary>
  [Fact]
  public void Default_Separator_IsHalfTranslucent()
  {
    // Arrange: Default palette.
    EditorPalette palette = EditorPalette.Default;

    // Assert: Alpha strictly between transparent and opaque.
    Assert.InRange(palette.Separator.Alpha, byte.MinValue + 1, byte.MaxValue - 1);
  }

  /// <summary>
  /// Verifies that each log severity maps to its semantic palette color.
  /// </summary>
  [Fact]
  public void ForSeverity_EachSeverity_ReturnsSemanticColor()
  {
    // Arrange: Default palette.
    EditorPalette palette = EditorPalette.Default;

    // Act + Assert: All severities use semantic colors.
    Assert.Equal(palette.LogDebug, palette.ForSeverity(EnStatusSeverity.Debug));
    Assert.Equal(palette.LogInfo, palette.ForSeverity(EnStatusSeverity.Info));
    Assert.Equal(palette.LogSuccess, palette.ForSeverity(EnStatusSeverity.Success));
    Assert.Equal(palette.LogTool, palette.ForSeverity(EnStatusSeverity.Tool));
    Assert.Equal(palette.LogWarning, palette.ForSeverity(EnStatusSeverity.Warning));
    Assert.Equal(palette.LogError, palette.ForSeverity(EnStatusSeverity.Error));
  }

  /// <summary>
  /// Verifies that all log severities are visually distinct.
  /// </summary>
  [Fact]
  public void ForSeverity_AllSeverities_AreDistinct()
  {
    // Act: Collect the color of every severity.
    UiRgba[] colors = Enum.GetValues<EnStatusSeverity>().Select(EditorPalette.Default.ForSeverity).ToArray();

    // Assert: No two severities share a color.
    Assert.Equal(colors.Length, colors.Distinct().Count());
  }

  /// <summary>
  /// Verifies the app bar color of each known build type.
  /// </summary>
  [Fact]
  public void ForBuildType_KnownTypes_ReturnExpectedColors()
  {
    // Arrange: Default palette.
    EditorPalette palette = EditorPalette.Default;

    // Act + Assert: Each build type has its own highlight.
    Assert.Equal(palette.BuildDev, palette.ForBuildType(EnBuildType.Development));
    Assert.Equal(palette.BuildDebug, palette.ForBuildType(EnBuildType.Debug));
    Assert.Equal(palette.BuildRelease, palette.ForBuildType(EnBuildType.Release));
  }

  /// <summary>
  /// Verifies that an unrecognized build type gets the color of unknown builds.
  /// </summary>
  [Fact]
  public void ForBuildType_UnknownValue_ReturnsBuildUnknown()
  {
    // Arrange: A value outside the enum.
    var unknown = (EnBuildType)int.MaxValue;

    // Act: Get its color.
    UiRgba color = EditorPalette.Default.ForBuildType(unknown);

    // Assert: Color of unknown builds.
    Assert.Equal(EditorPalette.Default.BuildUnknown, color);
  }

  /// <summary>
  /// Verifies the engine-neutral to Skia color conversion keeps all channels.
  /// </summary>
  [Fact]
  public void ToSkColor_KeepsAllChannels()
  {
    // Arrange: A color with distinct channel values.
    var color = new UiRgba(1, 2, 3, 4);

    // Act: Convert.
    SKColor converted = EditorTheme.ToSkColor(color);

    // Assert: Same channels.
    Assert.Equal(new SKColor(1, 2, 3, 4), converted);
  }

  /// <summary>
  /// Verifies that the solid panel background (main menu) is opaque and the same color as the usual panel background.
  /// </summary>
  [Fact]
  public void Default_PanelBackgroundSolid_IsOpaquePanelColor()
  {
    // Arrange: Default palette.
    EditorPalette palette = EditorPalette.Default;

    // Act: Read both panel backgrounds.
    UiRgba solid = palette.PanelBackgroundSolid;
    UiRgba translucent = palette.PanelBackground;

    // Assert: Fully opaque, same RGB.
    Assert.Equal(byte.MaxValue, solid.Alpha);
    Assert.Equal((translucent.Red, translucent.Green, translucent.Blue), (solid.Red, solid.Green, solid.Blue));
  }

  /// <summary>
  /// Verifies that the modal backdrop is translucent, so the UI behind the main menu stays visible but dimmed.
  /// </summary>
  [Fact]
  public void Default_ModalBackdrop_IsTranslucent()
  {
    // Act: Read the backdrop color.
    UiRgba backdrop = EditorPalette.Default.ModalBackdrop;

    // Assert: Neither invisible nor opaque.
    Assert.InRange(backdrop.Alpha, byte.MinValue + 1, byte.MaxValue - 1);
  }

  /// <summary>
  /// No other color of the palette is the one of tool commands.
  /// </summary>
  [Fact]
  public void LogTool_UsedByNothingElse()
  {
    // Arrange
    EditorPalette palette = EditorPalette.Default;

    // Act: All palette colors with the same value.
    IEnumerable<string> same = typeof(EditorPalette).GetProperties()
      .Where(property => property.PropertyType == typeof(UiRgba) && palette.LogTool.Equals(property.GetValue(palette)))
      .Select(property => property.Name);

    // Assert: Only the color of tool commands itself.
    Assert.Equal([nameof(EditorPalette.LogTool)], same);
  }
}
