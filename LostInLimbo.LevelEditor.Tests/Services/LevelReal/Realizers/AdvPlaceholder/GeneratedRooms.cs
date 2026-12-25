using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// Rooms made by the generator, for tests that check a rule on many pieces instead of a stored result.
/// </summary>
internal static class GeneratedRooms
{
  /// <summary>Longest wait for one generation step.</summary>
  private static readonly TimeSpan StepTimeout = TimeSpan.FromSeconds(30);

  /// <summary>
  /// Generates a room step by step, with the editor's own catalog files: the library's debug catalog names no patterns.
  /// </summary>
  /// <param name="seed">Seed.</param>
  /// <returns>The world after every step that has pieces.</returns>
  public static IEnumerable<LilWorld> Steps(string seed)
  {
    var service = new LevelGenService(new CatalogLibrary(ThemeCatalogs.All, CatalogFiles.Load));
    do
    {
      Assert.True(service.Step(PropMain.Default with { TextSeed = seed }));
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
