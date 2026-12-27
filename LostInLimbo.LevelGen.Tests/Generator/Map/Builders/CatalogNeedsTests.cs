using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders;

/// <summary>Tests <see cref="CatalogNeeds"/> and that every registered builder says what it needs.</summary>
public sealed class CatalogNeedsTests
{
  /// <summary>Entries the test catalog has, one of each sort.</summary>
  private static readonly CatalogNeeds Known = new()
  {
    Themes = ["home"], Zones = [("home", "bath")], BoundaryTypes = ["railing"], Materials = ["wood"],
    Assets = [("sofa", EnThmAssetKind.Entity), ("door", EnThmAssetKind.Opening)],
  };

  /// <summary>What a catalog lacks.</summary>
  private static string? Missing(CatalogNeeds needs) => needs.FindMissing(new TestCatalogs.Valid().Create());

  [Fact]
  public void FindMissing_WhenEverythingIsThere_IsNull()
  {
    // Act/Assert: Nothing needed, and one entry of each sort.
    Assert.Null(Missing(CatalogNeeds.None));
    Assert.Null(Missing(Known));
  }

  [Fact]
  public void FindMissing_NamesTheMissingEntry()
  {
    // Act/Assert: Each sort by itself; an entry of another sort, theme or kind doesn't count.
    Assert.Equal("theme 'wood'", Missing(Known with { Themes = ["home", "wood"] }));
    Assert.Equal("zone 'bath' of theme 'yard'", Missing(Known with { Zones = [("yard", "bath")] }));
    Assert.Equal("zone 'bath' of theme 'gone'", Missing(Known with { Zones = [("gone", "bath")] }));
    Assert.Equal("boundary type 'wood'", Missing(Known with { BoundaryTypes = ["wood"] }));
    Assert.Equal("material 'railing'", Missing(Known with { Materials = ["railing"] }));
    Assert.Equal("asset 'home' of kind Entity", Missing(Known with { Assets = [("home", EnThmAssetKind.Entity)] }));
    Assert.Equal("asset 'sofa' of kind Opening", Missing(Known with { Assets = [("sofa", EnThmAssetKind.Opening)] }));
  }

  [Fact]
  public void FindCatalogProblem_NamesTheBuilder()
  {
    // Arrange: A catalog without anything of the debug catalog.
    var catalog = new TestCatalogs.Valid().Create();

    // Act/Assert: The placeholder can't build with it; the builder that only counts steps can.
    Assert.True(MapBuilderRegistry.TryGet("test", out var test) && test is not null, "There is no test builder.");
    Assert.Equal(
      "Builder 'placeholder' needs theme 'debug', which the theme catalog doesn't have.",
      MapBuilderRegistry.DefaultRoot.FindCatalogProblem(catalog, null, MapBuilderRegistry.Find));
    Assert.Null(test!.FindCatalogProblem(catalog, null, MapBuilderRegistry.Find));
  }
}
