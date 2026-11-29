using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Outcome of a validation or generation pass: the list of issues it found. The result fails
/// when at least one issue is an <see cref="EnIssueSeverity.Error"/>; warnings never fail it.
/// </summary>
/// <remarks>
/// Immutable; created through <see cref="Succeed"/>, <see cref="Fail"/> and <see cref="FromIssues"/>.
/// <see cref="Issues"/> keeps the order in which the checks reported them, so it is deterministic
/// for deterministic checks. Equality is structural over <see cref="Issues"/>.
/// </remarks>
public sealed record LilResult
{
  /// <summary>Shared successful result without issues.</summary>
  private static readonly LilResult SuccessWithoutIssues = new([]);

  /// <summary>
  /// Initializes a new instance of the <see cref="LilResult"/> record.
  /// </summary>
  /// <param name="issues">Value for <see cref="Issues"/>; already copied by the caller.</param>
  private LilResult(LilIssue[] issues)
  {
    Issues = issues;
    Success = !issues.Any(issue => issue.IsError);
  }

  /// <summary>All issues in reporting order; empty when nothing was found.</summary>
  public IReadOnlyList<LilIssue> Issues { get; }

  /// <summary><see langword="true"/> when no issue is an <see cref="EnIssueSeverity.Error"/>.</summary>
  public bool Success { get; }

  /// <summary>Error issues in reporting order.</summary>
  public IReadOnlyList<LilIssue> Errors => Issues.Where(issue => issue.IsError).ToArray();

  /// <summary>Warning issues in reporting order.</summary>
  public IReadOnlyList<LilIssue> Warnings => Issues.Where(issue => !issue.IsError).ToArray();

  /// <summary><see langword="true"/> when at least one issue is a warning.</summary>
  public bool HasWarnings => Issues.Any(issue => !issue.IsError);

  /// <summary>Creates a successful result without issues.</summary>
  /// <returns>A result whose <see cref="Success"/> is <see langword="true"/>.</returns>
  public static LilResult Succeed() => SuccessWithoutIssues;

  /// <summary>Creates a failed result carrying a single error.</summary>
  /// <param name="code">Code of the error.</param>
  /// <param name="message">Non-empty description of the error.</param>
  /// <param name="subjects">Objects involved.</param>
  /// <returns>A result whose <see cref="Success"/> is <see langword="false"/>.</returns>
  /// <exception cref="ArgumentException"><paramref name="message"/> is null, empty or whitespace.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="code"/> is not defined.</exception>
  public static LilResult Fail(EnIssueCode code, string message, params LilIssueSubject[] subjects)
    => new([new LilIssue(EnIssueSeverity.Error, code, message, subjects)]);

  /// <summary>Creates a result from a list of issues; it fails when any of them is an error.</summary>
  /// <param name="issues">Issues in reporting order. Copied.</param>
  /// <returns>The result.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="issues"/> or one of its items is <see langword="null"/>.</exception>
  public static LilResult FromIssues(IEnumerable<LilIssue> issues)
  {
    if (issues is null) throw new ArgumentNullException(nameof(issues));

    var copy = issues.ToArray();
    if (copy.Length == 0) return SuccessWithoutIssues;
    if (copy.Any(issue => issue is null))
      throw new ArgumentNullException(nameof(issues), "Issues must not contain null items.");

    return new LilResult(copy);
  }

  /// <summary>
  /// Describes all issues, one line per issue (see <see cref="LilIssue.ToString"/>).
  /// </summary>
  /// <returns>The description; empty when there are no issues.</returns>
  public string Summary() => string.Join("\n", Issues.Select(issue => issue.ToString()));

  /// <inheritdoc/>
  public bool Equals(LilResult? other)
  {
    if (other is null) return false;
    if (ReferenceEquals(this, other)) return true;
    return Issues.SequenceEqual(other.Issues);
  }

  /// <inheritdoc/>
  public override int GetHashCode()
  {
    var hash = new HashCode();
    foreach (var issue in Issues) hash.Add(issue);
    return hash.ToHashCode();
  }
}
