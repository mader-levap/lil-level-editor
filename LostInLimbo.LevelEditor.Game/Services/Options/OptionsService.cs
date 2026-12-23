using System;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Services.Options;

/// <summary>
/// Interface for the user options service.
/// </summary>
public interface IOptionsService
{
  /// <summary>Options in effect; <see cref="DatOptions.Default"/> until options are applied.</summary>
  DatOptions Current { get; }

  /// <summary>Raised after <see cref="Apply"/> changed <see cref="Current"/>; the argument is the new value.</summary>
  event EventHandler<DatOptions>? Changed;

  /// <summary>
  /// Applies options: sanitizes them, makes them <see cref="Current"/> and raises <see cref="Changed"/>.
  /// The single entry point for applying options (Options panel, loading at startup, world inspection).
  /// </summary>
  /// <param name="options">Options to apply.</param>
  /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
  void Apply(DatOptions options);
}

/// <summary>
/// Holds the user options in effect. Consumers either read <see cref="Current"/> when they need a
/// value (for example the camera, every frame) or react to <see cref="Changed"/> for options that
/// must be pushed somewhere once.
/// </summary>
/// <remarks>Engine-free; saving and loading the options is not done here.</remarks>
public sealed class OptionsService : GameServiceBase, IOptionsService
{
  /// <inheritdoc />
  public DatOptions Current { get; private set; } = DatOptions.Default;

  /// <inheritdoc />
  public event EventHandler<DatOptions>? Changed;

  /// <inheritdoc />
  public void Apply(DatOptions options)
  {
    ArgumentNullException.ThrowIfNull(options);

    DatOptions sanitized = options.Sanitized();
    if (sanitized != options) Log.Warning("Some options were out of range and were corrected.");

    Current = sanitized;
    Changed?.Invoke(this, sanitized);
  }
}
