using LostInLimbo.LevelEditor.Services.LevelReal.Conversion;
using LostInLimbo.LevelEditor.Services.LevelReal.Objects;
using LostInLimbo.LevelEditor.Tests.Services.LevelGen;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using NumVector2 = System.Numerics.Vector2;

namespace LostInLimbo.LevelEditor.Tests.Services.LevelReal.Objects;

/// <summary>
/// The test catalog with a door that has two leaves on hinges, the first one with a handle.
/// </summary>
internal static class HingedOpenings
{
  /// <summary>Hinge of the first leaf and its handle.</summary>
  public static readonly ThmHinge Left = new() { OpenAngle = 90 };

  /// <summary>Hinge of the second leaf.</summary>
  public static readonly ThmHinge Right = new() { OpenAngle = -90 };

  /// <summary>Makes a closed leaf of a door.</summary>
  /// <param name="id">Id of the door.</param>
  /// <param name="number">Number of the leaf.</param>
  /// <param name="hinge">Its hinge.</param>
  public static Leaf Leaf(int id, int number, ThmHinge hinge) => new(EnPieceSource.Opening, id, number, LeafMotion.Of(hinge));

  /// <summary>
  /// Makes the catalog. The pieces of the door are its own model, the first leaf, a bar that doesn't move, the second leaf and the handle.
  /// </summary>
  public static ThmCatalog Catalog()
  {
    ThmCatalog catalog = TestCatalogs.Surfaces();
    var assets = new Dictionary<string, ThmAsset>(catalog.Assets.Assets);
    assets[TestCatalogs.DoorKey] = assets[TestCatalogs.DoorKey] with
    {
      Components =
      [
        new ThmOpeningComponent { Asset = TestCatalogs.LeafKey, Place = EnOpeningPlace.Front, Anchor = NumVector2.Zero, Moves = true, Hinge = Left },
        new ThmOpeningComponent { Asset = TestCatalogs.BarKey, Place = EnOpeningPlace.Middle, Anchor = new NumVector2(0.5f, 0.5f) },
        new ThmOpeningComponent { Asset = TestCatalogs.LeafKey, Place = EnOpeningPlace.Front, Anchor = NumVector2.UnitX, Moves = true, Hinge = Right },
        new ThmOpeningComponent { Asset = TestCatalogs.CasementKey, Place = EnOpeningPlace.Front, Anchor = NumVector2.Zero, Moves = true, Hinge = Left },
      ],
    };
    return ThmCatalog.Create(catalog.Assets with { Assets = assets }, new ThmDegeneration(), []);
  }
}
