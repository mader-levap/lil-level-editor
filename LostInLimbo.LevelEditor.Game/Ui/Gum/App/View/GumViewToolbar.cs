using System;
using System.Collections.Generic;
using System.Linq;
using Gum;
using Gum.Forms.Controls;
using Gum.Forms.Controls.Primitives;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.Effects;
using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.Lighting;
using LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;
using LostInLimbo.LevelEditor.Ui.Gum.Common;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.View;

/// <summary>
/// Gum view toolbar: a horizontal row of independent buttons at the top-left, directly
/// under the app bar, that switch what the 3D view shows (the debug overlay, which
/// Ctrl+D toggles too, rendering effects, the realizer that draws the level, and the scene lighting).
/// Always visible; the editor toolbar and the overlay panels sit below it.
/// </summary>
/// <remarks>
/// Most buttons are split buttons: a main button and a thin arrow joined to its right, which opens a dropdown. The eye toggles the
/// debug overlay, and its arrow chooses which parts of the overlay are shown (<see cref="GumCheckListPanel"/>). The realizers button
/// and the scene lighting button go to their next option on each click and tell the current one in their tooltip; their arrows open
/// the list of all options (<see cref="GumChoiceListPanel"/>), which closes when one is picked. The rendering effects button has no
/// arrow and opens its dropdown itself.
/// A dropdown closes on another click on the button that opens it, when another one opens, on a click anywhere outside it
/// (<see cref="Update"/>) or on Esc (<see cref="CloseDropDown"/>).
/// The services hold the state; buttons and dropdowns follow them every frame, whoever made the change.
/// </remarks>
public sealed class GumViewToolbar
{
  /// <summary>Distance of the toolbar from the window edge and app bar, in pixels.</summary>
  private const float Margin = 5;

  /// <summary>Horizontal spacing between toolbar buttons, in pixels.</summary>
  private const float ButtonSpacing = 4;

  /// <summary>Size of the toolbar buttons relative to normal icon buttons.</summary>
  private const float ButtonScale = 0.75f;

  /// <summary>Icon size of a dropdown arrow button at normal size, in pixels (scaled like the other buttons).</summary>
  private const float DropDownIconSize = 18;

  /// <summary>Space left and right of a dropdown arrow icon at normal size, in pixels (scaled like the other buttons).</summary>
  private const float DropDownIconPadding = 6;

  /// <summary>Gap between the toolbar and an open dropdown below it, in pixels.</summary>
  private const float DropDownGap = 2;

  /// <summary>Start of the realizers button's tooltip, before the current realizer; its text when the icon file is missing.</summary>
  private const string RealizerPrefix = "Realizer";

  /// <summary>Tooltip of the rendering effects button.</summary>
  private const string EffectsToolTip = "Rendering effects";

  /// <summary>Tooltip of the wear button; its text when the icon file is missing.</summary>
  private const string WearToolTip = "Wear and corruption";

  /// <summary>Start of the scene lighting button's tooltip, before the current lighting; its text when the icon file is missing.</summary>
  private const string SceneLightingPrefix = "Scene lighting";

  /// <summary>Names of the scene lightings to choose from, in the order to show them and to go through them.</summary>
  private static readonly string[] SceneLightingNames = Enum.GetNames<EnSceneLighting>();

  /// <summary>
  /// Lower edge of the toolbar row, in pixels from the window top. Content placed under the
  /// toolbar starts here (plus its own margin).
  /// </summary>
  public const float Bottom = GumAppBar.Height + Margin + GumUiFactory.IconButtonSize * ButtonScale;

  /// <summary>Level realization whose view options the buttons switch.</summary>
  private readonly ILevelRealService _levelReal;

  /// <summary>Rendering effects the checkboxes switch.</summary>
  private readonly IRenderingEffectsService _renderingEffects;

  /// <summary>Scene lighting, switched by its button.</summary>
  private readonly ISceneLightingService _sceneLighting;

  /// <summary>
  /// Dropdowns of the toolbar, each with the button that opens it and that button's tooltip (null: it has none); empty until
  /// built.
  /// </summary>
  private readonly List<(Button Button, GumDropDownPanel Panel, string? ToolTip)> _dropDowns = [];

  /// <summary>Toggles the debug overlay; null until built.</summary>
  private ToggleButton? _btnDebugOverlay;

  /// <summary>
  /// Creates the toolbar. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="levelReal">Level realization whose view options the buttons switch.</param>
  /// <param name="renderingEffects">Rendering effects the checkboxes switch.</param>
  /// <param name="sceneLighting">Scene lighting, switched by its button.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumViewToolbar(ILevelRealService levelReal, IRenderingEffectsService renderingEffects, ISceneLightingService sceneLighting)
  {
    _levelReal = levelReal ?? throw new ArgumentNullException(nameof(levelReal));
    _renderingEffects = renderingEffects ?? throw new ArgumentNullException(nameof(renderingEffects));
    _sceneLighting = sceneLighting ?? throw new ArgumentNullException(nameof(sceneLighting));
  }

  /// <summary>Root panel of the toolbar; null until <see cref="Build"/> is called.</summary>
  public StackPanel? Root { get; private set; }

  /// <summary>Name of the current scene lighting, one of <see cref="SceneLightingNames"/>.</summary>
  private string SceneLightingName => _sceneLighting.Lighting.ToString();

  /// <summary>Whether a dropdown of the toolbar is open.</summary>
  public bool IsDropDownOpen => _dropDowns.Any(dropDown => dropDown.Panel.IsOpen);

  /// <summary>
  /// Builds the toolbar and its dropdowns and adds them to the Gum root.
  /// </summary>
  /// <remarks>
  /// Call only after <c>GumService.Default.Initialize</c> has returned, and after the other UI of the Gum root, so the
  /// dropdowns are drawn over it.
  /// </remarks>
  /// <exception cref="InvalidOperationException">The toolbar was already built.</exception>
  public void Build()
  {
    if (Root != null) throw new InvalidOperationException("Toolbar was already built.");

    var stack = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      X = Margin,
      Y = GumAppBar.Height + Margin,
      Spacing = ButtonSpacing,
    };

    _btnDebugOverlay = GumUiFactory.CreateIconToggleButton(GumIcons.Eye, "Debug overlay", ButtonScale);
    _btnDebugOverlay.IsChecked = _levelReal.DebugOverlayVisible;
    _btnDebugOverlay.Click += (_, _) => OnDebugOverlayClicked();
    Button debugOverlayArrow = AddSplitButton(stack, _btnDebugOverlay, "Debug overlay parts");

    Button effectsButton = GumUiFactory.CreateIconButton(GumIcons.Effects, EffectsToolTip, ButtonScale);
    stack.AddChild(effectsButton);

    Button realizersButton = GumUiFactory.CreateIconButton(GumIcons.Bricks, RealizerPrefix, ButtonScale);
    GumUiFactory.SetLiveToolTip(realizersButton, () => ChoiceCycle.Describe(RealizerPrefix, _levelReal.SelectedRealizer));
    realizersButton.Click += (_, _) => PickRealizer(ChoiceCycle.Next(_levelReal.RealizerNames, _levelReal.SelectedRealizer));
    Button realizersArrow = AddSplitButton(stack, realizersButton, "Realizers");

    Button sceneLightingButton = GumUiFactory.CreateIconButton(GumIcons.Lightbulb, SceneLightingPrefix, ButtonScale);
    GumUiFactory.SetLiveToolTip(sceneLightingButton, () => ChoiceCycle.Describe(SceneLightingPrefix, SceneLightingName));
    sceneLightingButton.Click += (_, _) => PickSceneLighting(ChoiceCycle.Next(SceneLightingNames, SceneLightingName));
    Button sceneLightingArrow = AddSplitButton(stack, sceneLightingButton, "Scene lightings");

    Button wearButton = GumUiFactory.CreateIconButton(GumIcons.Wear, WearToolTip, ButtonScale);
    stack.AddChild(wearButton);

    stack.AddToRoot();
    Root = stack;

    // After the buttons have their places, which the dropdowns take over.
    // The arrows have no tooltip: the button next to each says what it is about.
    AddDropDown(debugOverlayArrow, new GumCheckListPanel(CreateDebugOverlayPartEntries()), null);
    AddDropDown(effectsButton, new GumCheckListPanel(CreateEffectEntries()), EffectsToolTip);
    AddDropDown(realizersArrow, new GumChoiceListPanel(() => _levelReal.RealizerNames, () => _levelReal.SelectedRealizer, PickRealizer), null);
    AddDropDown(sceneLightingArrow, new GumChoiceListPanel(() => SceneLightingNames, () => SceneLightingName, PickSceneLighting), null);
    AddDropDown(wearButton, new GumWearPanel(_levelReal), WearToolTip);
  }

  /// <summary>
  /// Shows the current state on buttons and dropdowns, and closes an open dropdown when the primary button is pushed outside it
  /// and outside the button that opens it. Call once per frame.
  /// </summary>
  public void Update()
  {
    ShowState();
    if (!IsDropDownOpen) return;

    var cursor = GumService.Default.Cursor;
    if (cursor == null) return;
    GraphicalUiElement? over = cursor.VisualOver;
    // At most one is open, so closing the one that asks for it closes all.
    if (_dropDowns.Any(dropDown => DropDownCloseRule.ShouldClose(dropDown.Panel.IsOpen, cursor.PrimaryPush, dropDown.Panel.Contains(over),
                                                                 IsInside(over, dropDown.Button.Visual))))
      CloseDropDown();
  }

  /// <summary>Closes an open dropdown (Esc, machinima playback).</summary>
  public void CloseDropDown()
  {
    foreach ((Button button, GumDropDownPanel panel, string? toolTip) in _dropDowns)
    {
      panel.Close();
      button.ToolTip = toolTip;
    }
  }

  /// <summary>
  /// Switches the debug overlay on or off, as a click on its button does; the button follows (<see cref="Update"/>). Used by
  /// the Ctrl+D shortcut.
  /// </summary>
  public void ToggleDebugOverlay() => _levelReal.DebugOverlayVisible = !_levelReal.DebugOverlayVisible;

  /// <summary>
  /// Determines whether an element is a given container or lies inside it.
  /// </summary>
  /// <param name="element">Element to test; null gives false.</param>
  /// <param name="container">Container.</param>
  /// <returns><see langword="true"/> when <paramref name="element"/> is <paramref name="container"/> or one of its descendants.</returns>
  internal static bool IsInside(GraphicalUiElement? element, GraphicalUiElement container)
  {
    for (GraphicalUiElement? current = element; current != null; current = current.Parent as GraphicalUiElement)
    {
      if (ReferenceEquals(current, container)) return true;
    }
    return false;
  }

  /// <summary>
  /// Brings the debug overlay button and the open dropdown in line with the services: tools (world inspection) and shortcuts change
  /// them too. The live tooltips ask the services themselves.
  /// </summary>
  private void ShowState()
  {
    ShowChecked(_btnDebugOverlay, _levelReal.DebugOverlayVisible);

    foreach ((_, GumDropDownPanel panel, _) in _dropDowns)
    {
      if (panel.IsOpen) panel.Refresh();
    }
  }

  /// <summary>
  /// Shows a state on a toggle button. Gum raises no click for that.
  /// </summary>
  /// <param name="button">Button; null (not built yet) for nothing.</param>
  /// <param name="isChecked">State.</param>
  private static void ShowChecked(ToggleButton? button, bool isChecked)
  {
    if (button != null && button.IsChecked != isChecked) button.IsChecked = isChecked;
  }

  /// <summary>
  /// Handles a click on the debug overlay button: Gum already flipped its checked state, so the
  /// new state is passed on to the level realization.
  /// </summary>
  private void OnDebugOverlayClicked()
  {
    if (_btnDebugOverlay == null) return;
    _levelReal.DebugOverlayVisible = _btnDebugOverlay.IsChecked == true;
  }

  /// <summary>
  /// Picks the realizer for levels like the one shown, which draws it again when it is not the current one, and closes an open dropdown.
  /// </summary>
  /// <param name="name">Name of the realizer.</param>
  private void PickRealizer(string name)
  {
    _levelReal.SelectedRealizer = name;
    CloseDropDown();
  }

  /// <summary>
  /// Switches to a scene lighting and closes an open dropdown.
  /// </summary>
  /// <param name="name">Name of the lighting, one of <see cref="SceneLightingNames"/>.</param>
  private void PickSceneLighting(string name)
  {
    _sceneLighting.Lighting = Enum.Parse<EnSceneLighting>(name);
    CloseDropDown();
  }

  /// <summary>
  /// Adds a split button to the toolbar: a main button and an arrow that touch each other, so they read as one.
  /// </summary>
  /// <param name="toolbar">Toolbar to add it to.</param>
  /// <param name="mainButton">Main button.</param>
  /// <param name="arrowText">Text on the arrow when its icon file is missing.</param>
  /// <returns>The arrow, to be given to <see cref="AddDropDown"/>.</returns>
  private static Button AddSplitButton(StackPanel toolbar, ButtonBase mainButton, string arrowText)
  {
    var group = new StackPanel
    {
      Orientation = Orientation.Horizontal,
      Spacing = 0,
    };
    group.AddChild(mainButton);

    Button arrow = GumUiFactory.CreateNarrowIconButton(GumIcons.Dropdown, arrowText, DropDownIconSize, DropDownIconPadding, ButtonScale);
    group.AddChild(arrow);

    toolbar.AddChild(group);
    return arrow;
  }

  /// <summary>
  /// Builds a hidden dropdown right under a button, left-aligned with it, and lets the button open and close it.
  /// </summary>
  /// <param name="button">Button; must have its final place in the Gum root.</param>
  /// <param name="panel">Dropdown, not built yet.</param>
  /// <param name="toolTip">The button's tooltip while the dropdown is closed; null for none.</param>
  private void AddDropDown(Button button, GumDropDownPanel panel, string? toolTip)
  {
    button.ToolTip = toolTip;
    panel.Build(button.Visual.AbsoluteLeft, Bottom + DropDownGap);
    button.Click += (_, _) => ToggleDropDown(button, panel);
    _dropDowns.Add((button, panel, toolTip));
  }

  /// <summary>
  /// Opens a dropdown and closes any other, or closes it when open.
  /// </summary>
  /// <param name="button">Button that opens it.</param>
  /// <param name="panel">Dropdown.</param>
  private void ToggleDropDown(Button button, GumDropDownPanel panel)
  {
    bool open = !panel.IsOpen;
    CloseDropDown();
    if (!open) return;
    button.ToolTip = null; // it would cover the dropdown; closing brings it back
    panel.Open();
  }

  /// <summary>
  /// Creates the entries of the debug overlay parts dropdown. They work whether the overlay is shown or not: the parts apply when
  /// it is turned on.
  /// </summary>
  /// <returns>Entries, from top to bottom.</returns>
  private GumCheckListPanel.Entry[] CreateDebugOverlayPartEntries() =>
  [
    new("Chunk borders", () => _levelReal.DebugOverlayParts.ChunkBorders,
        on => _levelReal.DebugOverlayParts = _levelReal.DebugOverlayParts with { ChunkBorders = on }),
    new("Areas", () => _levelReal.DebugOverlayParts.Areas,
        on => _levelReal.DebugOverlayParts = _levelReal.DebugOverlayParts with { Areas = on }),
    new("Reservations", () => _levelReal.DebugOverlayParts.Reservations,
        on => _levelReal.DebugOverlayParts = _levelReal.DebugOverlayParts with { Reservations = on }),
    new("Collisions", () => _levelReal.DebugOverlayParts.Collisions,
        on => _levelReal.DebugOverlayParts = _levelReal.DebugOverlayParts with { Collisions = on }),
    new("POIs", () => _levelReal.DebugOverlayParts.Pois,
        on => _levelReal.DebugOverlayParts = _levelReal.DebugOverlayParts with { Pois = on }),
  ];

  /// <summary>
  /// Creates the entries of the rendering effects dropdown. <see cref="RenderingEffects.NearLampShadowsFirst"/> and
  /// <see cref="RenderingEffects.LightProfiles"/> have none on purpose.
  /// </summary>
  /// <returns>Entries, from top to bottom.</returns>
  private GumCheckListPanel.Entry[] CreateEffectEntries() =>
  [
    new("Screen-space AO", () => _renderingEffects.Effects.ScreenSpaceAmbientOcclusion,
        on => _renderingEffects.Effects = _renderingEffects.Effects with { ScreenSpaceAmbientOcclusion = on }),
    new("Lens flare", () => _renderingEffects.Effects.LensFlare,
        on => _renderingEffects.Effects = _renderingEffects.Effects with { LensFlare = on }),
    new("Skylight probe", () => _renderingEffects.Effects.SkyLightProbe,
        on => _renderingEffects.Effects = _renderingEffects.Effects with { SkyLightProbe = on }),
  ];
}
