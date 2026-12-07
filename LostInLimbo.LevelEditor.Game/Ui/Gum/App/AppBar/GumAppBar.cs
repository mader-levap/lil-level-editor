using System;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Services.SystemInfo;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.AppBar;

/// <summary>
/// Gum app bar: a translucent full-width strip at the top of the window showing app name, author,
/// version and build type (colored) on the left, and the frame rate on the right.
/// </summary>
public sealed class GumAppBar
{
  /// <summary>Height of the app bar in pixels. Other UI starts below this inset.</summary>
  public const float Height = 28;

  /// <summary>Spacing between the left-hand labels, in pixels.</summary>
  private const float LabelSpacing = 10;

  /// <summary>System info source.</summary>
  private readonly ISystemInfoService _systemInfo;

  /// <summary>Frame rate label; null until <see cref="Build"/> is called.</summary>
  private Label? _fpsLabel;

  /// <summary>
  /// Creates the app bar. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="systemInfo">System info source.</param>
  /// <exception cref="ArgumentNullException"><paramref name="systemInfo"/> is null.</exception>
  public GumAppBar(ISystemInfoService systemInfo)
  {
    _systemInfo = systemInfo ?? throw new ArgumentNullException(nameof(systemInfo));
  }

  /// <summary>Root visual of the app bar; null until <see cref="Build"/> is called.</summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>
  /// Builds the app bar visuals and adds them to the Gum root.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The app bar was already built.</exception>
  public void Build()
  {
    if (Root != null) throw new InvalidOperationException("App bar was already built.");

    ContainerRuntime bar = GumUiFactory.CreatePanel();
    bar.X = 0;
    bar.Y = 0;
    bar.Width = 0;
    bar.WidthUnits = DimensionUnitType.RelativeToParent; // full window width
    bar.Height = Height;

    Label fpsLabel = GumUiFactory.CreateLabel(AppBarFpsFormat.Placeholder, EditorTheme.Palette.TextPrimary);
    fpsLabel.Anchor(Anchor.Right);
    fpsLabel.X = -GumUiFactory.TextMargin;

    bar.AddChild(CreateLeftGroup());
    bar.AddChild(fpsLabel);
    bar.AddToRoot();
    Root = bar;
    _fpsLabel = fpsLabel;
  }

  /// <summary>
  /// Shows a new frame rate measurement. Does nothing before <see cref="Build"/>.
  /// </summary>
  /// <param name="framesPerSecond">Frames per second.</param>
  /// <param name="timePerFrame">Average frame time.</param>
  public void UpdateFps(float framesPerSecond, TimeSpan timePerFrame)
  {
    if (_fpsLabel == null) return; // not built yet
    _fpsLabel.Text = AppBarFpsFormat.Format(framesPerSecond, timePerFrame);
  }

  /// <summary>
  /// Creates the left-aligned group with app name/author, version and build labels.
  /// </summary>
  /// <returns>Horizontal stack container.</returns>
  private ContainerRuntime CreateLeftGroup()
  {
    var group = new ContainerRuntime
    {
      ChildrenLayout = ChildrenLayout.LeftToRightStack,
      StackSpacing = LabelSpacing,
    };
    group.Anchor(Anchor.Left);
    group.X = GumUiFactory.TextMargin;
    group.Width = 0;
    group.WidthUnits = DimensionUnitType.RelativeToChildren;
    group.Height = 0;
    group.HeightUnits = DimensionUnitType.RelativeToParent;

    Label appLabel = GumUiFactory.CreateLabel($"{_systemInfo.GetName()} © by {_systemInfo.GetAuthor()}", EditorTheme.Palette.TextPrimary);
    appLabel.Anchor(Anchor.CenterVertically);
    group.AddChild(appLabel);

    Label versionLabel = GumUiFactory.CreateLabel($"v. {_systemInfo.GetVersion()}", EditorTheme.Palette.TextPrimary);
    versionLabel.Anchor(Anchor.CenterVertically);
    group.AddChild(versionLabel);

    var buildType = _systemInfo.GetBuild();
    Label buildLabel = GumUiFactory.CreateLabel(buildType.ToString(), EditorTheme.Palette.ForBuildType(buildType));
    buildLabel.Anchor(Anchor.CenterVertically);
    group.AddChild(buildLabel);

    return group;
  }
}
