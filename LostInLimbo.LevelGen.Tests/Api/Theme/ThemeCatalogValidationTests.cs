using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api.Theme;

/// <summary>Tests the entry point of the catalog checks; the single rules are tested with the check classes.</summary>
public sealed class ThemeCatalogValidationTests
{
  [Fact]
  public void Validate_OfSoundCatalog_FindsNothing()
  {
    // Act/Assert: No errors and no warnings.
    IssueAssert.Clean(new TestCatalogs.Valid().Validate());
  }

  [Fact]
  public void Validate_OfBrokenParts_ListsEveryErrorWithoutThrowing()
  {
    // Arrange: Two themes with one key, a missing material and an asset without a kind.
    var parts = new TestCatalogs.Valid();
    parts.Themes.Add(parts.Home);
    parts.Asset("shelf", asset => asset with { Kind = default, InnerMin = null });
    parts.Materials.Remove("wood");

    // Act: Check the parts.
    var result = parts.Validate();

    // Assert: All three are there.
    Assert.False(result.Success, "Expected errors.");
    IssueAssert.Contains(result, EnIssueCode.CatalogThemeKeyDuplicate, LilIssueSubject.Catalog("home"));
    IssueAssert.Contains(result, EnIssueCode.CatalogAssetKindMissing, LilIssueSubject.Catalog("assets/shelf"));
    IssueAssert.Contains(result, EnIssueCode.CatalogReferenceMissing, LilIssueSubject.Catalog("assets/sofa"));
  }

  [Fact]
  public void Validate_WithBothOverloads_FindsTheSame()
  {
    // Arrange: Data full of problems, as parts and as an unchecked catalog.
    var catalog = TestCatalogs.Catalog();

    // Act: Check both.
    var ofParts = ThemeCatalogValidation.Validate(TestCatalogs.Assets(), TestCatalogs.Degeneration(), [TestCatalogs.Theme(), TestCatalogs.Theme(key: "other")]);
    var ofCatalog = ThemeCatalogValidation.Validate(catalog);

    // Assert: Same issues, and there are some.
    Assert.NotEmpty(ofCatalog.Issues);
    Assert.Equal(ofCatalog.Summary(), ofParts.Summary());
  }

  [Fact]
  public void Validate_WithEntriesInOppositeOrder_FindsTheSameInTheSameOrder()
  {
    // Act: Check the same broken data filled in both orders.
    var forward = ThemeCatalogValidation.Validate(TestCatalogs.Assets(), TestCatalogs.Degeneration(), [TestCatalogs.Theme(), TestCatalogs.Theme(key: "other")]);
    var backward = ThemeCatalogValidation.Validate(
      TestCatalogs.Assets(reversed: true), TestCatalogs.Degeneration(reversed: true), [TestCatalogs.Theme(reversed: true, "other"), TestCatalogs.Theme(reversed: true)]);

    // Assert: Same list.
    Assert.Equal(forward.Summary(), backward.Summary());
  }

  [Fact]
  public void Validate_WithNull_ThrowsArgumentNullException()
  {
    // Act/Assert: Each argument is named.
    Assert.Throws<ArgumentNullException>("assets", () => ThemeCatalogValidation.Validate(null!, new ThmDegeneration(), []));
    Assert.Throws<ArgumentNullException>("degeneration", () => ThemeCatalogValidation.Validate(new ThmAssets(), null!, []));
    Assert.Throws<ArgumentNullException>("themes", () => ThemeCatalogValidation.Validate(new ThmAssets(), new ThmDegeneration(), null!));
    Assert.Throws<ArgumentNullException>("catalog", () => ThemeCatalogValidation.Validate(null!));
  }

  [Fact]
  public void Validate_WithNullInside_ThrowsNamingThePlace()
  {
    // Act: A theme without its list of assets.
    var exception = Assert.Throws<ArgumentException>("themes", () =>
      ThemeCatalogValidation.Validate(new ThmAssets(), new ThmDegeneration(), [new ThmTheme { Assets = null! }]));

    // Assert: The place is in the message.
    Assert.StartsWith("[0].Assets must not be null", exception.Message);
  }

  [Fact]
  public void Validate_OfHandWrittenExcerpts_FindsOnlyWhatTheyLeaveOut()
  {
    // Arrange: Excerpts of files as a person would write them; what they name is mostly not in them.
    var assets = LevelGenSerializer.DeserializeAssets(HandWrittenCatalog.Assets);
    var theme = LevelGenSerializer.DeserializeTheme(HandWrittenCatalog.Home);

    // Act: Check them.
    var result = ThemeCatalogValidation.Validate(assets, new ThmDegeneration(), [theme]);

    // Assert: Missing entries, includes that match nothing in the excerpt and missing defaults, but no broken rule.
    var expected = new[] { EnIssueCode.CatalogReferenceMissing, EnIssueCode.CatalogIncludeEmpty, EnIssueCode.CatalogDefaultMissing };
    var others = result.Issues.Where(issue => !expected.Contains(issue.Code)).ToList();
    Assert.True(others.Count == 0, "Rules stricter than the format's examples:\n" + string.Join("\n", others));
  }
}
