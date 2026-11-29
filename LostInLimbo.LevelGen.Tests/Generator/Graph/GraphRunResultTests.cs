using System;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Graph;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph;

/// <summary>Tests the guards of <see cref="GraphRunResult"/> factories.</summary>
public sealed class GraphRunResultTests
{
  /// <summary>A failed result with one error.</summary>
  private static readonly LilResult Failure = LilResult.Fail(EnIssueCode.DebugFailure, "Broken.");

  /// <summary>A successful result with one warning.</summary>
  private static readonly LilResult Warning =
    LilResult.FromIssues([new LilIssue(EnIssueSeverity.Warning, EnIssueCode.DebugWarning, "Odd.")]);

  [Fact]
  public void Succeed_WithWarnings_KeepsThem()
  {
    // Act: Successful run carrying a warning.
    var result = GraphRunResult.Succeed(Warning);

    // Assert: Success outcome with the warning kept.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.Same(Warning, result.Result);
  }

  [Fact]
  public void Succeed_WithoutResult_HasNoIssues()
  {
    // Act + Assert: Defaults to an empty result.
    Assert.Empty(GraphRunResult.Succeed().Result.Issues);
  }

  [Fact]
  public void Succeed_WithError_ThrowsArgumentException()
  {
    // Act + Assert: A success cannot carry errors.
    Assert.Throws<ArgumentException>(() => GraphRunResult.Succeed(Failure));
  }

  [Fact]
  public void FailBuildAndFailValidation_WithoutError_ThrowArgumentException()
  {
    // Act + Assert: A failure needs at least one error; warnings are not enough.
    Assert.Throws<ArgumentException>(() => GraphRunResult.FailBuild(Warning));
    Assert.Throws<ArgumentException>(() => GraphRunResult.FailValidation(LilResult.Succeed()));
  }

  [Fact]
  public void FailValidation_WithError_KeepsResult()
  {
    // Act: Validation failure.
    var result = GraphRunResult.FailValidation(Failure);

    // Assert: Outcome and errors kept.
    Assert.Equal(EnGenerationOutcome.ValidationFailed, result.Outcome);
    Assert.Same(Failure, result.Result);
  }
}
