using System;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator;

namespace LostInLimbo.LevelGen.Tests.Generator;

/// <summary>Tests the guards of <see cref="PhaseRunResult"/> factories.</summary>
public sealed class PhaseRunResultTests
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
    var result = PhaseRunResult.Succeed(Warning);

    // Assert: Success outcome with the warning kept.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.Same(Warning, result.Result);
  }

  [Fact]
  public void Succeed_WithoutResult_HasNoIssues()
  {
    // Act/Assert: Defaults to an empty result.
    Assert.Empty(PhaseRunResult.Succeed().Result.Issues);
  }

  [Fact]
  public void Succeed_WithError_ThrowsArgumentException()
  {
    // Act/Assert: A success cannot carry errors.
    Assert.Throws<ArgumentException>(() => PhaseRunResult.Succeed(Failure));
  }

  [Fact]
  public void FailBuildAndFailValidation_WithoutError_ThrowArgumentException()
  {
    // Act/Assert: A failure needs at least one error; warnings are not enough.
    Assert.Throws<ArgumentException>(() => PhaseRunResult.FailBuild(Warning));
    Assert.Throws<ArgumentException>(() => PhaseRunResult.FailValidation(LilResult.Succeed()));
    Assert.Throws<ArgumentException>(() => PhaseRunResult.FailBuild(null!));
  }

  [Fact]
  public void FailValidation_WithError_KeepsResult()
  {
    // Act: Validation failure.
    var result = PhaseRunResult.FailValidation(Failure);

    // Assert: Outcome and errors kept.
    Assert.Equal(EnGenerationOutcome.ValidationFailed, result.Outcome);
    Assert.Same(Failure, result.Result);
  }
}
