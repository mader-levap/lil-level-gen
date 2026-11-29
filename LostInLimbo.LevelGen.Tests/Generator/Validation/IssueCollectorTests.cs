using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator.Validation;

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
    Assert.False(collector.HasErrors);
    Assert.Equal(1, collector.Count);
    Assert.True(collector.ToResult().Success);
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
    Assert.True(collector.HasErrors);
    var result = collector.ToResult();
    Assert.False(result.Success);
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
}
