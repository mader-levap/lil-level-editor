using System;
using System.IO;
using Gum.Converters;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.Controls.Primitives;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using Stride.Core.Diagnostics;

namespace LostInLimbo.LevelEditor.Ui.Gum.Common;

/// <summary>
/// Shared factory helpers for code-only Gum UI.
/// </summary>
/// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
public static class GumUiFactory
{
  /// <summary>Logger for this class.</summary>
  private static readonly Logger Log = GlobalLogger.GetLogger(nameof(GumUiFactory));

  /// <summary>Rows a combo box dropdown shows at most before it scrolls.</summary>
  public const int DropDownMaxVisibleRows = 8;

  /// <summary>Width and height of icon buttons, in pixels.</summary>
  public const float IconButtonSize = 48;

  /// <summary>Width and height of the icon drawn inside an icon button, in pixels.</summary>
  public const float IconSize = 36;

  /// <summary>Default horizontal margin between a panel edge and its text, in pixels.</summary>
  public const float TextMargin = 5;

  /// <summary>Title font size relative to the default font size.</summary>
  public const float TitleFontSizeFactor = 1.25f;

  /// <summary>Subtitle font size relative to the default font size.</summary>
  public const float SubtitleFontSizeFactor = 1.1f;

  /// <summary>Length of each faded end of a separator, in percent of the separator's length.</summary>
  public const float SeparatorFadePercent = 20f;

  /// <summary>Separator alpha at its very tips, relative to its color's alpha (faded ends only).</summary>
  public const float SeparatorTipAlphaFactor = 0.2f;

  /// <summary>Usual thickness of separator lines, in pixels.</summary>
  public const float SeparatorThickness = 1f;

  /// <summary>Whole parent, in percent.</summary>
  private const float FullPercent = 100f;

  /// <summary>
  /// Creates a container with a translucent background that fills it.
  /// </summary>
  /// <returns>Container; size and position are set by the caller.</returns>
  /// <remarks>
  /// <c>HasEvents</c> is enabled so the Gum cursor reports the panel in <c>VisualOver</c>;
  /// that is what makes <see cref="GumFocus.IsPointerOverUi"/> block camera right-look over
  /// otherwise non-interactive panels.
  /// </remarks>
  public static ContainerRuntime CreatePanel()
  {
    var panel = new ContainerRuntime
    {
      HasEvents = true,
    };

    var background = new RectangleRuntime();
    background.Dock(Dock.Fill);
    ApplyColor(background, EditorTheme.Palette.PanelBackground);
    panel.AddChild(background);

    return panel;
  }

  /// <summary>
  /// Creates a panel like <see cref="CreatePanel"/>, but with rounded corners: a container with a rounded
  /// background filled with the theme's panel color.
  /// </summary>
  /// <param name="cornerRadius">Radius of each corner, pixels; 0 gives sharp corners.</param>
  /// <param name="solid">
  /// <see langword="true"/> for an opaque background (<see cref="EditorPalette.PanelBackgroundSolid"/>);
  /// <see langword="false"/> for the usual translucent one.
  /// </param>
  /// <returns>Panel container; add children and size it as usual.</returns>
  public static ContainerRuntime CreateRoundedPanel(float cornerRadius, bool solid = false)
  {
    var panel = new ContainerRuntime
    {
      HasEvents = true,
    };

    var background = new RectangleRuntime { CornerRadius = cornerRadius };
    background.Dock(Dock.Fill);
    ApplyColor(background, solid ? EditorTheme.Palette.PanelBackgroundSolid : EditorTheme.Palette.PanelBackground);
    panel.AddChild(background);

    return panel;
  }

  /// <summary>
  /// Creates a square push button showing an icon.
  /// </summary>
  /// <param name="iconFile">Icon file name from <see cref="GumIcons"/>.</param>
  /// <param name="toolTip">Tooltip text; also shown as the button text if the icon is missing.</param>
  /// <param name="scale">Size of the button and its icon relative to the normal size; must be positive.</param>
  /// <returns>Button.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not positive.</exception>
  public static Button CreateIconButton(string iconFile, string toolTip, float scale = 1f)
  {
    var button = new Button();
    SetUpIconButton(button, iconFile, toolTip, scale);
    return button;
  }

  /// <summary>
  /// Creates a square toggle button showing an icon. Gum's checked state marks it as selected.
  /// </summary>
  /// <param name="iconFile">Icon file name from <see cref="GumIcons"/>.</param>
  /// <param name="toolTip">Tooltip text; also shown as the button text if the icon is missing.</param>
  /// <param name="scale">Size of the button and its icon relative to the normal size; must be positive.</param>
  /// <returns>Toggle button.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not positive.</exception>
  public static ToggleButton CreateIconToggleButton(string iconFile, string toolTip, float scale = 1f)
  {
    var button = new ToggleButton();
    SetUpIconButton(button, iconFile, toolTip, scale);
    return button;
  }

  /// <summary>
  /// Creates a narrow push button showing an icon: as tall as an icon button of the same scale, but only as wide as
  /// its icon plus padding on the left and right (for example the arrow half of a split button).
  /// </summary>
  /// <param name="iconFile">Icon file name from <see cref="GumIcons"/>.</param>
  /// <param name="toolTip">Tooltip text; also shown as the button text if the icon is missing.</param>
  /// <param name="iconWidth">Width and height of the icon at normal size, in pixels; must be positive (capped at <see cref="IconSize"/>).</param>
  /// <param name="horizontalPadding">Space left and right of the icon at normal size, in pixels; must not be negative.</param>
  /// <param name="scale">Size of the button and its icon relative to the normal size; must be positive.</param>
  /// <returns>Button.</returns>
  /// <exception cref="ArgumentOutOfRangeException">An argument is out of range.</exception>
  public static Button CreateNarrowIconButton(string iconFile, string toolTip, float iconWidth, float horizontalPadding, float scale = 1f)
  {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(iconWidth);
    ArgumentOutOfRangeException.ThrowIfNegative(horizontalPadding);
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
    var button = new Button();
    float iconSize = MathF.Min(IconSize, iconWidth) * scale;
    float buttonWidth = iconSize + 2 * horizontalPadding * scale;
    SetUpIconButton(button, iconFile, toolTip, buttonWidth, IconButtonSize * scale, iconSize);
    return button;
  }

  /// <summary>
  /// Adds the icon sprite and tooltip to a square button (see <see cref="SetUpIconButton(ButtonBase, string, string, float, float, float)"/>).
  /// </summary>
  /// <param name="button">Button to set up.</param>
  /// <param name="iconFile">Icon file name from <see cref="GumIcons"/>.</param>
  /// <param name="toolTip">Tooltip text.</param>
  /// <param name="scale">Size of the button and its icon relative to the normal size; must be positive.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="scale"/> is not positive.</exception>
  private static void SetUpIconButton(ButtonBase button, string iconFile, string toolTip, float scale)
  {
    ArgumentOutOfRangeException.ThrowIfNegativeOrZero(scale);
    SetUpIconButton(button, iconFile, toolTip, IconButtonSize * scale, IconButtonSize * scale, IconSize * scale);
  }

  /// <summary>
  /// Sizes a button and adds the icon sprite and tooltip to it. A missing icon file is logged and the
  /// tooltip text is shown instead, so a broken install still has usable buttons.
  /// </summary>
  /// <param name="button">Button to set up.</param>
  /// <param name="iconFile">Icon file name from <see cref="GumIcons"/>.</param>
  /// <param name="toolTip">Tooltip text.</param>
  /// <param name="width">Button width, in pixels.</param>
  /// <param name="height">Button height, in pixels.</param>
  /// <param name="iconSize">Width and height of the icon, in pixels.</param>
  private static void SetUpIconButton(ButtonBase button, string iconFile, string toolTip, float width, float height, float iconSize)
  {
    // Gum's default button visuals size height relative to children, which turns Height into
    // extra padding around the content; force a fixed size instead.
    button.Width = width;
    button.WidthUnits = DimensionUnitType.Absolute;
    button.Height = height;
    button.HeightUnits = DimensionUnitType.Absolute;
    button.ToolTip = toolTip;

    string iconPath = GumIcons.ResolvePath(iconFile);
    if (!File.Exists(iconPath))
    {
      Log.Error($"Gum icon not found: {iconPath}");
      SetButtonText(button, toolTip);
      return;
    }

    SetButtonText(button, string.Empty);
    var sprite = new SpriteRuntime
    {
      SourceFileName = iconPath,
      Width = iconSize,
      WidthUnits = DimensionUnitType.Absolute,
      Height = iconSize,
      HeightUnits = DimensionUnitType.Absolute,
    };
    sprite.Anchor(Anchor.Center);
    button.Visual.AddChild(sprite);
  }

  /// <summary>
  /// Gives a button a tooltip whose text can change, also while it is shown. Replaces the button's usual tooltip.
  /// </summary>
  /// <param name="button">Button.</param>
  /// <param name="getText">
  /// Gives the text; asked when the tooltip opens, and every <see cref="ToolTipService.RefreshInterval"/> (set when Gum is
  /// initialized) while it is open.
  /// </param>
  /// <remarks>
  /// Don't set <c>ToolTip</c> of the button afterwards: Gum would prefer that one.
  /// </remarks>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void SetLiveToolTip(ButtonBase button, Func<string?> getText)
  {
    ArgumentNullException.ThrowIfNull(button);
    ArgumentNullException.ThrowIfNull(getText);
    button.ToolTip = null;
    ToolTipService.SetToolTip(button.Visual, getText);
  }

  /// <summary>
  /// Changes the icon and tooltip of a button created by <see cref="CreateIconButton"/> or
  /// <see cref="CreateIconToggleButton"/>. A missing icon file is logged and the icon is kept.
  /// </summary>
  /// <param name="button">Icon button to change.</param>
  /// <param name="iconFile">Icon file name from <see cref="GumIcons"/>.</param>
  /// <param name="toolTip">Tooltip text.</param>
  /// <exception cref="ArgumentNullException"><paramref name="button"/> is null.</exception>
  public static void SetIconButtonIcon(ButtonBase button, string iconFile, string toolTip)
  {
    ArgumentNullException.ThrowIfNull(button);
    button.ToolTip = toolTip;

    string iconPath = GumIcons.ResolvePath(iconFile);
    if (!File.Exists(iconPath))
    {
      Log.Error($"Gum icon not found: {iconPath}");
      return;
    }

    foreach (var child in button.Visual.Children)
    {
      if (child is not SpriteRuntime sprite) continue;
      sprite.SourceFileName = iconPath;
      return;
    }

    // Button was created without an icon (its file was missing at creation): show the tooltip text.
    Log.Error($"Gum icon button has no icon sprite; cannot show {iconPath}");
    SetButtonText(button, toolTip);
  }

  /// <summary>
  /// Sets the text of a push or toggle button.
  /// </summary>
  /// <param name="button">Button to change.</param>
  /// <param name="text">New text.</param>
  private static void SetButtonText(ButtonBase button, string text)
  {
    switch (button)
    {
      case ToggleButton toggleButton: toggleButton.Text = text; break;
      case Button pushButton: pushButton.Text = text; break;
    }
  }

  /// <summary>
  /// Creates a label with the given text and color.
  /// </summary>
  /// <param name="text">Label text.</param>
  /// <param name="color">Text color.</param>
  /// <returns>Label.</returns>
  public static Label CreateLabel(string text, UiRgba color)
  {
    var label = new Label
    {
      Text = text,
    };
    ApplyTextColor(label, color);
    return label;
  }

  /// <summary>
  /// Creates a label of fixed width whose text wraps onto more lines; its height follows the text.
  /// </summary>
  /// <param name="text">Label text.</param>
  /// <param name="color">Text color.</param>
  /// <param name="width">Width in pixels.</param>
  /// <returns>Label.</returns>
  public static Label CreateWrappedLabel(string text, UiRgba color, float width)
  {
    Label label = CreateLabel(text, color);
    label.Width = width;
    label.WidthUnits = DimensionUnitType.Absolute;

    // A text of fixed width wraps. Gum's V3 label visual is itself the text runtime, so the width set above already
    // applies to the text; only a visual with a separate text child needs that child to fill the label.
    if (label.TextComponent is TextRuntime textRuntime && !ReferenceEquals(textRuntime, label.Visual))
    {
      textRuntime.Width = 0;
      textRuntime.WidthUnits = DimensionUnitType.RelativeToParent;
    }
    return label;
  }

  /// <summary>
  /// Creates a combo box whose open dropdown shows the current selection as a filled row.
  /// </summary>
  /// <param name="width">Width in pixels.</param>
  /// <returns>Combo box; add items and set the selection as usual.</returns>
  /// <remarks>
  /// On open, Gum gives the selected row keyboard focus, and a list row's Focused state wins
  /// over Selected: it has no fill, only the focus bar, which <c>EditorTheme</c> hides. So the
  /// selection was invisible. Clearing the rows' focus right after opening lets Gum show its
  /// Selected state (filled with <c>Primary</c>) instead.
  /// Known limit: arrow keys in the open dropdown focus the newly selected row again (Gum does
  /// that after raising <c>SelectionChanged</c>, so it can't be undone from that event), and the
  /// selection is unmarked until the dropdown is reopened. Accepted (mouse-driven editor).
  /// The dropdown sizes itself to its items with Gum's built-in
  /// <see cref="ListBoxVisual.MakeHeightSizedToChildren"/> (Gum's default is a fixed 256 px),
  /// up to <see cref="DropDownMaxVisibleRows"/> rows; longer lists scroll. Gum never opens the
  /// list above the combo box (when it does not fit below, Gum slides it up over the combo box),
  /// so that is done on open (see <see cref="PlaceDropDownAboveIfNeeded"/>). On open, a list
  /// that scrolls is also centered on the selected row (see <see cref="ScrollSelectionToCenter"/>).
  /// </remarks>
  /// <exception cref="InvalidOperationException">Gum's dropdown list is not a V3 <see cref="ListBoxVisual"/>.</exception>
  public static ComboBox CreateComboBox(float width)
  {
    var comboBox = new ComboBox
    {
      Width = width,
    };
    SizeListToRows(comboBox.ListBox);
    comboBox.DropDownOpened += OnComboBoxDropDownOpened;
    return comboBox;
  }

  /// <summary>
  /// Creates a list that looks like the open dropdown of a combo box (see <see cref="CreateComboBox"/>), for a dropdown
  /// opened by something else than a combo box.
  /// </summary>
  /// <param name="width">Width in pixels.</param>
  /// <returns>List box; call <see cref="PrepareShownDropDownList"/> each time it was made visible.</returns>
  /// <exception cref="InvalidOperationException">Gum's list is not a V3 <see cref="ListBoxVisual"/>.</exception>
  public static ListBox CreateDropDownList(float width)
  {
    var listBox = new ListBox
    {
      Width = width,
      WidthUnits = DimensionUnitType.Absolute,
    };
    SizeListToRows(listBox);
    return listBox;
  }

  /// <summary>
  /// Adjusts a list of <see cref="CreateDropDownList"/> that was just made visible, as a combo box dropdown is adjusted when
  /// it opens: the selected row is filled, at most <see cref="DropDownMaxVisibleRows"/> rows show, and a list that scrolls is
  /// centered on the selected row.
  /// </summary>
  /// <param name="listBox">List (visible and laid out), with its selection set.</param>
  /// <exception cref="ArgumentNullException"><paramref name="listBox"/> is null.</exception>
  public static void PrepareShownDropDownList(ListBox listBox)
  {
    ArgumentNullException.ThrowIfNull(listBox);
    listBox.DoListItemsHaveFocus = false;
    CapDropDownHeight(listBox);
    ScrollSelectionToCenter(listBox); // last: needs the final height
  }

  /// <summary>
  /// Lets the height of a list follow its rows.
  /// </summary>
  /// <param name="listBox">List.</param>
  /// <exception cref="InvalidOperationException">Gum's list is not a V3 <see cref="ListBoxVisual"/>.</exception>
  private static void SizeListToRows(ListBox? listBox)
  {
    var listVisual = listBox?.Visual as ListBoxVisual
      ?? throw new InvalidOperationException("Gum dropdown list is not a V3 ListBoxVisual.");
    listVisual.MakeHeightSizedToChildren();
  }

  /// <summary>
  /// Adjusts a just-opened combo box dropdown: removes row keyboard focus, so the selected row
  /// shows Gum's Selected state, caps the list at <see cref="DropDownMaxVisibleRows"/> rows,
  /// moves it above the combo box when Gum could not open it below, and scrolls the selected row
  /// to the middle (see <see cref="CreateComboBox"/>).
  /// </summary>
  /// <param name="sender">Combo box that opened.</param>
  /// <param name="e">Event data.</param>
  private static void OnComboBoxDropDownOpened(object? sender, EventArgs e)
  {
    if (sender is not ComboBox { ListBox: { } listBox } comboBox) return;
    listBox.DoListItemsHaveFocus = false;
    CapDropDownHeight(listBox); // first: placement needs the final height
    PlaceDropDownAboveIfNeeded(listBox, comboBox);
    ScrollSelectionToCenter(listBox); // last: needs the final height and position
  }

  /// <summary>
  /// Scrolls a just-opened dropdown so the selected row sits in the middle of the visible rows,
  /// instead of the list showing its first rows. Gum's own scroll-on-select runs before
  /// <see cref="CapDropDownHeight"/> limits the height, when every row still fits, so it does nothing.
  /// A list that fits without scrolling is not moved.
  /// </summary>
  /// <param name="listBox">Dropdown list box (visible, laid out, already capped).</param>
  private static void ScrollSelectionToCenter(ListBox listBox)
  {
    if (listBox.SelectedIndex < 0) return; // nothing selected
    listBox.ScrollIndexIntoView(listBox.SelectedIndex, ScrollIntoViewStyle.Center);
  }

  /// <summary>
  /// Moves a dropdown list that Gum slid up over its combo box so it ends exactly at the combo
  /// box's top edge. A list opened below the combo box is left alone.
  /// </summary>
  /// <param name="listBox">Dropdown list box (visible, laid out, already capped).</param>
  /// <param name="comboBox">Combo box that owns the list.</param>
  private static void PlaceDropDownAboveIfNeeded(ListBox listBox, ComboBox comboBox)
  {
    GraphicalUiElement list = listBox.Visual;
    GraphicalUiElement box = comboBox.Visual;

    float listTop = list.AbsoluteTop;
    float newTop = DropDownSizing.ListTop(listTop, list.AbsoluteHeight, box.AbsoluteTop, box.AbsoluteTop + box.AbsoluteHeight);
    list.Y += newTop - listTop; // Y grows downward whatever the list's Y units
  }

  /// <summary>
  /// Limits the dropdown's clip container to <see cref="DropDownMaxVisibleRows"/> rows; past that
  /// the list scrolls. The row height is measured here, because it follows the theme font and
  /// rows are laid out only once the list is shown.
  /// </summary>
  /// <param name="listBox">Dropdown list box (visible and laid out).</param>
  private static void CapDropDownHeight(ListBox listBox)
  {
    if (listBox.ListBoxItems.Count == 0) return; // nothing to measure
    if (listBox.Visual is not ListBoxVisual listVisual) return; // checked in SizeListToRows

    float rowHeight = listBox.ListBoxItems[0].Visual.AbsoluteHeight;
    float maxHeight = rowHeight * DropDownMaxVisibleRows;
    if (listVisual.ClipContainerInstance.MaxHeight == maxHeight) return; // already capped (later opens)

    float clipHeightBefore = listVisual.ClipContainerInstance.AbsoluteHeight;
    listVisual.ClipContainerInstance.MaxHeight = maxHeight;

    // On the first open Gum has already measured the list uncapped and switched it to a fixed
    // (absolute) height for the popup; it restores the sized-to-children setting on close, so
    // later opens are measured with the cap. Shrink that fixed height by what the cap removed,
    // otherwise empty bars show above and below the rows.
    float removedHeight = clipHeightBefore - maxHeight;
    if (removedHeight > 0 && listVisual.HeightUnits == DimensionUnitType.Absolute)
    {
      listVisual.Height -= removedHeight;
    }
  }

  /// <summary>
  /// Creates a bold title label, larger than normal text and centered horizontally in its
  /// parent (also inside a top-to-bottom stack).
  /// </summary>
  /// <param name="text">Title text.</param>
  /// <returns>Label.</returns>
  public static Label CreateTitleLabel(string text)
  {
    Label title = CreateLabel(text, EditorTheme.Palette.TextPrimary);
    if (title.TextComponent is TextRuntime textRuntime)
    {
      textRuntime.IsBold = true;
      textRuntime.FontSize = (int)MathF.Round(textRuntime.FontSize * TitleFontSizeFactor);
    }

    title.Anchor(Anchor.Top); // centers horizontally; the stack still controls the vertical position
    return title;
  }

  /// <summary>
  /// Creates a text box that looks like a list when it is switched off. Gum alone would make it almost black, and so more prominent than
  /// one that is on.
  /// </summary>
  /// <param name="width">Width, in pixels.</param>
  /// <param name="placeholder">Text shown while the box is empty.</param>
  /// <returns>Text box.</returns>
  /// <exception cref="InvalidOperationException">Gum's text box is not a V3 <see cref="TextBoxVisual"/>.</exception>
  public static TextBox CreateTextBox(float width, string placeholder)
  {
    var box = new TextBox
    {
      Width = width,
      Placeholder = placeholder,
    };
    TextBoxVisual visual = box.Visual as TextBoxVisual ?? throw new InvalidOperationException("Gum text box is not a V3 TextBoxVisual.");
    Action? applyDisabled = visual.States.Disabled.Apply;
    visual.States.Disabled.Apply = () =>
    {
      applyDisabled?.Invoke();
      visual.Background.Color = EditorTheme.ToSkColor(EditorTheme.Palette.InputBackground);
      visual.TextInstance.Color = visual.PlaceholderTextInstance.Color = EditorTheme.ToSkColor(EditorTheme.Palette.TextDisabled);
    };
    return box;
  }

  /// <summary>
  /// Creates a header for a part of a panel: smaller than its title (<see cref="CreateTitleLabel"/>) and not bold, centered in the
  /// same way.
  /// </summary>
  /// <param name="text">Header text.</param>
  /// <returns>Label.</returns>
  public static Label CreateSubtitleLabel(string text)
  {
    Label subtitle = CreateLabel(text, EditorTheme.Palette.TextPrimary);
    if (subtitle.TextComponent is TextRuntime textRuntime)
      textRuntime.FontSize = (int)MathF.Round(textRuntime.FontSize * SubtitleFontSizeFactor);
    subtitle.Anchor(Anchor.Top); // centers horizontally; the stack still controls the vertical position
    return subtitle;
  }

  /// <summary>
  /// Creates a bold section header label at the normal font size, for a group of rows inside a panel.
  /// </summary>
  /// <param name="text">Header text.</param>
  /// <returns>Label.</returns>
  public static Label CreateSectionLabel(string text)
  {
    Label label = CreateLabel(text, EditorTheme.Palette.TextPrimary);
    if (label.TextComponent is TextRuntime textRuntime) textRuntime.IsBold = true;
    return label;
  }

  /// <summary>
  /// Creates one form row: a fixed-width label followed by a control, both centered
  /// vertically, so rows built with the same width line up as two columns.
  /// </summary>
  /// <param name="labelText">Label text.</param>
  /// <param name="control">Control shown after the label (input, value label, ...).</param>
  /// <param name="labelWidth">Width of the label column, in pixels.</param>
  /// <returns>Horizontal stack panel.</returns>
  public static StackPanel CreateFormRow(string labelText, FrameworkElement control, float labelWidth)
  {
    var row = new StackPanel
    {
      Orientation = Orientation.Horizontal,
    };

    Label label = CreateLabel(labelText, EditorTheme.Palette.TextPrimary);
    label.Width = labelWidth;
    label.WidthUnits = DimensionUnitType.Absolute;
    label.Anchor(Anchor.CenterVertically);
    row.AddChild(label);

    control.Anchor(Anchor.CenterVertically);
    row.AddChild(control);
    return row;
  }

  /// <summary>
  /// Sets the text color of a label.
  /// </summary>
  /// <param name="label">Label to change.</param>
  /// <param name="color">New text color.</param>
  public static void ApplyTextColor(Label label, UiRgba color)
  {
    if (label.TextComponent is not TextRuntime text) return; // custom visual without a text runtime
    text.Red = color.Red;
    text.Green = color.Green;
    text.Blue = color.Blue;
    text.Alpha = color.Alpha;
  }

  /// <summary>
  /// Tints a nine-slice (for example a Gum control's background) with the given color.
  /// </summary>
  /// <param name="nineSlice">Nine-slice to change.</param>
  /// <param name="color">New color.</param>
  public static void ApplyColor(NineSliceRuntime nineSlice, UiRgba color)
  {
    nineSlice.Red = color.Red;
    nineSlice.Green = color.Green;
    nineSlice.Blue = color.Blue;
    nineSlice.Alpha = color.Alpha;
  }

  /// <summary>
  /// Sets the fill color of a rectangle.
  /// </summary>
  /// <param name="rectangle">Rectangle to change.</param>
  /// <param name="color">New fill color.</param>
  /// <remarks>
  /// Do not touch stroke channels here: on Skia, <c>RectangleRuntime</c> stays on the legacy
  /// single-slot model unless a stroke renderable is set, so fill and stroke share one color.
  /// Setting <c>StrokeAlpha = 0</c> after the fill made the whole rectangle transparent.
  /// </remarks>
  public static void ApplyColor(RectangleRuntime rectangle, UiRgba color)
  {
    rectangle.IsFilled = true;
    rectangle.FillRed = color.Red;
    rectangle.FillGreen = color.Green;
    rectangle.FillBlue = color.Blue;
    rectangle.FillAlpha = color.Alpha;
    rectangle.StrokeWidth = 0; // no outline (default stroke is a white 1px line)
  }

  /// <summary>
  /// Fills a polygon with a color, without an outline.
  /// </summary>
  /// <param name="polygon">Polygon to change.</param>
  /// <param name="color">New fill color.</param>
  public static void ApplyColor(PolygonRuntime polygon, UiRgba color)
  {
    polygon.IsClosed = true;
    polygon.IsFilled = true;
    polygon.FillRed = color.Red;
    polygon.FillGreen = color.Green;
    polygon.FillBlue = color.Blue;
    polygon.FillAlpha = color.Alpha;
    polygon.StrokeWidth = 0;
  }

  /// <summary>
  /// Fills a rectangle with a top-to-bottom linear gradient over its whole height.
  /// </summary>
  /// <param name="rectangle">Rectangle to change.</param>
  /// <param name="top">Color at the top edge.</param>
  /// <param name="bottom">Color at the bottom edge.</param>
  public static void ApplyVerticalGradient(RectangleRuntime rectangle, UiRgba top, UiRgba bottom)
  {
    ApplyColor(rectangle, top); // filled, no outline; the fill color is the gradient's start color
    rectangle.UseGradient = true;
    rectangle.Red2 = bottom.Red;
    rectangle.Green2 = bottom.Green;
    rectangle.Blue2 = bottom.Blue;
    rectangle.Alpha2 = bottom.Alpha;

    // From the top edge straight down to the bottom edge.
    rectangle.GradientX1 = 0;
    rectangle.GradientX1Units = GeneralUnitType.PixelsFromSmall;
    rectangle.GradientX2 = 0;
    rectangle.GradientX2Units = GeneralUnitType.PixelsFromSmall;
    rectangle.GradientY1 = 0;
    rectangle.GradientY1Units = GeneralUnitType.PixelsFromSmall;
    rectangle.GradientY2 = 0;
    rectangle.GradientY2Units = GeneralUnitType.PixelsFromLarge;
  }

  /// <summary>
  /// Fills a rectangle with a left-to-right color gradient.
  /// </summary>
  /// <param name="rectangle">Rectangle to fill.</param>
  /// <param name="left">Color at the left edge.</param>
  /// <param name="right">Color at the right edge.</param>
  public static void ApplyHorizontalGradient(RectangleRuntime rectangle, UiRgba left, UiRgba right)
  {
    ApplyVerticalGradient(rectangle, left, right); // colors; only the way differs
    rectangle.GradientX2Units = GeneralUnitType.PixelsFromLarge;
    rectangle.GradientY2Units = GeneralUnitType.PixelsFromSmall;
  }

  /// <summary>
  /// Creates a thin vertical separator line. With <paramref name="fadeEnds"/>, both ends get
  /// more translucent toward the tips (<see cref="SeparatorFadePercent"/> of the length each,
  /// down to <see cref="SeparatorTipAlphaFactor"/> of the alpha).
  /// </summary>
  /// <param name="color">Line color (at full strength, in the middle).</param>
  /// <param name="thickness">Line width, in pixels.</param>
  /// <param name="fadeEnds">Whether the ends fade out.</param>
  /// <returns>
  /// Container of the given width, as tall as its parent and centered in it vertically; set a
  /// negative <c>Height</c> to shorten it at both ends (its pieces follow its height).
  /// </returns>
  /// <remarks>
  /// In a left-to-right stack whose height comes from its children, the separator still counts
  /// for the stack's width, while Gum leaves it out of the stack's height (it depends on that
  /// height), so the other children decide how tall it is.
  /// </remarks>
  public static ContainerRuntime CreateVerticalSeparator(UiRgba color, float thickness, bool fadeEnds)
  {
    var separator = new ContainerRuntime
    {
      Width = thickness,
      WidthUnits = DimensionUnitType.Absolute,
      Height = 0,
      HeightUnits = DimensionUnitType.RelativeToParent,
      YOrigin = RenderingLibrary.Graphics.VerticalAlignment.Center,
      YUnits = GeneralUnitType.PixelsFromMiddle,
      ChildrenLayout = ChildrenLayout.TopToBottomStack,
    };

    if (!fadeEnds)
    {
      RectangleRuntime line = CreateSeparatorPiece(FullPercent);
      ApplyColor(line, color);
      separator.AddChild(line);
      return separator;
    }

    UiRgba tip = color.WithAlphaScaled(SeparatorTipAlphaFactor);

    RectangleRuntime top = CreateSeparatorPiece(SeparatorFadePercent);
    ApplyVerticalGradient(top, tip, color);
    separator.AddChild(top);

    RectangleRuntime middle = CreateSeparatorPiece(FullPercent - 2 * SeparatorFadePercent);
    ApplyColor(middle, color);
    separator.AddChild(middle);

    RectangleRuntime bottom = CreateSeparatorPiece(SeparatorFadePercent);
    ApplyVerticalGradient(bottom, color, tip);
    separator.AddChild(bottom);

    return separator;
  }

  /// <summary>
  /// Creates a thin horizontal separator line, the counterpart of <see cref="CreateVerticalSeparator"/> with the same faded ends.
  /// </summary>
  /// <param name="color">Line color (at full strength, in the middle).</param>
  /// <param name="thickness">Line height, in pixels.</param>
  /// <returns>
  /// Container of the given height, as wide as its parent. In a top-to-bottom stack whose width comes from its children, the other
  /// children decide how wide it is.
  /// </returns>
  public static ContainerRuntime CreateHorizontalSeparator(UiRgba color, float thickness)
  {
    var separator = new ContainerRuntime
    {
      Width = 0,
      WidthUnits = DimensionUnitType.RelativeToParent,
      Height = thickness,
      HeightUnits = DimensionUnitType.Absolute,
      ChildrenLayout = ChildrenLayout.LeftToRightStack,
    };
    UiRgba tip = color.WithAlphaScaled(SeparatorTipAlphaFactor);

    RectangleRuntime left = CreateHorizontalSeparatorPiece(SeparatorFadePercent);
    ApplyHorizontalGradient(left, tip, color);
    separator.AddChild(left);

    RectangleRuntime middle = CreateHorizontalSeparatorPiece(FullPercent - 2 * SeparatorFadePercent);
    ApplyColor(middle, color);
    separator.AddChild(middle);

    RectangleRuntime right = CreateHorizontalSeparatorPiece(SeparatorFadePercent);
    ApplyHorizontalGradient(right, color, tip);
    separator.AddChild(right);

    return separator;
  }

  /// <summary>
  /// Creates one piece of a vertical separator: full width, a share of the separator's height.
  /// </summary>
  /// <param name="heightPercent">Height, in percent of the separator's height.</param>
  /// <returns>Rectangle (no color yet).</returns>
  private static RectangleRuntime CreateSeparatorPiece(float heightPercent) => new()
  {
    Width = 0,
    WidthUnits = DimensionUnitType.RelativeToParent,
    Height = heightPercent,
    HeightUnits = DimensionUnitType.PercentageOfParent,
  };

  /// <summary>
  /// Creates one piece of a horizontal separator: full height, a share of the separator's width.
  /// </summary>
  /// <param name="widthPercent">Width, in percent of the separator's width.</param>
  /// <returns>Rectangle (no color yet).</returns>
  private static RectangleRuntime CreateHorizontalSeparatorPiece(float widthPercent) => new()
  {
    Width = widthPercent,
    WidthUnits = DimensionUnitType.PercentageOfParent,
    Height = 0,
    HeightUnits = DimensionUnitType.RelativeToParent,
  };
}
