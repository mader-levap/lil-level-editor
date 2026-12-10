namespace LostInLimbo.LevelEditor.Services.Settings.Data;

/// <summary>
/// Three-component vector as saved in the settings file. Engine-free counterpart of Stride's <c>Vector3</c>, whose public
/// fields the JSON serializer would not write.
/// </summary>
/// <param name="X">X component.</param>
/// <param name="Y">Y component.</param>
/// <param name="Z">Z component.</param>
public sealed record DatVector3(float X, float Y, float Z);
