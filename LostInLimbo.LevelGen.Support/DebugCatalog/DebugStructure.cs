using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Support.DebugCatalog;

/// <summary>Walls, slabs and what covers them in the debug catalog, and its stairs and ladder.</summary>
internal static class DebugStructure
{
  /// <summary>Thickness of the wall, meters.</summary>
  public const float WallThickness = 0.15f;

  /// <summary>Thickness of the thick wall, meters: enough that furniture beside it is drawn into the next cell.</summary>
  public const float ThickWallThickness = 0.5f;

  /// <summary>Thickness of the slab, meters.</summary>
  public const float SlabThickness = 0.2f;

  /// <summary>Thickness of the railing, meters.</summary>
  public const float RailingThickness = 0.1f;

  /// <summary>Flags of walls and slabs.</summary>
  public const EnBoundaryFlags ShellFlags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;

  /// <summary>Width and height of a seam, meters.</summary>
  private const float SeamWidth = 0.06f, SeamHeight = 0.01f;

  /// <summary>Both axes along a surface.</summary>
  private const EnThmAxes Flat = EnThmAxes.X | EnThmAxes.Z;

  /// <summary>All three axes.</summary>
  private const EnThmAxes AllAxes = Flat | EnThmAxes.Y;

  /// <summary>Every boundary type by key.</summary>
  /// <returns>The boundary types.</returns>
  public static IReadOnlyDictionary<string, ThmBoundaryType> BoundaryTypes() => new Dictionary<string, ThmBoundaryType>
  {
    [DebugKeys.Wall] = new() { Kind = EnBoundaryKind.Wall, Flags = ShellFlags, Thickness = WallThickness },
    [DebugKeys.ThickWall] = new() { Kind = EnBoundaryKind.Wall, Flags = ShellFlags, Thickness = ThickWallThickness },
    [DebugKeys.Slab] = new() { Kind = EnBoundaryKind.Slab, Flags = ShellFlags, Thickness = SlabThickness },
    [DebugKeys.Railing] = new() { Kind = EnBoundaryKind.Railing, Flags = EnBoundaryFlags.BlocksMovement, Thickness = RailingThickness },
  };

  /// <summary>Panels, the filler, seams, stairs and the ladder.</summary>
  /// <returns>The assets by key.</returns>
  public static IEnumerable<KeyValuePair<string, ThmAsset>> Assets()
  {
    foreach (var key in new[] { DebugKeys.Wall, DebugKeys.ThickWall, DebugKeys.Slab, DebugKeys.Railing })
      yield return new(key, new ThmAsset
      {
        Kind = EnThmAssetKind.Panel, Tags = [DebugKeys.OriginTag], Stretch = EnThmAxes.Y,
        Fits = new ThmFits { BoundaryTypes = [key] }, MaterialSlots = DebugMaterials.FromPiece("back", "front"),
      });

    var solid = new ThmFits { BoundaryKinds = [EnBoundaryKind.Wall, EnBoundaryKind.Slab] };
    yield return new(DebugKeys.HalfPanel, HalfPanel(EnThmAxes.None, solid));
    yield return new(DebugKeys.FillPanel, HalfPanel(Flat, solid));
    yield return new(DebugKeys.MassPanel, HalfPanel(EnThmAxes.None, null));

    yield return new(DebugKeys.Filler, new ThmAsset
    {
      Kind = EnThmAssetKind.Filler, Tags = [DebugKeys.OriginTag], Stretch = AllAxes, MaterialSlots = DebugMaterials.FromPiece("x", "y", "z"),
    });
    foreach (var key in new[] { DebugKeys.FloorSeam, DebugKeys.WallSeam, DebugKeys.CeilingSeam })
      yield return new(key, Seam(DebugMaterials.FromPiece("first", "second")));
    yield return new(DebugKeys.ThresholdSeam, Seam(DebugMaterials.Fixed(DebugMaterials.Threshold)) with
    {
      Stretch = AllAxes, BoxMin = new Vector3(0f, -0.5f, 0f), BoxMax = new Vector3(1f, 0.5f, 1f),
    });

    foreach (var shape in new[] { EnFeatureShape.Straight, EnFeatureShape.UTurn, EnFeatureShape.Spiral })
      yield return new(DebugKeys.Stairs(shape), Feature(new ThmFits { FeatureKinds = [EnFeatureKind.Stairs], Shapes = [shape] }, DebugMaterials.Stairs));
    yield return new(DebugKeys.Ladder, Feature(new ThmFits { FeatureKinds = [EnFeatureKind.Ladder] }, DebugMaterials.Ladder));
  }

  /// <summary>A flat half panel.</summary>
  private static ThmAsset HalfPanel(EnThmAxes stretch, ThmFits? fits) => new()
  {
    Kind = EnThmAssetKind.HalfPanel, Tags = [DebugKeys.OriginTag], Stretch = stretch, Fits = fits, MaterialSlots = DebugMaterials.FromPiece("front"),
  };

  /// <summary>A flat strip along one edge.</summary>
  private static ThmAsset Seam(IReadOnlyList<ThmMaterialSlot> slots) => new()
  {
    Kind = EnThmAssetKind.Seam, Tags = [DebugKeys.OriginTag], MaterialSlots = slots,
    BoxMin = new Vector3(0f, 0f, -SeamWidth / 2), BoxMax = new Vector3(1f, SeamHeight, SeamWidth / 2),
  };

  /// <summary>Stairs or a ladder: a unit box with its pivot at the middle of the near bottom edge, scaled to the feature.</summary>
  private static ThmAsset Feature(ThmFits fits, string material) => new()
  {
    Kind = EnThmAssetKind.Feature, Tags = [DebugKeys.OriginTag], Stretch = AllAxes, Fits = fits,
    BoxMin = new Vector3(-0.5f, 0f, 0f), BoxMax = new Vector3(0.5f, 1f, 1f), MaterialSlots = DebugMaterials.Fixed(material),
  };
}
