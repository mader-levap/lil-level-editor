using System;
using Gum;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.GueDeriving;
using Gum.Wireframe;
using LostInLimbo.LevelEditor.Ui.Gum.Common;
using LostInLimbo.LevelEditor.Ui.Gum.Theme;

namespace LostInLimbo.LevelEditor.Ui.Gum.Components.ConfirmDialog;

/// <summary>
/// Gum yes/no confirmation dialog: a solid card centered over a dimmed full-window backdrop, showing a
/// <see cref="ConfirmDialogState"/>. Modal like the main menu: while open it sits in Gum's <c>ModalRoot</c> (no other
/// Gum UI receives events) and sets <see cref="UiModalState.IsOpen"/> (the camera and hotkeys ignore input).
/// </summary>
/// <remarks>
/// The host routes keys: Esc calls <see cref="Cancel"/>, Enter calls <see cref="Confirm"/> (see <c>UiKeyboardHandler</c>).
/// </remarks>
public sealed class GumConfirmDialog
{
  /// <summary>Padding between the card edge and its content, in pixels.</summary>
  private const float PanelPadding = 16;

  /// <summary>Corner radius of the card, in pixels.</summary>
  private const float PanelCornerRadius = 8;

  /// <summary>Vertical spacing between title, message and buttons, in pixels.</summary>
  private const float ItemSpacing = 12;

  /// <summary>Width of the message (it wraps), in pixels.</summary>
  private const float MessageWidth = 360;

  /// <summary>Width of a wide message (<see cref="EnDialogWidth.Wide"/>), in pixels.</summary>
  private const float WideMessageWidth = 700;

  /// <summary>Horizontal spacing between the icon and the title, in pixels.</summary>
  private const float IconSpacing = 6;

  /// <summary>Warning triangle (U+26A0; the Inter font has it).</summary>
  private const string WarningGlyph = "\u26A0";

  /// <summary>
  /// Information emoji: U+2139 with the emoji presentation selector (U+FE0F), drawn with
  /// <see cref="EditorFonts.EmojiFamilyName"/> in its own colors, as Inter has no such sign.
  /// </summary>
  private const string InformationGlyph = "\u2139\uFE0F";

  /// <summary>Horizontal spacing between the buttons, in pixels.</summary>
  private const float ButtonSpacing = 8;

  /// <summary>Width of each button, in pixels.</summary>
  private const float ButtonWidth = 110;

  /// <summary>Text of the canceling button.</summary>
  private const string CancelText = "Cancel";

  /// <summary>Shared modal flag, set while the dialog is open.</summary>
  private readonly UiModalState _modalState;

  /// <summary>Title label; null until built.</summary>
  private Label? _title;

  /// <summary>Icon before the title; null until built.</summary>
  private Label? _icon;

  /// <summary>Message label; null until built.</summary>
  private Label? _message;

  /// <summary>Confirming button; null until built.</summary>
  private Button? _confirmButton;

  /// <summary>Canceling button, hidden for a notice; null until built.</summary>
  private Button? _cancelButton;

  /// <summary>
  /// Creates the dialog. Call <see cref="Build"/> to create its visuals.
  /// </summary>
  /// <param name="modalState">Shared modal flag, set while the dialog is open.</param>
  /// <exception cref="ArgumentNullException"><paramref name="modalState"/> is null.</exception>
  public GumConfirmDialog(UiModalState modalState)
  {
    _modalState = modalState ?? throw new ArgumentNullException(nameof(modalState));
    State.Changed += (_, _) => Sync();
  }

  /// <summary>Gets the dialog state (open, question, action).</summary>
  public ConfirmDialogState State { get; } = new();

  /// <summary>Gets whether the dialog is open.</summary>
  public bool IsOpen => State.IsOpen;

  /// <summary>Root visual (backdrop with the card); null until built. Attached to Gum's modal root only while open.</summary>
  public ContainerRuntime? Root { get; private set; }

  /// <summary>
  /// Builds the dialog visuals. The dialog starts closed; nothing is added to Gum yet.
  /// </summary>
  /// <remarks>Call only after <c>GumService.Default.Initialize</c> has returned.</remarks>
  /// <exception cref="InvalidOperationException">The dialog was already built.</exception>
  public void Build()
  {
    if (Root != null) throw new InvalidOperationException("Confirm dialog was already built.");

    // Full-window backdrop: dims the UI behind and, with HasEvents, keeps the pointer "over UI" everywhere.
    var root = new ContainerRuntime { HasEvents = true };
    root.Dock(Dock.Fill);

    var backdrop = new RectangleRuntime();
    backdrop.Dock(Dock.Fill);
    GumUiFactory.ApplyColor(backdrop, EditorTheme.Palette.ModalBackdrop);
    root.AddChild(backdrop);

    ContainerRuntime card = GumUiFactory.CreateRoundedPanel(PanelCornerRadius, solid: true);
    card.Anchor(Anchor.Center);
    card.Width = PanelPadding; // right padding added to the children's extent
    card.WidthUnits = DimensionUnitType.RelativeToChildren;
    card.Height = PanelPadding; // bottom padding added to the children's extent
    card.HeightUnits = DimensionUnitType.RelativeToChildren;

    var stack = new StackPanel
    {
      Orientation = Orientation.Vertical,
      X = PanelPadding,
      Y = PanelPadding,
      Spacing = ItemSpacing,
    };

    var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = IconSpacing };
    titleRow.Anchor(Anchor.CenterHorizontally); // icon and title centered over the message
    _icon = GumUiFactory.CreateSectionLabel(string.Empty);
    _icon.Anchor(Anchor.CenterVertically);
    titleRow.AddChild(_icon);
    _title = GumUiFactory.CreateSectionLabel(string.Empty);
    _title.Anchor(Anchor.CenterVertically);
    titleRow.AddChild(_title);
    stack.AddChild(titleRow);
    _message = GumUiFactory.CreateWrappedLabel(string.Empty, EditorTheme.Palette.TextPrimary, MessageWidth);
    stack.AddChild(_message);

    var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = ButtonSpacing };
    buttons.Anchor(Anchor.TopRight); // right-aligned under the message
    _confirmButton = CreateButton(string.Empty, Confirm);
    buttons.AddChild(_confirmButton);
    _cancelButton = CreateButton(CancelText, Cancel);
    buttons.AddChild(_cancelButton);
    stack.AddChild(buttons);

    card.AddChild(stack);
    root.AddChild(card);
    Root = root;
  }

  /// <summary>
  /// Opens the dialog with a question (replacing an open one).
  /// </summary>
  /// <param name="title">Dialog title.</param>
  /// <param name="message">Question.</param>
  /// <param name="confirmText">Text of the confirming button.</param>
  /// <param name="onConfirm">Action run once when the user confirms.</param>
  public void Open(string title, string message, string confirmText, Action onConfirm) =>
    State.Open(title, message, confirmText, onConfirm);

  /// <summary>Confirms (button, Enter): closes the dialog and runs its action.</summary>
  public void Confirm() => State.Confirm();

  /// <summary>Cancels (button, Esc): closes the dialog.</summary>
  public void Cancel() => State.Cancel();

  /// <summary>
  /// Shows the state: texts, and whether the dialog is attached to Gum's modal root.
  /// </summary>
  private void Sync()
  {
    if (Root == null) return;

    if (State.IsOpen)
    {
      if (_title != null) _title.Text = State.Title;
      if (_icon != null) ShowIcon(_icon, State.Icon);
      if (_message != null)
      {
        _message.Width = State.Width == EnDialogWidth.Wide ? WideMessageWidth : MessageWidth;
        // The detail follows after a blank line, in a lighter color.
        _message.Text = State.Detail.Length == 0
          ? State.Message
          : State.Message + "\n\n" + DialogMarkup.Colored(State.Detail, EditorTheme.Palette.TextDetail);
      }
      if (_confirmButton != null) _confirmButton.Text = State.ConfirmText;
      if (_cancelButton != null) _cancelButton.IsVisible = State.HasCancel;
      if (Root.Parent == null) GumService.Default.ModalRoot.AddChild(Root);
      _modalState.Set(this, true);
    }
    else
    {
      Root.RemoveFromRoot();
      _modalState.Set(this, false);
    }
  }

  /// <summary>
  /// Shows the icon before the title: its glyph and color, or nothing.
  /// </summary>
  /// <param name="label">Icon label.</param>
  /// <param name="icon">Icon.</param>
  private static void ShowIcon(Label label, EnDialogIcon icon)
  {
    label.IsVisible = icon != EnDialogIcon.None;
    if (icon == EnDialogIcon.None) return;
    bool warning = icon == EnDialogIcon.Warning;
    label.Text = warning ? WarningGlyph : InformationGlyph;
    if (label.TextComponent is TextRuntime text) text.Font = warning ? EditorFonts.FamilyName : EditorFonts.EmojiFamilyName;
    // The emoji brings its own colors; white leaves them untinted.
    GumUiFactory.ApplyTextColor(label, warning ? EditorTheme.Palette.Warning : UiRgba.White);
  }

  /// <summary>
  /// Creates one dialog button with a fixed width.
  /// </summary>
  /// <param name="text">Button text.</param>
  /// <param name="onClick">Action run on click.</param>
  /// <returns>Button.</returns>
  private static Button CreateButton(string text, Action onClick)
  {
    var button = new Button
    {
      Text = text,
      Width = ButtonWidth,
      WidthUnits = DimensionUnitType.Absolute,
    };
    button.Click += (_, _) => onClick();
    return button;
  }
}
