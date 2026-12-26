using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Support.DebugCatalog;

/// <summary>
/// Entities of the debug catalog. Items on the floor have their pivot at the bottom center, wall items at the back center with
/// the box growing toward +Y, ceiling items at the top center. Sizes are width × depth × height, meters.
/// </summary>
internal static class DebugItems
{
  /// <summary>Height of each bookcase compartment, meters.</summary>
  public const float CompartmentHeight = 0.4f;

  /// <summary>Heights the bookcase's compartments stand at, meters (a 2 cm board between them).</summary>
  public static readonly IReadOnlyList<float> CompartmentFloors = [0.05f, 0.47f, 0.89f, 1.31f];

  /// <summary>
  /// How far the carpet may go under a wall on each side when it can't lie clear of it, meters: half the thickest wall.
  /// </summary>
  public const float CarpetClip = DebugStructure.ThickWallThickness / 2;

  /// <summary>Color of the lamps' light.</summary>
  private const string LampColor = "#FFD6AA";

  /// <summary>Range of the lamps' light, meters.</summary>
  private const float LampRange = 4f;

  /// <summary>How far in front of the wall lamp its light is, meters.</summary>
  private const float WallLightGap = 0.1f;

  /// <summary>Every entity.</summary>
  /// <returns>The assets by key.</returns>
  public static IEnumerable<KeyValuePair<string, ThmAsset>> Assets()
  {
    yield return new(DebugKeys.Spawn, OnFloor(0.6f, 0.6f, 1.8f, EnOccupancy.Body, DebugMaterials.Spawn));

    yield return new(DebugKeys.LampStanding, OnFloor(0.4f, 0.4f, 1.7f, EnOccupancy.Body, DebugMaterials.Lamp)
      with { Light = Lamp(new Vector3(0f, 0f, 1.6f)) });
    yield return new(DebugKeys.LampCeiling, OnCeiling(0.5f, 0.5f, 0.4f, EnOccupancy.Surface | EnOccupancy.Body, DebugMaterials.Lamp)
      with { Light = Lamp(new Vector3(0f, 0f, -0.45f)) });
    yield return new(DebugKeys.LampWall, OnWall(0.3f, 0.2f, 0.3f, EnOccupancy.Surface | EnOccupancy.Body, DebugMaterials.Lamp)
      with { Light = Lamp(new Vector3(0f, 0.2f + WallLightGap, 0f)) });

    yield return new(DebugKeys.Chair, OnFloor(0.5f, 0.5f, 0.9f, EnOccupancy.Body, DebugMaterials.Chair));
    // The whole top carries things.
    yield return new(DebugKeys.Table, OnFloor(1.6f, 0.8f, 0.75f, EnOccupancy.Body, DebugMaterials.Table) with
    {
      Surfaces = [Surface(1.6f, 0.8f, 0.75f, 0.75f)],
    });

    // The cell in front stays clear, so they can be opened. Their backs stand on a wall's plane, so it starts one meter from there.
    yield return new(DebugKeys.Wardrobe, OnFloor(1.0f, 0.6f, 2.0f, EnOccupancy.Body, DebugMaterials.Wardrobe) with { Clearance = [CellInFront(0.6f)] });
    // 0.8 m wide, so in a corner it keeps 0.1 m from the side wall's plane, clear of the thinner wall.
    yield return new(DebugKeys.Bookcase, OnFloor(0.8f, 0.3f, 1.8f, EnOccupancy.Body, DebugMaterials.Bookcase) with
    {
      Clearance = [CellInFront(0.3f)],
      Surfaces = [.. CompartmentFloors.Select(floor => Surface(0.76f, 0.28f, floor, floor + CompartmentHeight)), Surface(0.8f, 0.3f, 1.8f, 1.8f)],
    });

    // Its local X is its height. Lying, its cover carries things; standing on its bottom edge, it carries nothing.
    yield return new(DebugKeys.Book, OnFloor(0.25f, 0.18f, 0.05f, EnOccupancy.Body, DebugMaterials.Book) with
    {
      Mount = EnThmMount.None, Tags = [DebugKeys.OriginTag, AssetRules.TabletopTag],
      RestFaces = EnRestFaces.Bottom | EnRestFaces.XMinus, Surfaces = [Surface(0.25f, 0.18f, 0.05f, 0.05f)],
    });
    // Upright only, by its tag; too tall for a compartment.
    yield return new(DebugKeys.Vase, OnFloor(0.15f, 0.15f, 0.45f, EnOccupancy.Body, DebugMaterials.Vase) with
    {
      Mount = EnThmMount.None, Tags = [DebugKeys.OriginTag, AssetRules.TabletopTag],
    });

    // Flat enough to lie under bodies.
    var carpet = OnFloor(2.0f, 2.0f, 0.01f, EnOccupancy.Surface, DebugMaterials.Carpet);
    var clip = new Vector3(CarpetClip, CarpetClip, 0f);
    yield return new(DebugKeys.Carpet, carpet with { InnerMin = carpet.BoxMin + clip, InnerMax = carpet.BoxMax - clip });

    yield return new(DebugKeys.WallClock, OnWall(0.3f, 0.05f, 0.3f, EnOccupancy.Surface, DebugMaterials.WallClock));
    yield return new(DebugKeys.Painting, OnWall(0.8f, 0.05f, 0.6f, EnOccupancy.Surface, DebugMaterials.Painting));
    yield return new(DebugKeys.Picture, OnWall(0.25f, 0.02f, 0.3f, EnOccupancy.Surface, DebugMaterials.Picture));
  }

  /// <summary>An item on the floor.</summary>
  private static ThmAsset OnFloor(float width, float depth, float height, EnOccupancy occupancy, string material) =>
    Item(EnThmMount.Floor, new Vector3(-width / 2, -depth / 2, 0), new Vector3(width / 2, depth / 2, height), occupancy, material);

  /// <summary>An item on a wall.</summary>
  private static ThmAsset OnWall(float width, float depth, float height, EnOccupancy occupancy, string material) =>
    Item(EnThmMount.Wall, new Vector3(-width / 2, 0, -height / 2), new Vector3(width / 2, depth, height / 2), occupancy, material);

  /// <summary>An item on the ceiling.</summary>
  private static ThmAsset OnCeiling(float width, float depth, float height, EnOccupancy occupancy, string material) =>
    Item(EnThmMount.Ceiling, new Vector3(-width / 2, -depth / 2, -height), new Vector3(width / 2, depth / 2, 0), occupancy, material);

  /// <summary>An entity asset.</summary>
  private static ThmAsset Item(EnThmMount mount, Vector3 min, Vector3 max, EnOccupancy occupancy, string material) => new()
  {
    Kind = EnThmAssetKind.Entity, Tags = [DebugKeys.OriginTag], Mount = mount, BoxMin = min, BoxMax = max, Occupancy = occupancy,
    MaterialSlots = DebugMaterials.Fixed(material),
  };

  /// <summary>A surface in the middle of an item; open above when it has no height.</summary>
  private static ThmSurface Surface(float width, float depth, float bottom, float top) => new()
  {
    Min = new Vector3(-width / 2, -depth / 2, bottom), Max = new Vector3(width / 2, depth / 2, top),
  };

  /// <summary>
  /// The cell in front of an item that stands with its back on a wall's plane, two cells high, kept off its faces so it claims
  /// no surface.
  /// </summary>
  private static ThmClearance CellInFront(float depth)
  {
    const float width = 0.7f;
    const float inset = 0.15f;
    var start = 1f - depth / 2;
    return new ThmClearance { BoxMin = new Vector3(-width / 2, start + inset, inset), BoxMax = new Vector3(width / 2, start + 1f - inset, 2f - inset) };
  }

  /// <summary>Light of a lamp.</summary>
  private static ThmLight Lamp(Vector3 offset) => new() { Kind = EnThmLightKind.Point, Color = LampColor, Range = LampRange, Offset = offset };
}
