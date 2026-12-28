using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Services.LevelReal.Conversion;

/// <summary>
/// Knows which edges of walls are drawn by pieces of their own: where one can be seen, for example on top of a low wall, the map has
/// a half panel lying across the wall for each half of its thickness. Engine-free, immutable.
/// </summary>
/// <remarks>
/// It looks at all pieces of the map: such a half panel may lie in another chunk than its wall, above or beside it. It has the same
/// source as the wall piece, and covers the whole length of its edge.
/// </remarks>
public sealed class DrawnEdges
{
  /// <summary>Steps per meter in which positions are compared: they are computed in different ways and may differ by rounding.</summary>
  private const float StepsPerMeter = 1000.0f;

  /// <summary>The edges.</summary>
  private readonly HashSet<Edge> _edges = [];

  /// <summary>
  /// Looks through the pieces of a map once.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="catalog">Catalog of its world; null when it has none, so that no edge is known.</param>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public DrawnEdges(LilMap map, ThmCatalog? catalog)
  {
    ArgumentNullException.ThrowIfNull(map);
    if (catalog == null) return;
    // By index of the key: few keys, many pieces.
    var isHalfPanel = new bool[map.Strings.Count];
    for (int index = 0; index < isHalfPanel.Length; index++)
      isHalfPanel[index] = catalog.Assets.Assets.TryGetValue(map.Strings[index], out ThmAsset? asset) && asset.Kind == EnThmAssetKind.HalfPanel;

    foreach (LilPiece piece in map.Pieces)
    {
      if (piece.AssetKey < 0 || piece.AssetKey >= isHalfPanel.Length || !isHalfPanel[piece.AssetKey] || WallOf(map, piece) is not { } wall) continue;
      NumVector3 normal = NumVector3.Transform(NumVector3.UnitY, piece.Rotation);
      if (MathF.Abs(Component(normal, wall.Axis)) > 0.5f) continue; // along the wall: its surface
      NumVector3 center = piece.Position + NumVector3.Transform(new NumVector3(piece.Scale.X, 0.0f, piece.Scale.Z) / 2.0f, piece.Rotation);
      _edges.Add(EdgeAt(piece, normal, center, Component(center, wall.Axis) > wall.Plane));
    }
  }

  /// <summary>
  /// Whether one half of an edge is drawn.
  /// </summary>
  /// <param name="piece">The wall piece.</param>
  /// <param name="normal">Where the edge faces: along an axis, library frame.</param>
  /// <param name="point">Any point on the plane of the edge, library frame.</param>
  /// <param name="isPlusHalf">Which half of the wall's thickness: beyond the plane of its faces toward plus, or toward minus.</param>
  /// <returns>True when it is.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="piece"/> is null.</exception>
  public bool Contains(LilPiece piece, NumVector3 normal, NumVector3 point, bool isPlusHalf)
  {
    ArgumentNullException.ThrowIfNull(piece);
    return _edges.Contains(EdgeAt(piece, normal, point, isPlusHalf));
  }

  /// <summary>
  /// Finds the chunks with pieces whose edges were drawn before and aren't now, or the other way around.
  /// </summary>
  /// <param name="map">The map as it is now.</param>
  /// <param name="before">Its edges before.</param>
  /// <returns>Chunks, in no particular order.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public IReadOnlyCollection<SpaceChunk> ChunksChangedSince(LilMap map, DrawnEdges before)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(before);
    var chunks = new HashSet<SpaceChunk>();
    var changed = new HashSet<Edge>(_edges);
    changed.SymmetricExceptWith(before._edges);
    if (changed.Count == 0) return chunks;

    var sources = new HashSet<(int, LilPieceSource)>();
    foreach (Edge edge in changed) sources.Add((edge.SpaceId, edge.Source));
    foreach (LilPiece piece in map.Pieces)
    {
      if (sources.Contains((piece.SpaceId, piece.Source))) chunks.Add(new SpaceChunk(piece.SpaceId, PieceGrouping.ChunkOf(piece)));
    }
    return chunks;
  }

  /// <summary>
  /// Finds the faces of the wall a piece belongs to.
  /// </summary>
  /// <param name="map">The map holding the piece.</param>
  /// <param name="piece">The piece.</param>
  /// <returns>The faces, or those of the opening it was made for; null when it has neither, or the map has no such opening.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static LilFaceRect? WallOf(LilMap map, LilPiece piece)
  {
    ArgumentNullException.ThrowIfNull(map);
    ArgumentNullException.ThrowIfNull(piece);
    return piece.Source.Kind switch
    {
      EnPieceSource.Faces => piece.Source.Rect,
      EnPieceSource.Opening when piece.Source.Id >= 1 && piece.Source.Id <= map.Openings.Count => map.Openings[piece.Source.Id - 1].Rect,
      _ => null,
    };
  }

  /// <summary>Gets the component of a vector along an axis.</summary>
  /// <param name="vector">The vector, library frame.</param>
  /// <param name="axis">The axis.</param>
  /// <returns>The component.</returns>
  public static float Component(NumVector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>Describes the edge of a piece.</summary>
  private static Edge EdgeAt(LilPiece piece, NumVector3 normal, NumVector3 point, bool isPlusHalf)
  {
    EnDimension axis = MathF.Abs(normal.X) > 0.5f ? EnDimension.X : MathF.Abs(normal.Y) > 0.5f ? EnDimension.Y : EnDimension.Z;
    return new Edge(piece.SpaceId, piece.Source, axis, Component(normal, axis) > 0.0f, MathF.Round(Component(point, axis) * StepsPerMeter), isPlusHalf);
  }

  /// <summary>
  /// One half of an edge of a wall piece.
  /// </summary>
  /// <param name="SpaceId">Id of the piece's space.</param>
  /// <param name="Source">Its source.</param>
  /// <param name="Axis">Axis along which the edge faces.</param>
  /// <param name="IsTowardPlus">Whether it faces toward plus.</param>
  /// <param name="At">Its position on that axis, in <see cref="StepsPerMeter"/>.</param>
  /// <param name="IsPlusHalf">Which half of the wall's thickness.</param>
  private readonly record struct Edge(int SpaceId, LilPieceSource Source, EnDimension Axis, bool IsTowardPlus, float At, bool IsPlusHalf);
}
