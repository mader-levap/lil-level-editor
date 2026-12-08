using Gum.Forms.Controls;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Ui.Gum.App.Menu.Options;

/// <summary>
/// Options panel tab "Graphics": edits <see cref="DatOptions.Graphics"/>. Empty for now.
/// </summary>
public sealed class GumGraphicsOptionsTab : IOptionsTab
{
  /// <inheritdoc />
  public string Header => "Graphics";

  /// <inheritdoc />
  public FrameworkElement Build() => new StackPanel { Orientation = Orientation.Vertical };

  /// <inheritdoc />
  public void Load(DatOptions options)
  {
    // No controls yet.
  }

  /// <inheritdoc />
  public DatOptions Store(DatOptions options) => options; // no controls yet

  /// <inheritdoc />
  public void ReleaseInput()
  {
    // No controls yet.
  }
}
