using System;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// Identifies the object a track animates. Only a description: the player resolves it to an entity when playback starts.
/// </summary>
public sealed record MchTarget
{
  /// <summary>The scene's main camera.</summary>
  public static MchTarget MainCamera { get; } = new(EnMchTargetKind.MainCamera, null);

  /// <summary>
  /// Initializes a new instance of the <see cref="MchTarget"/> class.
  /// </summary>
  /// <param name="kind">How the object is found.</param>
  /// <param name="entityName">Entity name; required for <see cref="EnMchTargetKind.EntityByName"/>, ignored otherwise.</param>
  /// <exception cref="ArgumentException">The name is missing for <see cref="EnMchTargetKind.EntityByName"/>, or the kind is unknown.</exception>
  private MchTarget(EnMchTargetKind kind, string? entityName)
  {
    if (!Enum.IsDefined(kind)) throw new ArgumentException($"Unknown target kind {kind}.", nameof(kind));
    if (kind == EnMchTargetKind.EntityByName && string.IsNullOrWhiteSpace(entityName))
      throw new ArgumentException("An entity target needs an entity name.", nameof(entityName));

    Kind = kind;
    EntityName = kind == EnMchTargetKind.EntityByName ? entityName : null;
  }

  /// <summary>Gets how the object is found.</summary>
  public EnMchTargetKind Kind { get; }

  /// <summary>Gets the entity name for <see cref="EnMchTargetKind.EntityByName"/>; null for other kinds.</summary>
  public string? EntityName { get; }

  /// <summary>
  /// Creates a target that is the first entity of the running scene with the given name.
  /// </summary>
  /// <param name="entityName">Entity name.</param>
  /// <returns>The target.</returns>
  /// <exception cref="ArgumentException">The name is empty.</exception>
  public static MchTarget Entity(string entityName) => new(EnMchTargetKind.EntityByName, entityName);

  /// <summary>Returns a short description for logs.</summary>
  /// <returns>"main camera" or "entity '&lt;name&gt;'".</returns>
  public override string ToString() => Kind == EnMchTargetKind.MainCamera ? "main camera" : $"entity '{EntityName}'";
}
