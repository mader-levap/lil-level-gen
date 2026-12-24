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

/// <summary>Tests the checks of themes, subthemes, zones, knobs and includes.</summary>
public sealed class ThemeChecksTests
{
  /// <summary>Names of the broken rules.</summary>
  public static TheoryData<string> Names => CatalogCaseRunner.NamesOf(CatalogCases.Themes);

  [Theory]
  [MemberData(nameof(Names))]
  public void Check_WithOneThingBroken_ReportsOnlyThat(string name) => CatalogCaseRunner.Run(CatalogCases.Themes, name);

  [Fact]
  public void Check_WithValuesAtTheirLimits_FindsNothing()
  {
    // Arrange: Values that are only just allowed.
    var parts = new TestCatalogs.Valid();
    parts.Flat(subtheme => subtheme with { Graph = new ThmSubthemeGraph { NodesMin = 2, NodesMax = 2 } });
    parts.Bath(zone => zone with { Graph = new ThmZoneGraph { RelSizeMin = 1f, RelSizeMax = 1f, Hub = 1f, DeadEnd = 0f } });
    parts.Home = parts.Home with { Assets = [.. parts.Home.Assets, new ThmInclude { Keys = ["vase"], MinDegeneration = 10f, MaxDegeneration = 10f }] };

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }

  [Fact]
  public void CheckIncludes_WithDegenerationLimit_IgnoresKnobExclusions()
  {
    // Arrange: An include of modern things only, for degenerated levels.
    var parts = new TestCatalogs.Valid();
    parts.Home = parts.Home with { Assets = [.. parts.Home.Assets, new ThmInclude { Keys = ["sofa"], MinDegeneration = 60f }] };

    // Act/Assert: Exclusions of a knob value do not apply to it, so nothing is lost.
    IssueAssert.Clean(parts.Validate());
  }
}
