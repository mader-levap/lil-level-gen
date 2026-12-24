using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Assertions over <see cref="LilResult"/> and issue lists, shared by validator and pipeline tests.
/// Failure messages include the result's summary.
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

  /// <summary>Asserts that the result succeeded; warnings are allowed.</summary>
  /// <param name="result">Result to check.</param>
  public static void Success(LilResult result)
  {
    // Assert: No errors; otherwise the summary explains them.
    Assert.True(result.Success, result.Summary());
  }

  /// <summary>Asserts that the result failed; the issues themselves are not checked.</summary>
  /// <param name="result">Result to check.</param>
  public static void Failure(LilResult result)
  {
    // Assert: At least one error.
    Assert.False(result.Success, "Expected a failed result, got success.");
  }

  /// <summary>
  /// Asserts that the result failed with exactly one issue, of the given code and exactly the given subjects
  /// (no subjects means the issue has none). The message is not checked.
  /// </summary>
  /// <param name="result">Result to check.</param>
  /// <param name="code">Expected code.</param>
  /// <param name="subjects">Expected subjects, in order.</param>
  /// <returns>The issue, for further checks of its message.</returns>
  public static LilIssue SingleIssue(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    // Assert: Failed with exactly one issue, which matches.
    Assert.False(result.Success, "Expected a failed result, got:\n" + result.Summary());
    Assert.True(result.Issues.Count == 1, "Expected a single issue, got:\n" + result.Summary());
    var issue = result.Issues[0];
    Assert.Equal(code, issue.Code);
    Assert.Equal(subjects, issue.Subjects);
    return issue;
  }

  /// <summary>Asserts that the result failed with exactly one issue: the given error.</summary>
  /// <param name="result">Result to check.</param>
  /// <param name="code">Expected code.</param>
  /// <param name="message">Expected message.</param>
  /// <param name="subjects">Expected subjects, in order; not checked when empty.</param>
  public static void SingleError(LilResult result, EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    // Assert: Failed with exactly one issue.
    Failure(result);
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
    Failure(result);
    AssertIssue(result.Issues[0], EnIssueSeverity.Error, code, message, subjects);
  }

  /// <summary>Asserts that the result holds an issue of the given code with exactly the given subjects, in order.</summary>
  /// <param name="result">Result to search.</param>
  /// <param name="code">Expected code.</param>
  /// <param name="subjects">Expected subjects, in order (none means the issue has none).</param>
  public static void Contains(LilResult result, EnIssueCode code, params LilIssueSubject[] subjects)
  {
    // Assert: One of the issues matches code and subjects.
    Assert.True(
      result.Issues.Any(issue => issue.Code == code && issue.Subjects.SequenceEqual(subjects)),
      $"Missing issue {code} on [{string.Join(", ", subjects)}]. Got:\n" + result.Summary());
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

  /// <summary>Asserts that the result holds exactly <paramref name="count"/> issues, all of the given code.</summary>
  /// <param name="result">Result to check.</param>
  /// <param name="code">Expected code of every issue.</param>
  /// <param name="count">Expected number of issues.</param>
  public static void OnlyCode(LilResult result, EnIssueCode code, int count)
  {
    // Assert: Right count, and no other code.
    Assert.True(result.Issues.Count == count, $"Expected {count} issue(s), got:\n" + result.Summary());
    Assert.True(result.Issues.All(issue => issue.Code == code), $"Expected only {code}, got:\n" + result.Summary());
  }

  /// <summary>Asserts the contents of one issue; its subjects are not checked when <paramref name="subjects"/> is empty.</summary>
  private static void AssertIssue(LilIssue issue, EnIssueSeverity severity, EnIssueCode code, string message, LilIssueSubject[] subjects)
  {
    Assert.Equal(severity, issue.Severity);
    Assert.Equal(code, issue.Code);
    Assert.Equal(message, issue.Message);
    if (subjects.Length > 0) Assert.Equal(subjects, issue.Subjects);
  }
}
