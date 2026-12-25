namespace LostInLimbo.LevelEditor.AssetGen.Catalog;

/// <summary>
/// Color image of a slot's material.
/// </summary>
/// <param name="Slot">Name of the slot.</param>
/// <param name="File">Path of the image.</param>
/// <param name="IsTinted">Whether the slot's color tints it: that of a shared material yes, that of a single model no.</param>
public sealed record SlotImage(string Slot, string File, bool IsTinted);
