using Stride.Core.Mathematics;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// One box to draw: a unit cube centered on <see cref="Center"/>, rotated and scaled. Stride coordinates.
/// </summary>
/// <param name="Center">Center, Stride coordinates.</param>
/// <param name="Rotation">Rotation, Stride frame.</param>
/// <param name="Scale">Size along the box's local axes, Stride frame.</param>
public sealed record LevelBox(Vector3 Center, Quaternion Rotation, Vector3 Scale);
