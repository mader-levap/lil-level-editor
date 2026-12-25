using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelEditor.AssetGen.Checks;

/// <summary>
/// Result of the checks.
/// </summary>
/// <param name="Findings">What was found; empty when all is well.</param>
/// <param name="Models">A line about each model that was checked, for example its number of triangles.</param>
public sealed record CheckReport(IReadOnlyList<Finding> Findings, IReadOnlyList<string> Models)
{
  /// <summary>Whether something has to be corrected.</summary>
  public bool HasErrors => Findings.Any(finding => finding.IsError);
}
