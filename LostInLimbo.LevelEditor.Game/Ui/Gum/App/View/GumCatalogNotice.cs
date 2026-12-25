using System;
using System.Collections.Generic;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelGen.Data;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Notice in the middle of the 3D view, exactly while the picked theme catalog can't be used and so no level is shown. Not modal: the
/// rest of the editor works on. Build it before the overlays, which then cover it.
/// </summary>
public sealed class GumCatalogNotice
{
  /// <summary>Width of the text, pixels.</summary>
  private const float TextWidth = 560;

  /// <summary>Space between the border and the text, pixels.</summary>
  private const float PanelPadding = 16;

  /// <summary>Corner radius of the panel, pixels.</summary>
  private const float PanelCornerRadius = 8;

  /// <summary>Space between title and text, pixels.</summary>
  private const float ItemSpacing = 12;

  /// <summary>Tells the picked catalog and its problems.</summary>
  private readonly ILevelGenService _levelGen;

  /// <summary>Panel with the text; null until built. Hidden on its own: machinima playback hides and shows its parent.</summary>
  private ContainerRuntime? _panel;

  /// <summary>Title; null until built.</summary>
  private Label? _title;

  /// <summary>Text; null until built.</summary>
  private Label? _text;

  /// <summary>What the text was made from; null before the first time.</summary>
  private (ThemeCatalogSource Catalog, bool IsPaused)? _shown;

  /// <summary>
  /// Creates the notice. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelGen">Tells the picked catalog and its problems.</param>
  /// <exception cref="ArgumentNullException"><paramref name="levelGen"/> is null.</exception>
  public GumCatalogNotice(ILevelGenService levelGen)
  {
    _levelGen = levelGen ?? throw new ArgumentNullException(nameof(levelGen));
  }

  /// <summary>
  /// Builds the hidden notice and adds it to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">Already built.</exception>
  public void Build()
  {
    if (_panel != null) throw new InvalidOperationException("The catalog notice was already built.");

    // Without events, so that only the panel itself keeps the pointer from the camera.
    var root = new ContainerRuntime { HasEvents = false };
    root.Dock(Dock.Fill);

    ContainerRuntime panel = GumUiFactory.CreateRoundedPanel(PanelCornerRadius);
    panel.Anchor(Anchor.Center);
    panel.Width = PanelPadding; // right padding added to the children's extent
    panel.WidthUnits = DimensionUnitType.RelativeToChildren;
    panel.Height = PanelPadding; // bottom padding added to the children's extent
    panel.HeightUnits = DimensionUnitType.RelativeToChildren;
    panel.Visible = false;

    var stack = new StackPanel { Orientation = Orientation.Vertical, X = PanelPadding, Y = PanelPadding, Spacing = ItemSpacing };
    _title = GumUiFactory.CreateSectionLabel(string.Empty);
    GumUiFactory.ApplyTextColor(_title, EditorTheme.Palette.Warning);
    stack.AddChild(_title);
    _text = GumUiFactory.CreateWrappedLabel(string.Empty, EditorTheme.Palette.TextPrimary, TextWidth);
    stack.AddChild(_text);

    panel.AddChild(stack);
    root.AddChild(panel);
    root.AddToRoot();
    _panel = panel;
  }

  /// <summary>
  /// Shows or hides the notice. Call every frame; cheap while nothing changes.
  /// </summary>
  public void Update()
  {
    if (_panel == null) return;

    IReadOnlyList<string> problems = _levelGen.CatalogProblems;
    bool visible = problems.Count > 0;
    if (visible) ShowText(problems);
    if (_panel.Visible != visible) _panel.Visible = visible;
  }

  /// <summary>
  /// Writes the text when it is another one than before.
  /// </summary>
  /// <param name="problems">Problems of the picked catalog; they never change for a catalog.</param>
  private void ShowText(IReadOnlyList<string> problems)
  {
    ThemeCatalogSource catalog = _levelGen.Catalogs.Selected;
    bool isPaused = _levelGen.Status().Result == EnGenResult.Paused;
    if (_shown == (catalog, isPaused) || _title == null || _text == null) return;
    _shown = (catalog, isPaused);
    _title.Text = CatalogNoticeText.Title(catalog.Name);
    _text.Text = CatalogNoticeText.Describe(CatalogFiles.ContentFolderOf(catalog), problems, _levelGen.Catalogs.Sources.Count > 1, isPaused);
  }
}
