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

/// <summary>Tests the checks of default looks.</summary>
public sealed class DefaultsChecksTests
{
  /// <summary>Names of the broken rules.</summary>
  public static TheoryData<string> Names => CatalogCaseRunner.NamesOf(CatalogCases.Defaults);

  [Theory]
  [MemberData(nameof(Names))]
  public void Check_WithOneThingBroken_ReportsOnlyThat(string name) => CatalogCaseRunner.Run(CatalogCases.Defaults, name);

  [Fact]
  public void CheckRelief_InEveryPath_ReportsEachPairOnce()
  {
    // Arrange: Deep relief in the theme defaults, seen by every subtheme, zone and knob value.
    var parts = new TestCatalogs.Valid();
    parts.Asset("half", asset => asset with { Relief = 0.05f });

    // Act: Check it.
    var issues = parts.Validate().Issues;

    // Assert: One warning per theme and opening: the door, the window and the secret door.
    Assert.All(issues, issue => Assert.Equal(EnIssueCode.CatalogReliefTooDeep, issue.Code));
    Assert.Equal(6, issues.Count);
  }

  [Theory]
  [InlineData(0f, null, true)]
  [InlineData(0.05f, null, false)]
  [InlineData(0f, "threshold", false)]
  public void CheckMissing_ExpectsAThreshold_OnlyUnderADoorWithoutALowerFrameEdgeOrItsOwn(float bottom, string? threshold, bool isExpected)
  {
    // Arrange: A theme without seams whose only door has a frame of that width below, and maybe a threshold of its own.
    var parts = new TestCatalogs.Valid();
    parts.Assets["door.sill"] = parts.Assets["door"] with { Frame = new LilInset(0.1f, bottom, 0.12f, 0.1f), Mirror = null, Threshold = threshold };
    parts.Themes[1] = parts.Themes[1] with
    {
      Defaults = parts.Themes[1].Defaults! with
      {
        Seams = null, Openings = TestCatalogs.Valid.Openings((EnOpeningKind.Doorway, "door.sill")), SecretOpenings = new ThmDefaults().SecretOpenings,
      },
    };

    // Act: Check it.
    var issues = parts.Validate().Issues;

    // Assert: Only a gap nothing fills yet needs the theme's.
    Assert.Equal(isExpected ? [EnIssueCode.CatalogDefaultMissing] : [], issues.Select(issue => issue.Code));
  }

  [Fact]
  public void CheckRelief_AsDeepAsTheFrame_FindsNothing()
  {
    // Arrange: The sound catalog has relief and frame protrusion of 0.02 m; a panel used only on slabs may stand out further.
    var parts = new TestCatalogs.Valid();
    parts.Assets["beams"] = parts.Assets["half"] with { Relief = 0.1f };
    var panels = parts.HomeDefaults.Panels!;
    var slab = panels.ByKind[EnBoundaryKind.Slab] with { Half = "beams" };
    parts.HomeDefaults = parts.HomeDefaults with { Panels = panels with { ByKind = TestCatalogs.Valid.With(panels.ByKind, EnBoundaryKind.Slab, slab) } };

    // Act/Assert: No opening sits in a slab, so nothing to report.
    IssueAssert.Clean(parts.Validate());
  }

  [Fact]
  public void CheckKnobExclusions_WhenKnobValueReplacesTheDefault_FindsNothing()
  {
    // Arrange: A modern wall finish that the value old both excludes and replaces.
    var parts = new TestCatalogs.Valid();
    var finishes = TestCatalogs.Valid.With(parts.HomeDefaults.Finishes, EnSurfaceRole.WallInterior, "paint.neon");
    parts.HomeDefaults = parts.HomeDefaults with { Finishes = finishes };

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }

  [Fact]
  public void CheckMissing_ListsEverythingMissingInOneWarningPerSubtheme()
  {
    // Arrange: A theme without any defaults.
    var parts = new TestCatalogs.Valid();
    parts.Home = parts.Home with { Defaults = null };

    // Act: Check it.
    var issues = parts.Validate().Issues;

    // Assert: One warning for each of the two subthemes, naming finishes, boundary types and panels.
    Assert.Equal(
      [LilIssueSubject.Catalog("home/subthemes/flat"), LilIssueSubject.Catalog("home/subthemes/villa")], issues.Select(issue => issue.Subjects.Single()));
    Assert.All(issues, issue => Assert.Equal(EnIssueCode.CatalogDefaultMissing, issue.Code));
    foreach (var text in new[] { "finish Roof", "boundary type RoofSlab", "mass panel", "filler" }) Assert.Contains(text, issues[0].Message);
    // The knob value modern, the default, sets no finish either; old would.
    Assert.Contains("finish WallInterior", issues[0].Message);
  }

  [Theory]
  [InlineData("grass", false)]
  [InlineData("shed", true)]
  public void CheckMissing_ExpectsACeiling_OnlyWithAnEnclosedZoneTheSubthemeAllows(string allowedZone, bool isExpected)
  {
    // Arrange: An open theme without a ceiling, with an open and an enclosed zone, whose subtheme allows one of them.
    var parts = new TestCatalogs.Valid();
    parts.Themes[1] = parts.Themes[1] with
    {
      Zones = new Dictionary<string, ThmZone> { ["grass"] = new(), ["shed"] = new() { Enclosure = EnEnclosure.Enclosed } },
      Subthemes = new Dictionary<string, ThmSubtheme> { ["lawn"] = new() { Zones = [allowedZone] } },
    };

    // Act: Check it.
    var issues = parts.Validate().Issues;

    // Assert: A zone that never occurs in the subtheme asks for nothing.
    Assert.Equal(isExpected ? [EnIssueCode.CatalogDefaultMissing] : [], issues.Select(issue => issue.Code));
  }

  [Theory]
  [InlineData(false, "(subtheme flat, era = old)")]
  [InlineData(true, "(subtheme flat, zone bath, era = old)")]
  public void CheckKnobExclusions_NameTheFirstPlaceWithTheProblem(bool isOfZone, string expected)
  {
    // Arrange: A modern finish, which the knob value old excludes: a default of the whole theme, or of one zone.
    var parts = new TestCatalogs.Valid();
    if (isOfZone)
      parts.Bath(zone => zone with { Defaults = new ThmDefaults { Finishes = new Dictionary<EnSurfaceRole, string> { [EnSurfaceRole.Mass] = "paint.neon" } } });
    else parts.HomeDefaults = parts.HomeDefaults with { Finishes = TestCatalogs.Valid.With(parts.HomeDefaults.Finishes, EnSurfaceRole.Mass, "paint.neon") };

    // Act: Check it.
    var issue = Assert.Single(parts.Validate().Issues);

    // Assert: The message ends with the place: the levels that are set, and nothing for those that aren't.
    Assert.EndsWith(expected + ".", issue.Message);
  }

  [Fact]
  public void CheckRelief_InAThemeWithoutLevels_NamesNoPlace()
  {
    // Arrange: A theme without subthemes, zones and knobs, whose panel stands out further than its door.
    var parts = new TestCatalogs.Valid();
    parts.Assets["stone"] = parts.Assets["half"] with { Relief = 0.05f };
    var defaults = parts.Themes[1].Defaults!;
    var kinds = TestCatalogs.Valid.With(defaults.Panels!.ByKind, EnBoundaryKind.Wall, defaults.Panels.ByKind[EnBoundaryKind.Wall] with { Half = "stone" });
    parts.Themes[1] = parts.Themes[1] with { Defaults = defaults with { Panels = defaults.Panels with { ByKind = kinds } } };

    // Act: Check it.
    var issues = parts.Validate().Issues;

    // Assert: The message ends after the sizes, without empty brackets.
    Assert.NotEmpty(issues);
    Assert.All(issues, issue => Assert.EndsWith("(0.02 m).", issue.Message));
  }
}
