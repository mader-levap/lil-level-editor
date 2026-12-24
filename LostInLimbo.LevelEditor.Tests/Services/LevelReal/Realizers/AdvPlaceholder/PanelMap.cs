using LostInLimbo.LevelEditor.Services.LevelReal.Realizers.Placeholder;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// A hand-made map with one space, to which wall panels and fillers are added like the library's realizer does.
/// </summary>
internal sealed class PanelMap
{
  /// <summary>Thickness of its walls, meters.</summary>
  public const float Thickness = 0.2f;

  /// <summary>Finish keys it knows.</summary>
  public const string Facade = "debug.fin.facade", Wallpaper = "debug.fin.wallpaper", Wood = "debug.fin.floor.wood", None = "";

  /// <summary>Its boundary type.</summary>
  private readonly ushort _wall;

  /// <summary>Id of its space.</summary>
  private readonly int _space;

  /// <summary>Creates it empty.</summary>
  public PanelMap()
  {
    Editor = new LevelMapEditor(new LilMap(), 1L);
    _space = Editor.AddSpace();
    _wall = Editor.AddBoundaryType(new LilBoundaryTypeSpec
    {
      Key = "test.wall", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight, Thickness = Thickness,
    });
  }

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor { get; }

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>The library's rotation of a panel on a face.</summary>
  public static NumQuaternion PanelRotation(EnDimension axis) => axis switch
  {
    EnDimension.X => NumQuaternion.CreateFromAxisAngle(NumVector3.UnitZ, MathF.PI / 2.0f),
    EnDimension.Y => NumQuaternion.Identity,
    _ => NumQuaternion.CreateFromAxisAngle(NumVector3.UnitX, -MathF.PI / 2.0f),
  };

  /// <summary>
  /// Adds a closed face and its panel.
  /// </summary>
  /// <param name="cell">Cell whose minimum side the face is.</param>
  /// <param name="axis">Normal of the face.</param>
  /// <param name="finishA">Finish of the side facing minus.</param>
  /// <param name="finishB">Finish of the side facing plus.</param>
  /// <param name="hidden">Hidden sides of the panel.</param>
  /// <param name="rotation">Rotation; null for the library's.</param>
  /// <returns>Index of the piece.</returns>
  public int AddPanel(LilPoint cell, EnDimension axis, string finishA, string finishB, EnPieceSides hidden = EnPieceSides.None, NumQuaternion? rotation = null)
  {
    var face = new LilFaceRef(cell, axis);
    Editor.SetFace(_space, face, new LilFace(_wall, Finish(finishA), Finish(finishB), 0));
    return Editor.AddPiece(new LilPieceSpec
    {
      Key = DebugAssetCatalog.WallKey, SpaceId = _space, Position = new NumVector3(cell.X, cell.Y, cell.Z), Rotation = rotation ?? PanelRotation(axis),
      Scale = NumVector3.One, Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(face), 0), HiddenSides = hidden,
    });
  }

  /// <summary>
  /// Adds a filler.
  /// </summary>
  /// <param name="min">Minimum corner, meters.</param>
  /// <param name="size">Size, meters.</param>
  /// <param name="finishes">Finishes of the sides facing along X, Y and Z.</param>
  /// <param name="hidden">Hidden sides.</param>
  /// <returns>Index of the piece.</returns>
  public int AddFiller(NumVector3 min, NumVector3 size, (string X, string Y, string Z) finishes, EnPieceSides hidden = EnPieceSides.None)
  {
    var cell = new LilPoint((int)MathF.Floor(min.X), (int)MathF.Floor(min.Y), (int)MathF.Floor(min.Z));
    return Editor.AddPiece(new LilPieceSpec
    {
      Key = DebugAssetCatalog.FillerKey, SpaceId = _space, Position = min, Scale = size,
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(cell), null, 0),
      Materials = new LilPieceMaterials(Finish(finishes.X), Finish(finishes.Y), Finish(finishes.Z)), HiddenSides = hidden,
    });
  }

  /// <summary>Index of a finish, added on first use; 0 for none.</summary>
  private ushort Finish(string key) => key.Length == 0 ? (ushort)0 : Editor.TryGetFinish(key, out ushort index) ? index : Editor.AddFinish(key);
}
