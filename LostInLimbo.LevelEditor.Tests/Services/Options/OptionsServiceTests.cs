using LostInLimbo.LevelEditor.Services.Options;
using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Tests.Services.Options;

/// <summary>
/// Headless tests for <see cref="OptionsService"/> (the single apply entry point for user options).
/// </summary>
public sealed class OptionsServiceTests
{
  /// <summary>A new service holds the default options.</summary>
  [Fact]
  public void Current_NewService_IsDefault()
  {
    // Arrange: New service.
    var service = new OptionsService();

    // Assert: Default options.
    Assert.Equal(DatOptions.Default, service.Current);
  }

  /// <summary>Apply stores valid options and raises Changed once with them.</summary>
  [Fact]
  public void Apply_ValidOptions_StoresAndRaisesChangedOnce()
  {
    // Arrange: Service with a Changed recorder; valid options.
    var service = new OptionsService();
    var raised = new List<DatOptions>();
    service.Changed += (_, options) => raised.Add(options);
    DatOptions options = DatOptions.Default with { Controls = new DatControlsOptions { MouseSensitivityX = 1.5f, MouseSensitivityY = 0.5f } };

    // Act: Apply.
    service.Apply(options);

    // Assert: Stored and reported once.
    Assert.Equal(options, service.Current);
    Assert.Equal([options], raised);
  }

  /// <summary>Apply corrects out-of-range and non-finite values before storing them.</summary>
  [Fact]
  public void Apply_InvalidValues_StoresSanitizedOptions()
  {
    // Arrange: Service; one value above the maximum, one NaN.
    var service = new OptionsService();
    DatOptions options = DatOptions.Default with { Controls = new DatControlsOptions { MouseSensitivityX = 100f, MouseSensitivityY = float.NaN } };

    // Act: Apply.
    service.Apply(options);

    // Assert: Clamped to the maximum; NaN replaced with the default.
    Assert.Equal(DatControlsOptions.MaxMouseSensitivity, service.Current.Controls.MouseSensitivityX);
    Assert.Equal(DatControlsOptions.DefaultMouseSensitivity, service.Current.Controls.MouseSensitivityY);
  }

  /// <summary>Apply rejects null.</summary>
  [Fact]
  public void Apply_Null_Throws()
  {
    // Arrange: New service.
    var service = new OptionsService();

    // Act + Assert: Null is rejected (null! on purpose: the guard is what is tested).
    Assert.Throws<ArgumentNullException>(() => service.Apply(null!));
  }
}
