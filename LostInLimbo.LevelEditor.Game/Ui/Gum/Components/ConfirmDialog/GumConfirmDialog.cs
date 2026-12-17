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
/// The host routes keys: Esc calls <see cref="Cancel"/>, Enter calls <see cref="Confirm"/> (see <c>UiMain</c>).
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

  /// <summary>Horizontal spacing between the buttons, in pixels.</summary>
  private const float ButtonSpacing = 8;

  /// <summary>Width of each button, in pixels.</summary>
  private const float ButtonWidth = 110;

  /// <summary>Text of the cancelling button.</summary>
  private const string CancelText = "Cancel";

  /// <summary>Shared modal flag, set while the dialog is open.</summary>
  private readonly UiModalState _modalState;

  /// <summary>Title label; null until built.</summary>
  private Label? _title;

  /// <summary>Message label; null until built.</summary>
  private Label? _message;

  /// <summary>Confirming button; null until built.</summary>
  private Button? _confirmButton;

  /// <summary>Cancelling button, hidden for a notice; null until built.</summary>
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

    _title = GumUiFactory.CreateSectionLabel(string.Empty);
    stack.AddChild(_title);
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
      if (_message != null) _message.Text = State.Message;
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
