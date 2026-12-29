using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Sky;

/// <summary>
/// Tests for <see cref="SkyLightCalculation"/>. The light itself is tested in the library.
/// </summary>
public sealed class SkyLightCalculationTests
{
  /// <summary>Work that was handed over and waits to be done, with what to tell when it is.</summary>
  private readonly List<(Func<SkyLightResult> Work, TaskCompletionSource<SkyLightResult> Done)> _waiting = [];

  /// <summary>
  /// Makes a calculation whose work waits in <see cref="_waiting"/> for <see cref="Finish"/>.
  /// </summary>
  /// <returns>The calculation.</returns>
  private SkyLightCalculation Calculation() => new(work =>
  {
    var done = new TaskCompletionSource<SkyLightResult>();
    _waiting.Add((work, done));
    return done.Task;
  });

  /// <summary>
  /// Does work that waits.
  /// </summary>
  /// <param name="index">Which one, in the order it was started.</param>
  private void Finish(int index) => _waiting[index].Done.SetResult(_waiting[index].Work());

  /// <summary>
  /// Makes a level with one empty space.
  /// </summary>
  /// <param name="sizeX">Its size along X, in cells; the others are 1.</param>
  /// <returns>Its map.</returns>
  internal static LilMap Level(int sizeX)
  {
    var map = new LilMap();
    map.Spaces.Add(new LilSpace { Id = 1, Bounds = new LilBox(new LilPoint(0, 0, 0), new LilPoint(sizeX, 1, 1)) });
    return map;
  }

  /// <summary>
  /// A result is there once the work is done, and is given once.
  /// </summary>
  [Fact]
  public void TryTake_GivesResultOnceItIsThere()
  {
    // Arrange
    SkyLightCalculation calculation = Calculation();
    Assert.Null(calculation.TryTake());
    calculation.Start(Level(2));

    // Act + Assert: Not yet.
    Assert.Null(calculation.TryTake());

    // Act + Assert: There, then taken.
    Finish(0);
    SkyLightResult? result = calculation.TryTake();
    Assert.Equal(2, result?.Light?.Box.Size.X);
    Assert.Null(result?.Problem);
    Assert.Null(calculation.TryTake());
  }

  /// <summary>
  /// Only the level given last counts, whichever is done first.
  /// </summary>
  /// <param name="first">Which one is done first.</param>
  /// <param name="second">Which one is done second.</param>
  [Theory]
  [InlineData(0, 1)]
  [InlineData(1, 0)]
  public void Start_Again_OnlyNewLevelCounts(int first, int second)
  {
    // Arrange
    SkyLightCalculation calculation = Calculation();
    calculation.Start(Level(2));
    calculation.Start(Level(3));

    // Act: Collect what comes.
    var results = new List<SkyLightResult?>();
    Finish(first);
    results.Add(calculation.TryTake());
    Finish(second);
    results.Add(calculation.TryTake());

    // Assert
    Assert.Equal(3, Assert.Single(results.OfType<SkyLightResult>()).Light?.Box.Size.X);
  }

  /// <summary>
  /// Nothing comes after cancelling, and the work stops without a problem.
  /// </summary>
  [Fact]
  public async Task Cancel_GivesNothing()
  {
    // Arrange
    SkyLightCalculation calculation = Calculation();
    calculation.Start(Level(2));

    // Act
    calculation.Cancel();
    Finish(0);

    // Assert
    Assert.Null(calculation.TryTake());
    Assert.Equal(new SkyLightResult(null), await _waiting[0].Done.Task);
  }

  /// <summary>
  /// A level that is too long for a texture, or has too many cells, gets no light but the reason.
  /// </summary>
  /// <param name="x">Size along X.</param>
  /// <param name="y">Size along Y.</param>
  /// <param name="z">Size along Z.</param>
  [Theory]
  [InlineData(SkyLightCalculation.MaxCellsPerAxis + 1, 1, 1)]
  [InlineData(1, SkyLightCalculation.MaxCellsPerAxis + 1, 1)]
  [InlineData(1, 1, SkyLightCalculation.MaxCellsPerAxis + 1)]
  [InlineData(1000, 1000, 5)]
  public void Calculate_TooLarge_TellsWhy(int x, int y, int z)
  {
    // Arrange
    LilMap map = Level(1);
    map.Spaces[0].Bounds = new LilBox(new LilPoint(0, 0, 0), new LilPoint(x, y, z));

    // Act
    SkyLightResult result = SkyLightCalculation.Calculate(map);

    // Assert
    Assert.Null(result.Light);
    Assert.Contains($"{x} x {y} x {z}", result.Problem);
  }

  /// <summary>
  /// The longest level that fits is calculated.
  /// </summary>
  [Fact]
  public void Calculate_JustFits_HasLight() =>
    Assert.NotNull(SkyLightCalculation.Calculate(Level(SkyLightCalculation.MaxCellsPerAxis)).Light);

  /// <summary>
  /// Removed spaces don't count: the first other one does. Without any there is neither light nor a problem.
  /// </summary>
  [Fact]
  public void Calculate_SkipsRemovedSpaces()
  {
    // Arrange
    LilMap map = Level(2);
    map.Spaces[0].Removed = true;

    // Act + Assert: None left.
    Assert.Equal(new SkyLightResult(null), SkyLightCalculation.Calculate(map));

    // Act + Assert: Another one.
    map.Spaces.Add(new LilSpace { Id = 2, Bounds = new LilBox(new LilPoint(0, 0, 0), new LilPoint(5, 1, 1)) });
    Assert.Equal(5, SkyLightCalculation.Calculate(map).Light?.Box.Size.X);
  }

  /// <summary>
  /// The real thread pool is used by default.
  /// </summary>
  [Fact]
  public async Task Start_Default_CalculatesOnThreadPool()
  {
    // Arrange
    var calculation = new SkyLightCalculation();

    // Act: Ask until it is there, at most 10 s.
    calculation.Start(Level(2));
    SkyLightResult? result = null;
    for (int tries = 0; result == null && tries < 1000; tries++)
    {
      await Task.Delay(10);
      result = calculation.TryTake();
    }

    // Assert
    Assert.NotNull(result?.Light);
  }
}
