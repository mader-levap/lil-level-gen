using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Theme.Validator;

/// <summary>Runs <see cref="CatalogCases"/>.</summary>
internal static class CatalogCaseRunner
{
  /// <summary>Names of cases, as data of a theory.</summary>
  public static TheoryData<string> NamesOf(IEnumerable<CatalogCase> cases)
  {
    var names = new TheoryData<string>();
    foreach (var item in cases) names.Add(item.Name);
    return names;
  }

  /// <summary>Make the change of a case and assert that exactly its problem is reported.</summary>
  public static void Run(CatalogCase[] cases, string name)
  {
    // Arrange: A sound catalog with one thing broken.
    var expected = cases.Single(item => item.Name == name);
    var parts = new TestCatalogs.Valid();
    expected.Change(parts);

    // Act: Check it.
    var result = parts.Validate();

    // Assert: Something is reported, and nothing but the expected problem in the expected place.
    LilIssueSubject[] subjects = expected.Path is null ? [] : [LilIssueSubject.Catalog(expected.Path)];
    var others = result.Issues.Where(issue => issue.Code != expected.Code || issue.Severity != expected.Severity || !issue.Subjects.SequenceEqual(subjects)).ToList();
    Assert.True(result.Issues.Count > 0, $"Nothing was reported; expected {expected.Code} at {expected.Path}.");
    Assert.True(others.Count == 0, $"Expected only {expected.Severity} {expected.Code} at {expected.Path}, got:\n{result.Summary()}");
  }
}
