using Stride.Engine;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Shell;

/// <summary>
/// Stands in for <c>RectangleInstances</c>, which needs a graphics device: owns nothing and counts how often it was freed.
/// </summary>
internal sealed class FakeInstances : InstancingUserBuffer, IDisposable
{
  /// <summary>How often <see cref="Dispose"/> ran.</summary>
  public int DisposeCount { get; private set; }

  /// <inheritdoc />
  public void Dispose() => DisposeCount++;
}
