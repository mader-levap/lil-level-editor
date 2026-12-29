using LostInLimbo.LevelEditor.Services.Lighting.Sky;
using LostInLimbo.LevelGen.Data.Result.Map;
using Stride.Core.Diagnostics;

namespace LostInLimbo.LevelEditor.Tests.Services.Lighting.Sky;

/// <summary>
/// Tests for <see cref="SkyLightService"/>, with work that is done when the test says so.
/// </summary>
public sealed class SkyLightServiceTests
{
  /// <summary>Light that was handed over, in order; null for free sky.</summary>
  private readonly List<LilSkyLight?> _lights = [];

  /// <summary>Finishes the work started last.</summary>
  private Action _finish = () => { };

  /// <summary>Service under test.</summary>
  private readonly SkyLightService _service;

  /// <summary>Creates the service.</summary>
  public SkyLightServiceTests() => _service = new SkyLightService(_lights.Add, new SkyLightCalculation(work =>
  {
    var done = new TaskCompletionSource<SkyLightResult>();
    _finish = () => done.SetResult(work());
    return done.Task;
  }));

  /// <summary>
  /// The light is handed over once it is there. Until then the old one stays, so a changed level doesn't flash.
  /// </summary>
  [Fact]
  public void Show_HandsLightOverWhenItIsThere()
  {
    // Act + Assert: Nothing yet.
    _service.Show(SkyLightCalculationTests.Level(2));
    _service.Update();
    Assert.Empty(_lights);

    // Act + Assert: There, and only once.
    _finish();
    _service.Update();
    _service.Update();
    Assert.Equal(2, Assert.Single(_lights)?.Box.Size.X);
  }

  /// <summary>
  /// After clearing there is free sky, also when the level's light gets done later.
  /// </summary>
  [Fact]
  public void Clear_FreeSkyAndNothingLater()
  {
    // Arrange
    _service.Show(SkyLightCalculationTests.Level(2));

    // Act
    _service.Clear();
    _finish();
    _service.Update();

    // Assert
    Assert.Null(Assert.Single(_lights));
  }

  /// <summary>
  /// A level that is too large gets free sky, not the light of the level before, and one warning.
  /// </summary>
  [Fact]
  public void Show_TooLarge_FreeSkyAndWarning()
  {
    // Arrange: Count this service's warnings.
    int warnings = 0;
    void OnLogged(ILogMessage message)
    {
      if (message.Module == nameof(SkyLightService) && message.Type == LogMessageType.Warning) warnings++;
    }
    GlobalLogger.GlobalMessageLogged += OnLogged;

    try
    {
      // Act
      _service.Show(SkyLightCalculationTests.Level(SkyLightCalculation.MaxCellsPerAxis + 1));
      _finish();
      _service.Update();
      _service.Update();
    }
    finally
    {
      GlobalLogger.GlobalMessageLogged -= OnLogged;
    }

    // Assert
    Assert.Null(Assert.Single(_lights));
    Assert.Equal(1, warnings);
  }
}
