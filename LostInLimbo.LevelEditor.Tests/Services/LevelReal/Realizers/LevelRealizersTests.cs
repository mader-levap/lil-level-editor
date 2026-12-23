using LostInLimbo.LevelEditor.Services.LevelReal.General;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers;
using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.AdvPlaceholder;
using Stride.Core;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers;

/// <summary>
/// Tests for <see cref="LevelRealizers"/>.
/// </summary>
public sealed class LevelRealizersTests
{
  /// <summary>
  /// The advanced placeholder is the default, so it comes first.
  /// </summary>
  [Fact]
  public void CreateAll_FirstIsAdvancedPlaceholder()
  {
    // Act + Assert: The advanced placeholder.
    Assert.IsType<AdvPlaceholderRealizer>(LevelRealizers.CreateAll()[0]);
  }

  /// <summary>
  /// The service takes the list (it refuses blank and repeated names) and offers all of it.
  /// </summary>
  [Fact]
  public void CreateAll_AcceptedByService()
  {
    // Act
    using var service = new LevelRealService(new ServiceRegistry());

    // Assert: The same names, in order.
    Assert.Equal(LevelRealizers.CreateAll().Select(realizer => realizer.Name), service.RealizerNames);
  }
}
