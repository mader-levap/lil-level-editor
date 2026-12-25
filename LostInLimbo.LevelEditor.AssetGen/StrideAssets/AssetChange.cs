using System;

namespace LostInLimbo.LevelEditor.AssetGen.StrideAssets;

/// <summary>
/// A file to write, worked out before anything is written.
/// </summary>
/// <param name="File">Full path.</param>
/// <param name="What">What changes, for example <c>created</c>.</param>
/// <param name="Content">Whole new content.</param>
public sealed record AssetChange(string File, string What, ReadOnlyMemory<byte> Content);
