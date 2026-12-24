using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;

/// <summary>
/// A hand-made map with one space, to which panels, half panels and fillers are added like the library's realizer does. Their
/// assets are those of <see cref="TestCatalogs.Surfaces"/>.
/// </summary>
internal sealed class PanelMap
{
  /// <summary>Thickness of its walls, meters.</summary>
  public const float Thickness = 0.2f;

  /// <summary>Material keys it knows.</summary>
  public const string Facade = TestCatalogs.Facade, Wallpaper = TestCatalogs.Wallpaper, Wood = TestCatalogs.Wood, None = "";

  /// <summary>sin 45° = cos 45°.</summary>
  private const float Half = 0.70710677f;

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

  /// <summary>The library's rotation of a half panel that shows its surface toward plus or minus along the normal of its plane.</summary>
  public static NumQuaternion HalfPanelRotation(EnDimension axis, bool isTowardPlus) => (axis, isTowardPlus) switch
  {
    (EnDimension.X, true) => new NumQuaternion(0, 0, Half, -Half),
    (EnDimension.X, false) => new NumQuaternion(0, 0, Half, Half),
    (EnDimension.Y, true) => NumQuaternion.Identity,
    (EnDimension.Y, false) => new NumQuaternion(0, 0, 1, 0),
    (_, true) => new NumQuaternion(0, Half, Half, 0),
    _ => new NumQuaternion(-Half, 0, 0, Half),
  };

  /// <summary>
  /// Adds a closed face and its panel. The face leaves both finishes to the theme; the panel has the materials.
  /// </summary>
  /// <param name="cell">Cell whose minimum side the face is.</param>
  /// <param name="axis">Normal of the face.</param>
  /// <param name="finishA">Material of the side facing minus.</param>
  /// <param name="finishB">Material of the side facing plus.</param>
  /// <param name="hidden">Hidden sides of the panel.</param>
  /// <param name="rotation">Rotation; null for the library's.</param>
  /// <returns>Index of the piece.</returns>
  public int AddPanel(LilPoint cell, EnDimension axis, string finishA, string finishB, EnPieceSides hidden = EnPieceSides.None, NumQuaternion? rotation = null)
  {
    var face = new LilFaceRef(cell, axis);
    Editor.SetFace(_space, face, new LilFace(_wall, 0, 0, 0));
    // Local +Y faces plus only on planes across Y.
    (string back, string front) = axis == EnDimension.Y ? (finishA, finishB) : (finishB, finishA);
    return Editor.AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.PanelKey, SpaceId = _space, Position = new NumVector3(cell.X, cell.Y, cell.Z), Rotation = rotation ?? PanelRotation(axis),
      Scale = new NumVector3(1, Thickness, 1), Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(face), 0),
      Materials = new LilPieceMaterials(Finish(back), Finish(front), 0), HiddenSides = hidden,
    });
  }

  /// <summary>
  /// Adds a half panel. Its source is a face of the cell it starts in; the plane may lie anywhere.
  /// </summary>
  /// <param name="pivot">Lower corner of its surface at the panel's −X end.</param>
  /// <param name="axis">Normal of its plane.</param>
  /// <param name="isTowardPlus">Whether it shows its surface toward plus.</param>
  /// <param name="width">Size along local X, meters.</param>
  /// <param name="height">Size along local Z, meters.</param>
  /// <param name="material">Its material.</param>
  /// <param name="hidden">Hidden sides.</param>
  /// <returns>Index of the piece.</returns>
  public int AddHalfPanel(NumVector3 pivot, EnDimension axis, bool isTowardPlus, float width, float height, string material, EnPieceSides hidden = EnPieceSides.None)
  {
    var face = new LilFaceRef(new LilPoint((int)MathF.Floor(pivot.X), (int)MathF.Floor(pivot.Y), (int)MathF.Floor(pivot.Z)), axis);
    return Editor.AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.HalfPanelKey, SpaceId = _space, Position = pivot, Rotation = HalfPanelRotation(axis, isTowardPlus),
      Scale = new NumVector3(width, 1, height), Source = new LilPieceSource(EnPieceSource.Faces, null, LilFaceRect.FromFace(face), 0),
      Materials = new LilPieceMaterials(Finish(material), 0, 0), HiddenSides = hidden,
    });
  }

  /// <summary>
  /// Adds a filler.
  /// </summary>
  /// <param name="min">Minimum corner, meters.</param>
  /// <param name="size">Size, meters.</param>
  /// <param name="finishes">Materials of the sides facing along X, Y and Z.</param>
  /// <param name="hidden">Hidden sides.</param>
  /// <returns>Index of the piece.</returns>
  public int AddFiller(NumVector3 min, NumVector3 size, (string X, string Y, string Z) finishes, EnPieceSides hidden = EnPieceSides.None)
  {
    var cell = new LilPoint((int)MathF.Floor(min.X), (int)MathF.Floor(min.Y), (int)MathF.Floor(min.Z));
    return Editor.AddPiece(new LilPieceSpec
    {
      Key = TestCatalogs.FillerKey, SpaceId = _space, Position = min, Scale = size,
      Source = new LilPieceSource(EnPieceSource.Cells, LilBox.FromCell(cell), null, 0),
      Materials = new LilPieceMaterials(Finish(finishes.X), Finish(finishes.Y), Finish(finishes.Z)), HiddenSides = hidden,
    });
  }

  /// <summary>Index of a material, added on first use; 0 for none.</summary>
  private ushort Finish(string key) => key.Length == 0 ? (ushort)0 : Editor.TryGetFinish(key, out ushort index) ? index : Editor.AddFinish(key);
}
