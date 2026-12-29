using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Tests.Helpers;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Tests.Theme.Validator;

/// <summary>Tests the checks of boundary types, materials and what all assets share.</summary>
public sealed class AssetChecksTests
{
  /// <summary>Names of the broken rules.</summary>
  public static TheoryData<string> Names => CatalogCaseRunner.NamesOf(CatalogCases.Assets);

  [Theory]
  [MemberData(nameof(Names))]
  public void Check_WithOneThingBroken_ReportsOnlyThat(string name) => CatalogCaseRunner.Run(CatalogCases.Assets, name);

  [Fact]
  public void Check_WithValuesAtTheirLimits_FindsNothing()
  {
    // Arrange: Values that are only just allowed.
    var parts = new TestCatalogs.Valid();
    parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Angle = 359.9f, Intensity = 0f, Range = 0f } });
    // A clearance touching the asset, and a flat one that only claims a surface.
    parts.Asset("sofa", asset => asset with
      { Clearance = [asset.Clearance[0], new ThmClearance { Box = new(new Vector3(1f, 0f, 0f), new Vector3(2f, 1f, 0f)), Occupancy = EnOccupancy.Surface }] });
    // Features may fit anything, and a half panel nothing but solid cells.
    parts.Asset("ladder", asset => asset with { Fits = null });
    parts.Materials["1_a.b2"] = new ThmMaterial();
    // A color with the first and last digits and letters, in both cases.
    parts.Asset("vase", asset => asset with { Light = new ThmLight { Color = "#09afAF" } });
    // The shortest and the longest profile of a light. A light that shines in all directions needs a direction only for it.
    parts.Asset("sofa", asset => asset with { Light = new ThmLight { Direction = Vector3.UnitX, Profile = [0f, 0.1f] } });
    parts.Asset("ladder", asset => asset with { Light = new ThmLight { Direction = Vector3.UnitZ, Profile = new float[64].Select(_ => 2f).ToArray() } });

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }

  [Fact]
  public void Check_OfOtherVersion_IsReportedAtTheSharedTables()
  {
    // Arrange: Sound tables in a format of another version.
    var parts = new TestCatalogs.Valid();
    var tables = parts.Tables with { CatalogVersion = ThmCatalog.CurrentCatalogVersion + 1 };

    // Act: Check them.
    var result = ThemeCatalogValidation.Validate(tables, parts.Degeneration, parts.Themes);

    // Assert: Only the version is wrong.
    IssueAssert.SingleIssue(result, EnIssueCode.CatalogVersionUnsupported, LilIssueSubject.Catalog("assets"));
  }

  [Theory]
  [InlineData("vase")]
  [InlineData("ladder")]
  public void CheckBox_WithoutOne_IsReportedOnce(string key)
  {
    // Arrange: An asset without a box, of a kind that needs one.
    var parts = new TestCatalogs.Valid();
    parts.Asset(key, asset => asset with { Box = null });

    // Act/Assert: One issue, for the missing field.
    IssueAssert.SingleIssue(parts.Validate(), EnIssueCode.CatalogAssetFieldMissing, LilIssueSubject.Catalog($"assets/{key}"));
  }
}
