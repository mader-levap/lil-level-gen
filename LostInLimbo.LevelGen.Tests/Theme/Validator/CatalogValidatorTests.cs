using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Theme.Validator;

namespace LostInLimbo.LevelGen.Tests.Theme.Validator;

/// <summary>Guards the list of cases: every catalog issue code has one.</summary>
public sealed class CatalogValidatorTests
{
  /// <summary>Range of the catalog issue codes, both ends included.</summary>
  private const int FirstCode = 500, LastCode = 599;

  [Theory]
  [InlineData("home", true)]
  [InlineData("home.sofa_2", true)]
  [InlineData("paint.#c3cad3", true)]
  [InlineData("#c3cad3.matt", true)]
  [InlineData("paint.#C3CAD3", true)]
  [InlineData("something.longerText.Other", true)]
  [InlineData("home.\u00C9t\u00E9", false)]
  [InlineData("paint..#c3cad3", false)]
  [InlineData("#c3cad3.", false)]
  [InlineData("paint-#c3cad3", false)]
  [InlineData("", false)]
  public void IsKey_AllowsDottedNamesWithCapitalsAndHashes(string key, bool isKey) =>
    // Act/Assert: Colors and capitals are fine anywhere in a segment, empty segments and letters beyond ASCII aren't.
    Assert.True(CatalogChecks.IsKey(key) == isKey, $"IsKey('{key}') should be {isKey}.");

  [Fact]
  public void Cases_CoverEveryCatalogCode()
  {
    // Arrange: Every code in the range.
    var codes = Enum.GetValues<EnIssueCode>().Where(code => (int)code is >= FirstCode and <= LastCode).ToList();
    Assert.True(codes.Count > 30, $"Expected over 30 catalog codes, found {codes.Count}.");

    // Act: Take away those with a case.
    var missing = codes.Except(CatalogCases.All.Select(item => item.Code)).ToList();

    // Assert: None is left.
    Assert.True(missing.Count == 0, "Add a case for: " + string.Join(", ", missing));
  }

  [Fact]
  public void Cases_UseEachCodeWithOneSeverity()
  {
    // Act: Find codes that are an error in one case and a warning in another.
    var mixed = CatalogCases.All.GroupBy(item => item.Code).Where(group => group.Select(item => item.Severity).Distinct().Count() > 1).Select(group => group.Key).ToList();

    // Assert: None.
    Assert.True(mixed.Count == 0, "Both error and warning: " + string.Join(", ", mixed));
  }
}
