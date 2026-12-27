using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Rooms made by the generator, for tests that check a rule on many pieces instead of a stored result.
/// </summary>
internal static class GeneratedRooms
{
  /// <summary>Longest wait for one generation step.</summary>
  private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);

  /// <summary>
  /// Generates a room step by step.
  /// </summary>
  /// <param name="seed">Seed.</param>
  /// <param name="catalog">Theme catalog; null for the editor's placeholder catalog.</param>
  /// <param name="start">What the map starts with; null for the library's default.</param>
  /// <returns>The world after every step that has pieces.</returns>
  public static IEnumerable<LilWorld> Steps(string seed, ThmCatalog? catalog = null, CnfMapStart? start = null)
  {
    LevelGenService service = TestLevelGenServices.Create(catalog ?? TestCatalogs.Placeholder());
    do
    {
      Assert.True(service.Step(PropMain.Default with { TextSeed = seed }, new LevelGenConfigOverrides(Start: start)), $"The step did not start: {service.StartProblem}");
      var clock = Stopwatch.StartNew();
      while (service.Status().Result == EnGenResult.Running)
      {
        Assert.True(clock.Elapsed < StepTimeout, "The step did not end in time.");
        Thread.Sleep(1);
      }
      if (service.World() is { Map.Pieces.Count: > 0 } world) yield return world;
    }
    while (service.Status().Result == EnGenResult.Paused);
    Assert.Equal(EnGenResult.Finished, service.Status().Result);
  }
}
