using System;
using System.Collections.Generic;
using System.Numerics;
using Gum;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;
using RenderingLibrary.Graphics;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.VerticalSlider;

/// <summary>
/// Reusable vertical slider over whole numbers, the highest at the top: a track with a triangle that points to the current number on
/// the scale beside it. The user drags the triangle or clicks anywhere on the slider.
/// </summary>
/// <remarks>
/// Gum's own slider can't be vertical: its orientation has no effect. Callers add <see cref="Root"/> to a parent and call
/// <see cref="Update"/> every frame while it is visible, and <see cref="Release"/> when it isn't. The height follows the number of steps
/// and the space there is (<see cref="VerticalSliderLayout"/>).
/// </remarks>
public sealed class GumVerticalSlider
{
  /// <summary>Width of the slider with its scale, pixels.</summary>
  public const float Width = 72;

  /// <summary>Space above the highest and below the lowest line, pixels: room for half a text and half a triangle.</summary>
  private const float Padding = 14;

  /// <summary>Radius of the panel's corners, pixels.</summary>
  private const float CornerRadius = 4;

  /// <summary>Left edge and width of the track, pixels.</summary>
  private const float TrackLeft = 13, TrackWidth = 4;

  /// <summary>Left edge, width and height of the triangle, pixels. It covers the track, and its tip almost touches the lines.</summary>
  private const float ThumbLeft = 8, ThumbWidth = 14, ThumbHeight = 16;

  /// <summary>Left edge of the lines, their width with and without a text, and their thickness, pixels.</summary>
  private const float LineLeft = 24, TextLineWidth = 10, LineWidth = 6, LineThickness = 1;

  /// <summary>Left edge of the texts, pixels.</summary>
  private const float TextLeft = 39;

  /// <summary>Gives the text of a number.</summary>
  private readonly Func<int, string> _textOf;

  /// <summary>Told when the user moves the slider to another number.</summary>
  private readonly Action<int> _moved;

  /// <summary>Follows the pointer.</summary>
  private readonly VerticalSliderDrag _drag = new();

  /// <summary>Lines of the scale; those not needed are hidden.</summary>
  private readonly List<RectangleRuntime> _lines = [];

  /// <summary>Texts of the scale; those not needed are hidden.</summary>
  private readonly List<Label> _texts = [];

  /// <summary>Track; null until built.</summary>
  private RectangleRuntime? _track;

  /// <summary>Triangle; null until built.</summary>
  private PolygonRuntime? _thumb;

  /// <summary>Container of lines and texts; null until built.</summary>
  private ContainerRuntime? _scale;

  /// <summary>What is shown; null before the first update.</summary>
  private (VerticalSliderLayout Layout, int Value)? _shown;

  /// <summary>
  /// Creates the slider. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="textOf">Gives the text of a number, always the same one.</param>
  /// <param name="moved">Called when the user moves the slider to another number.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public GumVerticalSlider(Func<int, string> textOf, Action<int> moved)
  {
    _textOf = textOf ?? throw new ArgumentNullException(nameof(textOf));
    _moved = moved ?? throw new ArgumentNullException(nameof(moved));
  }

  /// <summary>Root container; null until <see cref="Build"/> is called.</summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>
  /// Builds the visuals.
  /// </summary>
  /// <returns><see cref="Root"/>, to be added to a parent and positioned by the caller.</returns>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The slider was already built.</exception>
  public ContainerRuntime Build()
  {
    if (Root != null) throw new InvalidOperationException("Vertical slider was already built.");
    EditorPalette palette = EditorTheme.Palette;

    ContainerRuntime root = GumUiFactory.CreateRoundedPanel(CornerRadius);
    root.Width = Width;
    root.WidthUnits = DimensionUnitType.Absolute;
    root.HeightUnits = DimensionUnitType.Absolute;

    _track = new RectangleRuntime
    {
      X = TrackLeft, Y = Padding, Width = TrackWidth, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute,
    };
    GumUiFactory.ApplyColor(_track, palette.Primary);
    root.AddChild(_track);

    // Without events, so that the pointer is always over the root itself.
    _scale = new ContainerRuntime { HasEvents = false };
    _scale.Dock(Dock.Fill);
    root.AddChild(_scale);

    _thumb = new PolygonRuntime
    {
      X = ThumbLeft, Width = ThumbWidth, WidthUnits = DimensionUnitType.Absolute, Height = ThumbHeight, HeightUnits = DimensionUnitType.Absolute,
    };
    _thumb.SetPoints([Vector2.Zero, new Vector2(ThumbWidth, ThumbHeight / 2), new Vector2(0, ThumbHeight)]);
    GumUiFactory.ApplyColor(_thumb, palette.TextPrimary);
    root.AddChild(_thumb);

    Root = root;
    return root;
  }

  /// <summary>
  /// Shows a number and handles the pointer. Call every frame while visible; cheap while nothing changes.
  /// </summary>
  /// <param name="minimum">Lowest number.</param>
  /// <param name="maximum">Highest number; at least <paramref name="minimum"/>.</param>
  /// <param name="value">Current number.</param>
  /// <param name="availableHeight">Greatest height of the slider, pixels.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="maximum"/> is below <paramref name="minimum"/>.</exception>
  public void Update(int minimum, int maximum, int value, float availableHeight)
  {
    if (Root == null) return;
    var layout = new VerticalSliderLayout(minimum, maximum, availableHeight - 2 * Padding);
    if (_shown != (layout, value)) Show(layout, value);

    ICursor? cursor = GumService.Default.Cursor;
    if (cursor == null) return;
    float pointer = cursor.YRespectingGumZoomAndBounds() - Root.AbsoluteTop - Padding;
    int moved = _drag.Update(layout, value, pointer, cursor.PrimaryPush && cursor.VisualOver == Root, cursor.PrimaryDown, ThumbHeight);
    if (moved != value) _moved(moved);
  }

  /// <summary>Lets go of the triangle. Call when the slider is hidden, so it doesn't follow the pointer when shown again.</summary>
  public void Release() => _drag.Cancel();

  /// <summary>
  /// Puts everything in place.
  /// </summary>
  /// <param name="layout">Layout.</param>
  /// <param name="value">Current number.</param>
  private void Show(VerticalSliderLayout layout, int value)
  {
    if (Root == null || _track == null || _thumb == null || _scale == null) return;
    _shown = (layout, value);
    EditorPalette palette = EditorTheme.Palette;

    Root.Height = MathF.Round(layout.Length) + 2 * Padding;
    _track.Height = MathF.Round(layout.Length);
    _thumb.Y = PixelOf(layout, value) - ThumbHeight / 2;

    IReadOnlyList<int> texts = layout.Texts(value);
    var written = new HashSet<int>(texts);
    IReadOnlyList<int> lines = layout.Lines();
    for (int i = 0; i < Math.Max(lines.Count, _lines.Count); i++)
    {
      if (i == _lines.Count) _lines.Add(CreateLine(_scale, palette));
      _lines[i].Visible = i < lines.Count;
      if (i >= lines.Count) continue;
      _lines[i].Y = PixelOf(layout, lines[i]);
      _lines[i].Width = written.Contains(lines[i]) ? TextLineWidth : LineWidth;
    }
    for (int i = 0; i < Math.Max(texts.Count, _texts.Count); i++)
    {
      if (i == _texts.Count) _texts.Add(CreateText(_scale));
      _texts[i].IsVisible = i < texts.Count;
      if (i >= texts.Count) continue;
      _texts[i].Text = _textOf(texts[i]);
      _texts[i].Y = PixelOf(layout, texts[i]);
      GumUiFactory.ApplyTextColor(_texts[i], i == 0 ? palette.TextPrimary : palette.TextMuted); // the current one comes first
    }
  }

  /// <summary>Gets where a number is below the top of <see cref="Root"/>, in whole pixels so that lines stay sharp.</summary>
  private static float PixelOf(VerticalSliderLayout layout, int value) => MathF.Round(Padding + layout.PositionOf(value));

  /// <summary>Creates a line of the scale.</summary>
  private static RectangleRuntime CreateLine(ContainerRuntime scale, EditorPalette palette)
  {
    var line = new RectangleRuntime { X = LineLeft, WidthUnits = DimensionUnitType.Absolute, Height = LineThickness, HeightUnits = DimensionUnitType.Absolute };
    GumUiFactory.ApplyColor(line, palette.TextMuted);
    scale.AddChild(line);
    return line;
  }

  /// <summary>Creates a text of the scale, whose middle is at its Y.</summary>
  private static Label CreateText(ContainerRuntime scale)
  {
    Label text = GumUiFactory.CreateLabel(string.Empty, EditorTheme.Palette.TextMuted);
    text.X = TextLeft;
    text.Visual.YOrigin = VerticalAlignment.Center;
    text.Visual.HasEvents = false;
    scale.AddChild(text);
    return text;
  }
}
