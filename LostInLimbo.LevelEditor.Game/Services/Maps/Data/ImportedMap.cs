using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Services.Maps.Data;

/// <summary>
/// A map read from a map file, with what the library's validators said about it.
/// </summary>
/// <remarks>The file holds no seed, properties or configuration, so a loaded map has none.</remarks>
/// <param name="FilePath">Full path of the file.</param>
/// <param name="World">World read from the file; shared, so treat it as read-only.</param>
/// <param name="Issues">Validation issues, graph first; empty when there are none.</param>
public sealed record ImportedMap(string FilePath, LilWorld World, IReadOnlyList<LilIssue> Issues);
