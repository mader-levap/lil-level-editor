namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Rotation quaternion as saved in the settings file. Engine-free counterpart of Stride's <c>Quaternion</c>, whose public
/// fields the JSON serializer would not write.
/// </summary>
/// <param name="X">X component.</param>
/// <param name="Y">Y component.</param>
/// <param name="Z">Z component.</param>
/// <param name="W">W (scalar) component.</param>
public sealed record DatQuaternion(float X, float Y, float Z, float W);
