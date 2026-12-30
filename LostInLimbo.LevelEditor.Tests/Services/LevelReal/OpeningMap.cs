using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelEditor.Tests.Services.LevelReal.Realizers.AdvPlaceholder;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using NumQuaternion = System.Numerics.Quaternion;
using NumVector2 = System.Numerics.Vector2;
using NumVector3 = System.Numerics.Vector3;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal;

/// <summary>
/// A hand-made map with one space, to which doors and windows with all their pieces are added like the library's realizer does.
/// Their assets are those of <see cref="TestCatalogs.Surfaces"/>.
/// </summary>
internal sealed class OpeningMap
{
  /// <summary>Id of its space.</summary>
  private readonly int _space;

  /// <summary>Creates it empty.</summary>
  /// <param name="catalog">Catalog of its assets; null for <see cref="TestCatalogs.Surfaces"/>.</param>
  /// <param name="revision">Revision it starts with.</param>
  public OpeningMap(ThmCatalog? catalog = null, long revision = 0)
  {
    Catalog = catalog ?? TestCatalogs.Surfaces();
    Editor = new LevelMapEditor(new LilMap { Revision = revision, RealizedRevision = revision }, 1L);
    _space = Editor.AddSpace();
    // Openings must lie within the bounds of the space.
    Editor.FillCells(_space, new LilBox(new LilPoint(-4, -4, -4), new LilPoint(24, 12, 12)), LilCell.Solid(0));
  }

  /// <summary>Editor of the map.</summary>
  public LevelMapEditor Editor { get; }

  /// <summary>The map.</summary>
  public LilMap Map => Editor.Map;

  /// <summary>Catalog of its assets.</summary>
  public ThmCatalog Catalog { get; }

  /// <summary>Index of its openings as they are now.</summary>
  public OpeningPieceIndex Index() => new(Map, Catalog);

  /// <summary>The asset of a piece.</summary>
  public ThmAsset AssetOf(int pieceIndex) => Catalog.Assets.Assets[KeyOf(pieceIndex)];

  /// <summary>The key of a piece.</summary>
  public string KeyOf(int pieceIndex) => Map.Strings[Map.Pieces[pieceIndex].AssetKey];

  /// <summary>
  /// Adds an opening, one cell wide, with its own model and all its components, in this order. Its outline starts at the
  /// minimum corner of the cell's face.
  /// </summary>
  /// <param name="key">Asset of its own model.</param>
  /// <param name="cell">Cell whose minimum side it lies in.</param>
  /// <param name="axis">Normal of its wall.</param>
  /// <param name="isTowardPlus">Whether its front looks toward plus.</param>
  /// <param name="thickness">Thickness of its wall, meters.</param>
  /// <param name="variant">Look of all its pieces.</param>
  /// <param name="named">Asset the opening itself names; null for the theme's default.</param>
  /// <param name="kind">What the opening is.</param>
  /// <returns>Id of the opening and the indices of its pieces.</returns>
  public (int Id, int[] Pieces) AddOpening(string key, LilPoint cell, EnDimension axis = EnDimension.Y, bool isTowardPlus = false, float thickness = 0.2f,
                                           int variant = 0, string? named = null, EnOpeningKind kind = EnOpeningKind.Hole)
  {
    ThmAsset model = Catalog.Assets.Assets[key];
    int id = AddBareOpening(cell, axis, isTowardPlus, thickness, named, kind);
    var pieces = new List<int> { AddPiece(id, key, PivotOf(model, cell, axis, isTowardPlus, thickness, model.Place, null), RotationOf(axis, isTowardPlus, model.Place), variant: variant) };
    foreach (ThmOpeningComponent component in model.Components)
    {
      NumVector3 scale = component.Place == EnOpeningPlace.Through ? new NumVector3(1, thickness, 1) : NumVector3.One;
      pieces.Add(AddPiece(id, component.Asset, PivotOf(model, cell, axis, isTowardPlus, thickness, component.Place, component.Anchor),
                          RotationOf(axis, isTowardPlus, component.Place), scale, variant: Math.Min(variant, Catalog.Assets.Assets[component.Asset].Variants.Count)));
    }
    return (id, pieces.ToArray());
  }

  /// <summary>
  /// Adds an opening without any pieces.
  /// </summary>
  /// <param name="cell">Cell whose minimum side it lies in; two cells high in a wall.</param>
  /// <param name="axis">Normal of its wall.</param>
  /// <param name="isTowardPlus">Whether its front looks toward plus.</param>
  /// <param name="thickness">Thickness of its wall, meters.</param>
  /// <param name="named">Asset it names; null for the theme's default.</param>
  /// <param name="kind">What it is.</param>
  /// <returns>Its id.</returns>
  public int AddBareOpening(LilPoint cell, EnDimension axis = EnDimension.Y, bool isTowardPlus = false, float thickness = 0.2f, string? named = null,
                            EnOpeningKind kind = EnOpeningKind.Hole)
  {
    string typeKey = $"test.wall{(int)MathF.Round(thickness * 1000)}";
    if (!Editor.TryGetBoundaryType(typeKey, out ushort wall))
    {
      wall = Editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = typeKey, Kind = axis == EnDimension.Z ? EnBoundaryKind.Slab : EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight,
        Thickness = thickness,
      });
    }
    (int plane, int u, int v) = axis switch
    {
      EnDimension.X => (cell.X, cell.Y, cell.Z),
      EnDimension.Y => (cell.Y, cell.X, cell.Z),
      _ => (cell.Z, cell.X, cell.Y),
    };
    var rect = new LilFaceRect(axis, plane, u, v, 1, 2);
    Editor.FillFaces(_space, rect, new LilFace(wall, 0, 0, 0));
    return Editor.AddOpening(new LilOpeningSpec
    {
      SpaceId = _space, Rect = rect, Kind = kind, Front = isTowardPlus ? EnFaceSide.B : EnFaceSide.A, Asset = named,
    });
  }

  /// <summary>
  /// Adds a piece made for an opening.
  /// </summary>
  /// <param name="openingId">Id of the opening.</param>
  /// <param name="key">Key of its asset.</param>
  /// <param name="position">Its pivot.</param>
  /// <param name="rotation">Its rotation; null for none.</param>
  /// <param name="scale">Its scale; null for none.</param>
  /// <param name="materials">Its first two materials.</param>
  /// <param name="variant">Its look.</param>
  /// <returns>Its index.</returns>
  public int AddPiece(int openingId, string key, NumVector3 position, NumQuaternion? rotation = null, NumVector3? scale = null, (string First, string Second) materials = default,
                      int variant = 0) => Editor.AddPiece(new LilPieceSpec
  {
    Key = key, SpaceId = _space, Position = position, Rotation = rotation ?? NumQuaternion.Identity, Scale = scale ?? NumVector3.One, Variant = variant,
    Source = new LilPieceSource(EnPieceSource.Opening, null, null, openingId), Materials = new LilPieceMaterials(Finish(materials.First), Finish(materials.Second), 0),
  });

  /// <summary>Rotation of a piece at a place in a wall; those on the back face the other way.</summary>
  public static NumQuaternion RotationOf(EnDimension axis, bool isTowardPlus, EnOpeningPlace place) =>
    PanelMap.HalfPanelRotation(axis, isTowardPlus != (place == EnOpeningPlace.Back));

  /// <summary>Pivot of a piece: at a point of the clear area, or at the outline's lower corner at the piece's −X end.</summary>
  private static NumVector3 PivotOf(ThmAsset model, LilPoint cell, EnDimension axis, bool isTowardPlus, float thickness, EnOpeningPlace place, NumVector2? anchor)
  {
    (ThmClear clear, LilInset frame) = (model.Clear!.Value, model.Frame!.Value);
    NumQuaternion rotation = RotationOf(axis, isTowardPlus, place), front = RotationOf(axis, isTowardPlus, EnOpeningPlace.Front);
    NumVector3 right = NumVector3.Transform(NumVector3.UnitX, rotation), up = NumVector3.Transform(NumVector3.UnitZ, rotation), outward = NumVector3.Transform(NumVector3.UnitY, rotation);
    float width = clear.Width + frame.MinU + frame.MaxU;
    bool isAtMinimum = right.X + right.Y + right.Z > 0;
    // The frame's sides are named as seen from the opening's front.
    float left = place == EnOpeningPlace.Back ? frame.MaxU : frame.MinU;
    Assert.Equal(1.0f, NumVector3.Dot(up, axis == EnDimension.Z ? NumVector3.UnitY : NumVector3.UnitZ), 1e-5f);
    Assert.Equal(place == EnOpeningPlace.Back ? -1.0f : 1.0f, NumVector3.Dot(outward, NumVector3.Transform(NumVector3.UnitY, front)), 1e-5f);

    NumVector3 pivot = new NumVector3(cell.X, cell.Y, cell.Z) + (isAtMinimum ? NumVector3.Zero : -right * width);
    if (place is EnOpeningPlace.Front or EnOpeningPlace.Back) pivot += outward * (thickness / 2);
    if (anchor is { } share) pivot += right * (left + share.X * clear.Width) + up * (frame.MinV + share.Y * clear.Height);
    return pivot;
  }

  /// <summary>Index of a material, added on first use; 0 for none.</summary>
  private ushort Finish(string? key) => string.IsNullOrEmpty(key) ? (ushort)0 : Editor.TryGetFinish(key, out ushort index) ? index : Editor.AddFinish(key);
}
