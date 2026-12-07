using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="FramingRequestCheck"/>.
/// </summary>
public sealed class FramingRequestCheckTests
{
  /// <summary>A request made by the Start with command version 5.</summary>
  private static readonly FramingRequest Request = new(EnCameraFraming.Always, 5);

  /// <summary>
  /// Without a request nothing is framed.
  /// </summary>
  [Fact]
  public void Decide_NoRequest_Wait()
  {
    // Act + Assert: Nothing to do.
    Assert.Equal(EnFramingDecision.Wait, FramingRequestCheck.Decide(null, 5));
  }

  /// <summary>
  /// The draw of the requesting run frames.
  /// </summary>
  [Fact]
  public void Decide_SameVersion_Frame()
  {
    // Act + Assert: Framed.
    Assert.Equal(EnFramingDecision.Frame, FramingRequestCheck.Decide(Request, 5));
  }

  /// <summary>
  /// A draw from a newer command (a Step after a run that ended without a world) drops the request: Steps never frame.
  /// </summary>
  [Fact]
  public void Decide_NewerVersion_Discard()
  {
    // Act + Assert: Dropped.
    Assert.Equal(EnFramingDecision.Discard, FramingRequestCheck.Decide(Request, 6));
  }

  /// <summary>
  /// A draw of an older world (before the Start was seen) keeps the request.
  /// </summary>
  [Fact]
  public void Decide_OlderVersion_Wait()
  {
    // Act + Assert: Still pending.
    Assert.Equal(EnFramingDecision.Wait, FramingRequestCheck.Decide(Request, 4));
  }
}
