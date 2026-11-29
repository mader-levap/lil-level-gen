using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Data.Status;

/// <summary>
/// Assertions over <see cref="LilResult"/> and issue lists, shared by validator and pipeline tests.
/// </summary>
internal static class IssueAssert
{
  /// <summary>Asserts that the result has no issues at all.</summary>
  /// <param name="result">Result to check.</param>
  public static void Clean(LilResult result)
  {
    // Assert: No errors and no warnings; otherwise the summary explains them.
    Assert.True(result.Issues.Count == 0, result.Summary());
  }

  /// <summary>Asserts that the result holds exactly one issue: the given error.</summary>
  /// <param name="result">Result to check.</param>
  /// <param name="code">Expected code.</param>
  /// <param name="message">Expected message.</param>
  /// <param name="subjects">Expected subjects, in order; not checked when empty.</param>
  public static void SingleError(LilResult result, EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    // Assert: Failed with exactly one issue.
    Assert.False(result.Success);
    Assert.True(result.Issues.Count == 1, "Expected a single issue, got:\n" + result.Summary());
    AssertIssue(result.Issues[0], EnIssueSeverity.Error, code, message, subjects);
  }

  /// <summary>Asserts that the result failed and its first issue is the given error.</summary>
  /// <param name="result">Result to check.</param>
  /// <param name="code">Expected code.</param>
  /// <param name="message">Expected message.</param>
  /// <param name="subjects">Expected subjects, in order; not checked when empty.</param>
  public static void FirstError(LilResult result, EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    // Assert: Failed, and the most specific (first reported) issue is the expected one.
    Assert.False(result.Success);
    AssertIssue(result.Issues[0], EnIssueSeverity.Error, code, message, subjects);
  }

  /// <summary>Asserts that the issue list holds an error with the given code and message.</summary>
  /// <param name="issues">Issues to search.</param>
  /// <param name="code">Expected code.</param>
  /// <param name="message">Expected message.</param>
  public static void ContainsError(IReadOnlyList<LilIssue> issues, EnIssueCode code, string message)
  {
    // Assert: One of the issues matches.
    Assert.True(
      issues.Any(issue => issue.IsError && issue.Code == code && issue.Message == message),
      $"Missing error {code}: {message}. Got:\n" + string.Join("\n", issues));
  }

  /// <summary>Asserts that the result's codes are exactly the given ones, in order.</summary>
  /// <param name="result">Result to check.</param>
  /// <param name="codes">Expected codes in reporting order.</param>
  public static void Codes(LilResult result, params EnIssueCode[] codes)
  {
    // Assert: Same codes in the same order.
    Assert.True(result.Issues.Select(issue => issue.Code).SequenceEqual(codes),
      $"Expected codes [{string.Join(", ", codes)}], got:\n" + result.Summary());
  }

  /// <summary>Asserts a single issue.</summary>
  private static void AssertIssue(LilIssue issue, EnIssueSeverity severity, EnIssueCode code, string message, LilIssueSubject[] subjects)
  {
    Assert.Equal(severity, issue.Severity);
    Assert.Equal(code, issue.Code);
    Assert.Equal(message, issue.Message);
    if (subjects.Length > 0) Assert.Equal(subjects, issue.Subjects);
  }
}
