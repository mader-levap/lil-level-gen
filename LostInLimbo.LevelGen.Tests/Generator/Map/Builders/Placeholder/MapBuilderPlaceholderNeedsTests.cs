using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the catalog entries the placeholder builder says it needs (<see cref="AMapBuilder.CatalogNeeds"/>): they are enough to build
/// with, and each is really used.
/// </summary>
public sealed class MapBuilderPlaceholderNeedsTests
{
  /// <summary>The needs.</summary>
  private static readonly CatalogNeeds Needs = new MapBuilderPlaceholder().CatalogNeeds;

  /// <summary>
  /// The debug catalog reduced to what the builder says it needs, and the assets these name themselves (no sound catalog lacks
  /// them): its theme has only the zone, and no defaults.
  /// </summary>
  private static ThmCatalog Reduced()
  {
    var tables = DebugThemeCatalog.Shared.Assets;
    return ThmCatalog.CreateUnchecked(
      new ThmAssets
      {
        BoundaryTypes = Needs.BoundaryTypes.ToDictionary(key => key, key => tables.BoundaryTypes[key]),
        Materials = Needs.Materials.ToDictionary(key => key, key => tables.Materials[key]),
        Assets = DefaultKeys.WithRealized(tables.Assets, Needs.Assets.Select(need => need.Key)).ToDictionary(key => key, key => tables.Assets[key]),
      },
      new ThmDegeneration(),
      Needs.Themes.Select(theme => new ThmTheme
      {
        Key = theme, Zones = Needs.Zones.Where(need => need.Theme == theme).ToDictionary(need => need.Zone, _ => new ThmZone()),
      }));
  }

  /// <summary>
  /// The debug catalog without the items for surfaces: the builder takes those the catalog has, but needs none
  /// (<see cref="PlaceholderFurnishing.SurfaceItems"/>).
  /// </summary>
  private static ThmCatalog WithoutSurfaceItems()
  {
    var shared = DebugThemeCatalog.Shared;
    var optional = PlaceholderFurnishing.SurfaceItems(shared).Select(item => item.Key).ToHashSet();
    var assets = shared.Assets.Assets.Where(entry => !optional.Contains(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value);
    return ThmCatalog.Create(shared.Assets with { Assets = assets }, shared.Degeneration, shared.Themes.Values);
  }

  /// <summary>Build a whole map with a catalog.</summary>
  private static LilMap Build(ThmCatalog catalog, long seed)
  {
    var world = new LilWorld { Meta = new LilWorldMeta { Catalog = catalog } };
    var config = CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } };
    MapRunHelpers.RunToCompletion(new MapGenerator(config, world, new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null));
    return world.Map;
  }

  [Fact]
  public void CatalogNeeds_AreEnoughToBuildWith()
  {
    // Arrange: Nothing in the catalog but what the builder says it needs, and the whole catalog except for optional items.
    var (reduced, whole) = (Reduced(), WithoutSurfaceItems());

    for (var seed = 0; seed < 200; seed++)
    {
      // Act: Build the room with both.
      var (map, full) = (Build(reduced, seed), Build(whole, seed));

      // Assert: No step failed, and the same was built.
      Assert.Equal(full.Entities.Count, map.Entities.Count);
      Assert.Equal(full.Openings.Count, map.Openings.Count);
    }
  }

  [Fact]
  public void CatalogNeeds_AreAllUsed()
  {
    // Arrange: What maps of many seeds name; the realizer's own entries are not there without the theme's defaults.
    var used = new HashSet<string>();
    foreach (var map in Enumerable.Range(0, 20).Select(seed => Build(Reduced(), seed))) used.UnionWith(map.Strings);

    // Act/Assert: Nothing is asked for in vain, and every kind of asset is asked for.
    string[] needed = [.. Needs.Themes, .. Needs.Zones.Select(need => need.Zone), .. Needs.BoundaryTypes, .. Needs.Materials, .. Needs.Assets.Select(need => need.Key)];
    Assert.True(needed.All(used.Contains), $"Never used: {string.Join(", ", needed.Except(used))}.");
    Assert.Equal([EnThmAssetKind.Entity, EnThmAssetKind.Opening, EnThmAssetKind.Dressing], Needs.Assets.Select(need => need.Kind).Distinct().Order());
  }
}
