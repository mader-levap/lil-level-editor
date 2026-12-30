using System;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using Stride.Core.Mathematics;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Objects;

/// <summary>
/// What turns on one hinge of a door or window: a door's leaf or a window's casement, with its handle. Knows how far open it is and moves
/// slowly to where it was told to. Engine-free; <see cref="LeafComponent"/> turns the entity.
/// </summary>
public sealed class Leaf
{
  /// <summary>Time from closed to fully open, seconds.</summary>
  public const float SecondsToOpen = 0.8f;

  /// <summary>Axis it turns about, in its own (library) axes.</summary>
  private readonly NumVector3 _axis;

  /// <summary>Where the current movement began.</summary>
  private float _from;

  /// <summary>How much of the current movement is done, 0 to 1.</summary>
  private float _done = 1.0f;

  /// <summary>
  /// Creates a closed one.
  /// </summary>
  /// <param name="openingId">Id of its door or window in the map.</param>
  /// <param name="number">Its number within the door or window, from 1 (see <see cref="OpeningLeaves"/>).</param>
  /// <param name="hinge">How it turns.</param>
  /// <exception cref="ArgumentNullException"><paramref name="hinge"/> is null.</exception>
  /// <exception cref="ArgumentException">The hinge can't turn anything (<see cref="OpeningLeaves.Turns"/>).</exception>
  public Leaf(int openingId, int number, ThmHinge hinge)
  {
    ArgumentNullException.ThrowIfNull(hinge);
    if (!OpeningLeaves.Turns(hinge)) throw new ArgumentException($"Nothing turns by {hinge.OpenAngle} degrees.", nameof(hinge));
    OpeningId = openingId;
    Number = number;
    OpenAngle = hinge.OpenAngle;
    _axis = hinge.Axis switch
    {
      EnDimension.X => NumVector3.UnitX,
      EnDimension.Y => NumVector3.UnitY,
      _ => NumVector3.UnitZ,
    };
  }

  /// <summary>Id of its door or window in the map.</summary>
  public int OpeningId { get; }

  /// <summary>Its number within the door or window, from 1.</summary>
  public int Number { get; }

  /// <summary>Angle from closed to fully open, degrees; the sign is the direction.</summary>
  public float OpenAngle { get; }

  /// <summary>How far open it is, 0 (closed) to 1.</summary>
  public float Openness { get; private set; }

  /// <summary>How far open it will be when it comes to rest.</summary>
  public float Target { get; private set; }

  /// <summary>Whether it is on its way.</summary>
  public bool IsMoving => _done < 1.0f;

  /// <summary>How it is turned away from closed, Stride axes of its parts.</summary>
  public Quaternion Turn =>
    LevelCoordinates.ToStrideRotation(NumQuaternion.CreateFromAxisAngle(_axis, MathUtil.DegreesToRadians(OpenAngle * Openness)));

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
