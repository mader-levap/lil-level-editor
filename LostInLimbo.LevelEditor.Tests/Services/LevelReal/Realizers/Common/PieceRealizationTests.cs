using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.Common;

/// <summary>
/// Headless tests for <see cref="PieceRealization"/>.
/// </summary>
public sealed class PieceRealizationTests
{
  /// <summary>
  /// Each factory sets its outcome and only its own detail.
  /// </summary>
  [Fact]
  public void Factories_SetOutcomeAndDetail()
  {
    // Act
    PieceRealization drawn = PieceRealization.Drawn("face");
    PieceRealization broken = PieceRealization.Broken("no face");

    // Assert: Drawn carries the kind, broken the problem, unknown neither.
    Assert.Equal(new PieceRealization(EnPieceOutcome.Drawn, "face", null), drawn);
    Assert.Equal(new PieceRealization(EnPieceOutcome.Broken, null, "no face"), broken);
    Assert.Equal(new PieceRealization(EnPieceOutcome.Unknown, null, null), PieceRealization.Unknown);
  }

  /// <summary>
  /// A blank kind or problem is rejected.
  /// </summary>
  [Fact]
  public void Factories_Blank_Throw()
  {
    // Act + Assert: Blank details are invalid.
    Assert.Throws<ArgumentException>(() => PieceRealization.Drawn(" "));
    Assert.Throws<ArgumentException>(() => PieceRealization.Broken(""));
  }
}
