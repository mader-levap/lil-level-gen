using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Tests.Helpers;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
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
    parts.Asset("lamp", asset => asset with { Light = asset.Light! with { Angle = 179.9f, Intensity = 0f, Range = 0f } });
    // A clearance touching the asset, and a flat one that only claims a surface.
    parts.Asset("sofa", asset => asset with { Clearance = [asset.Clearance[0], new ThmClearance { BoxMin = new Vector3(1f, 0f, 0f), BoxMax = new Vector3(2f, 1f, 0f), Occupancy = EnOccupancy.Surface }] });
    // Features may fit anything, and a half panel nothing but solid cells.
    parts.Asset("ladder", asset => asset with { Fits = null });
    parts.Materials["1_a.b2"] = new ThmMaterial();

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }
}
