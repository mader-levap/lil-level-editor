namespace LostInLimbo.LevelEditor.AssetGen.Repo;

/// <summary>
/// What the pixels of an image of surfaces stand for, which decides how Stride has to import it.
/// </summary>
public enum EnSurfaceImage
{
  /// <summary>Colors.</summary>
  Color,

  /// <summary>Normals, with green up.</summary>
  Normal,

  /// <summary>One number for each pixel, such as roughness.</summary>
  Values,

  /// <summary>Three independent numbers for each pixel: the mask of a wear set.</summary>
  Mask,
}

/// <summary>
/// An image that the editor draws on surfaces itself, without a material asset: of a pattern of walls and floors, or of a wear set.
/// </summary>
/// <param name="Place">Image and its texture asset.</param>
/// <param name="Kind">What its pixels stand for.</param>
public sealed record SurfaceImage(ImagePlace Place, EnSurfaceImage Kind);
