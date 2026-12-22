using System;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Common;

/// <summary>
/// What a realizer did with one piece.
/// </summary>
public enum EnPieceOutcome
{
  /// <summary>The piece was drawn.</summary>
  Drawn,

  /// <summary>The piece's key is known, but its data is broken: nothing was drawn, the problem is reported.</summary>
  Broken,

  /// <summary>The realizer does not know the piece's key: nothing was drawn, the service draws an error box.</summary>
  Unknown,
}

/// <summary>
/// Result of <see cref="ILevelRealizer.RealizePiece"/>. Engine-free. Create it with <see cref="Drawn"/>,
/// <see cref="Broken"/> or <see cref="Unknown"/>.
/// </summary>
/// <param name="Outcome">What happened.</param>
/// <param name="Kind">Kind of the drawn piece for the log (for example <c>face</c>); set only for <see cref="EnPieceOutcome.Drawn"/>.</param>
/// <param name="Problem">Why the piece is broken; set only for <see cref="EnPieceOutcome.Broken"/>.</param>
public sealed record PieceRealization(EnPieceOutcome Outcome, string? Kind, string? Problem)
{
  /// <summary>Result of a piece the realizer does not know.</summary>
  public static PieceRealization Unknown { get; } = new(EnPieceOutcome.Unknown, null, null);

  /// <summary>
  /// Result of a drawn piece.
  /// </summary>
  /// <param name="kind">Kind of the piece for the log (for example <c>face</c>); drawn pieces are counted by it.</param>
  /// <returns>The result.</returns>
  /// <exception cref="ArgumentException"><paramref name="kind"/> is null or blank.</exception>
  public static PieceRealization Drawn(string kind)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(kind);
    return new PieceRealization(EnPieceOutcome.Drawn, kind, null);
  }

  /// <summary>
  /// Result of a piece whose data is broken.
  /// </summary>
  /// <param name="problem">Why the piece cannot be drawn.</param>
  /// <returns>The result.</returns>
  /// <exception cref="ArgumentException"><paramref name="problem"/> is null or blank.</exception>
  public static PieceRealization Broken(string problem)
  {
    ArgumentException.ThrowIfNullOrWhiteSpace(problem);
    return new PieceRealization(EnPieceOutcome.Broken, null, problem);
  }
}
