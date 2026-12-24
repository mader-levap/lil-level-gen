using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Tests.Generator.Graph;

namespace LostInLimbo.LevelGen.Tests.Generator.Validation;

/// <summary>Tests <see cref="IssueCollector"/>.</summary>
public sealed class IssueCollectorTests
{
  [Fact]
  public void Warn_DoesNotSetHasErrors()
  {
    // Arrange: Empty collector.
    var collector = new IssueCollector();

    // Act: Add a warning only.
    collector.Warn(EnIssueCode.DebugWarning, "Odd.");

    // Assert: Warnings do not count as errors; the result succeeds.
    Assert.False(collector.HasErrors, "A collector with only a warning should have no errors.");
    Assert.Equal(1, collector.Count);
    Assert.True(collector.ToResult().Success, "A collector with only a warning should give a successful result.");
  }

  [Fact]
  public void Error_SetsHasErrorsAndFailsResult()
  {
    // Arrange: Collector with a warning.
    var collector = new IssueCollector();
    collector.Warn(EnIssueCode.DebugWarning, "Odd.");

    // Act: Add an error.
    collector.Error(EnIssueCode.DebugFailure, "Broken.");

    // Assert: Failed result keeping the order of reporting.
    Assert.True(collector.HasErrors, "Collector should report its error.");
    var result = collector.ToResult();
    IssueAssert.Failure(result);
    Assert.Equal([EnIssueCode.DebugWarning, EnIssueCode.DebugFailure], [result.Issues[0].Code, result.Issues[1].Code]);
  }

  [Fact]
  public void ToResult_IsSnapshot()
  {
    // Arrange: Result taken after one error.
    var collector = new IssueCollector();
    collector.Error(EnIssueCode.DebugFailure, "Broken.");
    var result = collector.ToResult();

    // Act: Keep collecting.
    collector.Warn(EnIssueCode.DebugWarning, "Odd.");

    // Assert: The earlier result is unchanged.
    Assert.Single(result.Issues);
  }

  [Fact]
  public void Constructor_WithNegativeCap_ThrowsArgumentOutOfRangeException()
  {
    // Act/Assert: A negative cap is rejected.
    Assert.Throws<ArgumentOutOfRangeException>(() => new IssueCollector(-1));
  }

  [Fact]
  public void ToResult_PastCap_KeepsCapIssuesAndAppendsSummary()
  {
    // Arrange: Cap of 2 per code.
    var collector = new IssueCollector(maxIssuesPerCode: 2);

    // Act: Report five errors of one code.
    for (var i = 0; i < 5; i++)
      collector.Error(EnIssueCode.DebugFailure, $"Broken {i}.", LilIssueSubject.Node(GraphTestCreate.Id(i + 1)));
    var result = collector.ToResult();

    // Assert: The first two are kept, then one summary naming the 3 omitted, without subjects.
    Assert.Equal(3, result.Issues.Count);
    Assert.Equal("Broken 0.", result.Issues[0].Message);
    Assert.Equal("Broken 1.", result.Issues[1].Message);
    var summary = result.Issues[2];
    Assert.Equal(EnIssueCode.DebugFailure, summary.Code);
    Assert.Equal(EnIssueSeverity.Error, summary.Severity);
    Assert.Contains("3 more", summary.Message);
    Assert.Empty(summary.Subjects);
    Assert.Equal(2, collector.Count);
  }

  [Fact]
  public void ToResult_PastCap_CapsEachCodeAndSeverityIndependently()
  {
    // Arrange: Cap of 1 per code and severity.
    var collector = new IssueCollector(maxIssuesPerCode: 1);

    // Act: Two errors and three warnings of one code, one error of another.
    collector.Error(EnIssueCode.DebugFailure, "Error 1.");
    collector.Warn(EnIssueCode.DebugFailure, "Warning 1.");
    collector.Error(EnIssueCode.DebugFailure, "Error 2.");
    collector.Warn(EnIssueCode.DebugFailure, "Warning 2.");
    collector.Warn(EnIssueCode.DebugFailure, "Warning 3.");
    collector.Error(EnIssueCode.BuildFailure, "Other error.");
    var result = collector.ToResult();

    // Assert: One kept per code and severity, then a summary for each cap exceeded, in the order that happened.
    Assert.Equal(["Error 1.", "Warning 1.", "Other error."], result.Issues.Take(3).Select(issue => issue.Message));
    Assert.Equal([(EnIssueCode.DebugFailure, EnIssueSeverity.Error), (EnIssueCode.DebugFailure, EnIssueSeverity.Warning)],
      result.Issues.Skip(3).Select(issue => (issue.Code, issue.Severity)));
    Assert.Contains("1 more", result.Issues[3].Message);
    Assert.Contains("2 more", result.Issues[4].Message);
  }

  [Fact]
  public void ToResult_WithZeroCap_KeepsEveryIssue()
  {
    // Arrange: Unlimited collector.
    var collector = new IssueCollector(maxIssuesPerCode: 0);

    // Act: Report many issues of one code.
    for (var i = 0; i < 50; i++) collector.Warn(EnIssueCode.DebugWarning, $"Odd {i}.");

    // Assert: All are kept and no summary is added.
    Assert.Equal(50, collector.ToResult().Issues.Count);
  }

  [Fact]
  public void HasErrors_WithCappedErrors_ResultStillFails()
  {
    // Arrange: Cap of 1, its error slot already filled.
    var collector = new IssueCollector(maxIssuesPerCode: 1);
    collector.Error(EnIssueCode.DebugFailure, "Kept.");

    // Act: Report another error, which is capped.
    collector.Error(EnIssueCode.DebugFailure, "Capped.");

    // Assert: The result fails, and the summary is itself an error.
    Assert.True(collector.HasErrors, "Collector should report its errors.");
    var result = collector.ToResult();
    IssueAssert.Failure(result);
    Assert.True(result.Issues[^1].IsError, "Cap summary should be an error.");
  }
}
