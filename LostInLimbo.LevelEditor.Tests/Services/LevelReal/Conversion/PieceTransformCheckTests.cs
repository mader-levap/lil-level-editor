using System.Diagnostics;
using LostInLimbo.LevelEditor.Services.LevelGen;
using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Result.Map;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Conversion;

/// <summary>
/// Headless tests for <see cref="PieceTransformCheck"/>.
/// </summary>
public sealed class PieceTransformCheckTests
{
  /// <summary>
  /// Builds a piece with a transform.
  /// </summary>
  /// <param name="position">Position.</param>
  /// <param name="rotation">Rotation.</param>
  /// <returns>The piece.</returns>
  private static LilPiece Piece(NumVector3 position, NumQuaternion rotation) =>
    new() { Position = position, Rotation = rotation };

  /// <summary>
  /// A finite position with a unit rotation (or one within rounding of unit length) passes.
  /// </summary>
  [Fact]
  public void TryCheck_SoundTransform_Passes()
  {
    // Arrange: Identity, a general rotation, and one a little off unit length (library float drift).
    NumQuaternion general = NumQuaternion.CreateFromAxisAngle(NumVector3.Normalize(new NumVector3(1f, -2f, 3f)), 0.7f);
    NumQuaternion drifted = general * 1.0005f;

    // Act + Assert: All pass.
    Assert.True(PieceTransformCheck.TryCheck(Piece(new NumVector3(1f, 2f, 3f), NumQuaternion.Identity), out string? problem), problem);
    Assert.True(PieceTransformCheck.TryCheck(Piece(new NumVector3(-5f, 0f, 0.5f), general), out problem), problem);
    Assert.True(PieceTransformCheck.TryCheck(Piece(NumVector3.Zero, drifted), out problem), problem);
  }

  /// <summary>
  /// A NaN or infinite position is rejected.
  /// </summary>
  /// <param name="value">Bad coordinate.</param>
  [Theory]
  [InlineData(float.NaN)]
  [InlineData(float.PositiveInfinity)]
  [InlineData(float.NegativeInfinity)]
  public void TryCheck_BadPosition_Rejected(float value)
  {
    // Arrange
    LilPiece piece = Piece(new NumVector3(0f, value, 0f), NumQuaternion.Identity);

    // Act
    bool ok = PieceTransformCheck.TryCheck(piece, out string? problem);

    // Assert: Rejected with a reason that names the position.
    Assert.False(ok);
    Assert.Contains("position", problem);
  }

  /// <summary>
  /// A zero, non-finite or clearly non-unit rotation is rejected.
  /// </summary>
  /// <param name="x">Rotation X.</param>
  /// <param name="w">Rotation W.</param>
  [Theory]
  [InlineData(0f, 0f)]
  [InlineData(float.NaN, 1f)]
  [InlineData(0f, float.PositiveInfinity)]
  [InlineData(0f, 2f)]
  [InlineData(0f, 0.5f)]
  public void TryCheck_BadRotation_Rejected(float x, float w)
  {
    // Arrange
    LilPiece piece = Piece(NumVector3.Zero, new NumQuaternion(x, 0f, 0f, w));

    // Act
    bool ok = PieceTransformCheck.TryCheck(piece, out string? problem);

    // Assert: Rejected with a reason that names the rotation.
    Assert.False(ok);
    Assert.Contains("rotation", problem);
  }

  /// <summary>
  /// Every piece of really generated levels passes: the check never rejects sound data.
  /// </summary>
  /// <param name="seed">Text seed.</param>
  [Theory]
  [InlineData("1")]
  [InlineData("2")]
  [InlineData("transform check")]
  public void TryCheck_GeneratedLevel_AllPiecesPass(string seed)
  {
    // Arrange: Generate a whole level.
    var service = TestLevelGenServices.Create();
    Assert.True(service.Start(PropMain.Default with { TextSeed = seed }));
    var clock = Stopwatch.StartNew();
    while (service.Status().Result == EnGenResult.Running)
    {
      Assert.True(clock.Elapsed < TimeSpan.FromSeconds(60), "Generation did not end in time.");
      Thread.Sleep(1);
    }
    LilMap? map = service.World()?.Map;
    Assert.NotNull(map);
    Assert.NotEmpty(map.Pieces);

    // Act + Assert: No piece is rejected.
    foreach (LilPiece piece in map.Pieces)
    {
      Assert.True(PieceTransformCheck.TryCheck(piece, out string? problem), problem);
    }
  }
}
