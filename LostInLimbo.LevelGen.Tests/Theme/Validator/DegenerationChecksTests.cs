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

/// <summary>Tests the checks of the degeneration data.</summary>
public sealed class DegenerationChecksTests
{
  /// <summary>Names of the broken rules.</summary>
  public static TheoryData<string> Names => CatalogCaseRunner.NamesOf(CatalogCases.Degeneration);

  [Theory]
  [MemberData(nameof(Names))]
  public void Check_WithOneThingBroken_ReportsOnlyThat(string name) => CatalogCaseRunner.Run(CatalogCases.Degeneration, name);

  [Fact]
  public void Check_WithValuesAtTheirLimits_FindsNothing()
  {
    // Arrange: Curves from just below their ends, certain mismatch, and an include from just above 0.
    var parts = new TestCatalogs.Valid();
    parts.Degeneration = new ThmDegeneration
    {
      StartDegeneration = 199f, StartCorruption = 199f, ComponentMismatch = 1f, Assets = [new ThmDegenerationInclude { Keys = ["rubble"], MinDegeneration = 0.1f }],
    };

    // Act/Assert: Nothing to report.
    IssueAssert.Clean(parts.Validate());
  }
}
