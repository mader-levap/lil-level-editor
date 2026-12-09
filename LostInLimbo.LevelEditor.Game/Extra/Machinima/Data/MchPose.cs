using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Extra.Machinima.Data;

/// <summary>
/// Position and rotation of one animated object at one moment, in world space.
/// </summary>
/// <param name="Position">World position.</param>
/// <param name="Rotation">World rotation (normalized).</param>
public readonly record struct MchPose(Vector3 Position, Quaternion Rotation);
