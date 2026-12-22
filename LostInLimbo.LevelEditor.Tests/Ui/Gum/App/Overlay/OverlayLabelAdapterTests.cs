using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Ui.Gum.App.Overlay;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Components.WorldLabels;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Tests.Ui.Gum.App.Overlay;

/// <summary>
/// Headless tests for <see cref="OverlayLabelAdapter"/>.
/// </summary>
public sealed class OverlayLabelAdapterTests
{
  /// <summary>
  /// Anchors, row texts, row order and colours are carried over unchanged.
  /// </summary>
  [Fact]
  public void ToWorldLabels_CarriesAnchorRowsAndColours()
  {
    // Arrange: One label with two rows.
    var anchor = new Vector3(1, 2, 3);
    var overlay = new OverlayLabel(anchor,
    [
      new OverlayLabelRow("s.outside", new Color(0, 220, 255)),
      new OverlayLabelRow("s.outside.rest", new Color(255, 230, 0, 128)),
    ]);

    // Act: Convert.
    WorldLabel label = Assert.Single(OverlayLabelAdapter.ToWorldLabels([overlay]));

    // Assert: Same anchor, rows in order, colours as UI colours.
    Assert.Equal(anchor, label.Anchor);
    Assert.Equal(["s.outside", "s.outside.rest"], label.Rows.Select(row => row.Text));
    Assert.Equal(new UiRgba(0, 220, 255), label.Rows[0].Color);
    Assert.Equal(new UiRgba(255, 230, 0, 128), label.Rows[1].Color);
  }
}
