using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Theme;

/// <summary>Tests <see cref="CatalogCheck"/>.</summary>
public sealed class CatalogCheckTests
{
  [Fact]
  public void FindProblem_ReportsErrorsOnly()
  {
    // Arrange: A sound and a broken catalog, both made without checks.
    var parts = new TestCatalogs.Valid();
    var sound = ThmCatalog.CreateUnchecked(parts.Tables, parts.Degeneration, parts.Themes);
    var broken = ThmCatalog.CreateUnchecked(new ThmAssets(), parts.Degeneration, parts.Themes);

    // Act/Assert: Only the broken one has a problem.
    Assert.Null(CatalogCheck.FindProblem(sound));
    Assert.Contains("theme catalog is invalid", CatalogCheck.FindProblem(broken));
  }

  [Fact]
  public void IsChecked_OnlyForCatalogsMadeWithChecks()
  {
    // Arrange: The same parts with and without checks.
    var parts = new TestCatalogs.Valid();

    // Act/Assert: One made without them may be broken, so it must be checked before use.
    Assert.True(parts.Create().IsChecked, "Create checks a catalog.");
    Assert.True(DebugThemeCatalog.Create().IsChecked, "The debug catalog is made with checks.");
    Assert.False(ThmCatalog.CreateUnchecked(parts.Tables, parts.Degeneration, parts.Themes).IsChecked, "Nothing checked this catalog.");
  }
}
