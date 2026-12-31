using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// What opens as one: a door's leaf or a window's casement, with its handle, or a moving part of an entity, such as the sliding door of a
/// shower or a drawer. Knows how far open it is and moves slowly to where it was told to. Engine-free; <see cref="LeafComponent"/> moves the
/// entity.
/// </summary>
public sealed class Leaf
{
  /// <summary>Time from closed to fully open, seconds.</summary>
  public const float SecondsToOpen = 0.8f;

  /// <summary>Where the current movement began.</summary>
  private float _from;

  /// <summary>How much of the current movement is done, 0 to 1.</summary>
  private float _done = 1.0f;

  /// <summary>
  /// Creates a closed one.
  /// </summary>
  /// <param name="owner">What it belongs to: <see cref="EnPieceSource.Opening"/> or <see cref="EnPieceSource.Entity"/>.</param>
  /// <param name="ownerId">Id of that door, window or entity in the map.</param>
  /// <param name="number">
  /// Its number there, from 1: see <see cref="OpeningLeaves"/> for doors and windows; for entities the place in the asset's list of moving parts.
  /// </param>
  /// <param name="motion">How it opens.</param>
  /// <exception cref="ArgumentNullException"><paramref name="motion"/> is null.</exception>
  /// <exception cref="ArgumentException">Nothing moves that way (<see cref="LeafMotion.Moves"/>), or the owner has no leaves.</exception>
  public Leaf(EnPieceSource owner, int ownerId, int number, LeafMotion motion)
  {
    ArgumentNullException.ThrowIfNull(motion);
    if (owner is not (EnPieceSource.Opening or EnPieceSource.Entity)) throw new ArgumentException($"A source of the kind {owner} has no leaves.", nameof(owner));
    if (!motion.Moves) throw new ArgumentException($"Nothing moves by {motion.OpenAngle} degrees and {motion.Slide} meters.", nameof(motion));
    Owner = owner;
    OwnerId = ownerId;
    Number = number;
    Motion = motion;
  }

  /// <summary>What it belongs to: an opening (door or window) or an entity.</summary>
  public EnPieceSource Owner { get; }

  /// <summary>Id of that opening or entity in the map. Both count for themselves.</summary>
  public int OwnerId { get; }

  /// <summary>Its number within the opening or entity, from 1.</summary>
  public int Number { get; }

  /// <summary>How it opens.</summary>
  public LeafMotion Motion { get; }

  /// <summary>How far open it is, 0 (closed) to 1.</summary>
  public float Openness { get; private set; }

  /// <summary>How far open it will be when it comes to rest.</summary>
  public float Target { get; private set; }

  /// <summary>Whether it is on its way.</summary>
  public bool IsMoving => _done < 1.0f;

  /// <summary>How it is turned away from closed, Stride axes of its parts.</summary>
  public Quaternion Turn => Motion.TurnAt(Openness);

  /// <summary>How far it has slid away from closed, meters, Stride axes that its parts have while closed.</summary>
  public Vector3 Offset => Motion.SlideAt(Openness);

  /// <summary>
  /// Tells it how far to open. It starts from where it is, also while it moves.
  /// </summary>
  /// <param name="openness">0 (closed) to 1.</param>
  /// <exception cref="ArgumentOutOfRangeException">It is no such number.</exception>
  public void MoveTo(float openness)
  {
    if (openness is not (>= 0.0f and <= 1.0f)) throw new ArgumentOutOfRangeException(nameof(openness), openness, "Must be from 0 to 1.");
    if (openness == Target) return;
    Target = openness;
    _from = Openness;
    _done = _from == openness ? 1.0f : 0.0f;
  }

  /// <summary>Closes it when it is open or opening at all, otherwise opens it fully.</summary>
  public void Toggle() => MoveTo(Target > 0.0f ? 0.0f : 1.0f);

  /// <summary>
  /// Lets time pass.
  /// </summary>
  /// <param name="seconds">Time since the last call.</param>
  /// <returns>Whether it moved.</returns>
  public bool Advance(float seconds)
  {
    if (!IsMoving) return false;
    _done = MathF.Min(_done + MathF.Max(seconds, 0.0f) / (SecondsToOpen * MathF.Abs(Target - _from)), 1.0f);
    // It gets going and comes to rest softly, and ends exactly where it should.
    Openness = IsMoving ? MathUtil.Lerp(_from, Target, MathUtil.SmoothStep(_done)) : Target;
    return true;
  }
}
