using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Services.Maps.Data;

/// <summary>
/// A map read from a map file, with what the library's validators said about it.
/// </summary>
/// <remarks>
/// The world brings the properties and configuration it was generated from, unless it was not made by a generation run.
/// </remarks>
/// <param name="FilePath">Full path of the file.</param>
/// <param name="World">World read from the file; shared, so treat it as read-only.</param>
/// <param name="Issues">Validation issues of graph, map and theme catalog, in this order; empty when there are none.</param>
/// <param name="ContinueProblem">
/// Why generation of the world can't be continued, as a sentence from the library (also for a complete map); null when
/// it can.
/// </param>
public sealed record ImportedMap(string FilePath, LilWorld World, IReadOnlyList<LilIssue> Issues, string? ContinueProblem);
