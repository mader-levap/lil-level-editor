using LostInLimbo.LevelEditor.Services.Options.Data;

namespace LostInLimbo.LevelEditor.Tests.Services.Options.Data;

/// <summary>
/// Headless tests for <see cref="DatControlsOptions"/> (defaults and value limits).
/// </summary>
public sealed class DatControlsOptionsTests
{
  /// <summary>The default sensitivity keeps the camera's base speed on both axes.</summary>
  [Fact]
  public void Default_MouseSensitivity_IsOne()
  {
    // Arrange: Default options.
    DatControlsOptions options = DatControlsOptions.Default;

    // Assert: Both axes at 1.
    Assert.Equal(1f, options.MouseSensitivityX);
    Assert.Equal(1f, options.MouseSensitivityY);
  }

  /// <summary>Sanitized clamps values below the minimum and above the maximum.</summary>
  [Fact]
  public void Sanitized_OutOfRange_ClampsToLimits()
  {
    // Arrange: X below the minimum, Y above the maximum.
    var options = new DatControlsOptions { MouseSensitivityX = 0f, MouseSensitivityY = 3f };

    // Act: Sanitize.
    DatControlsOptions sanitized = options.Sanitized();

    // Assert: Clamped to the limits.
    Assert.Equal(DatControlsOptions.MinMouseSensitivity, sanitized.MouseSensitivityX);
    Assert.Equal(DatControlsOptions.MaxMouseSensitivity, sanitized.MouseSensitivityY);
  }

  /// <summary>Sanitized replaces non-finite values with the default.</summary>
  [Fact]
  public void Sanitized_NonFinite_UsesDefault()
  {
    // Arrange: Infinity and NaN.
    var options = new DatControlsOptions { MouseSensitivityX = float.PositiveInfinity, MouseSensitivityY = float.NaN };

    // Act: Sanitize.
    DatControlsOptions sanitized = options.Sanitized();

    // Assert: Defaults.
    Assert.Equal(DatControlsOptions.Default, sanitized);
  }

  /// <summary>Sanitized keeps values that are already valid.</summary>
  [Fact]
  public void Sanitized_ValidValues_Unchanged()
  {
    // Arrange: Values inside the range.
    var options = new DatControlsOptions { MouseSensitivityX = 0.5f, MouseSensitivityY = 1.75f };

    // Act: Sanitize.
    DatControlsOptions sanitized = options.Sanitized();

    // Assert: Same values.
    Assert.Equal(options, sanitized);
  }
}
