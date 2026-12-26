using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Status;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Validation;

/// <summary>
/// Mutable accumulator of <see cref="LilIssue"/>s used by validators while they run; turned into
/// an immutable <see cref="LilResult"/> by <see cref="ToResult"/>.
/// </summary>
/// <remarks>
/// <para>Keeps issues in the order they were added, so output is deterministic. Not thread-safe.</para>
/// <para>
/// Flood control: with a positive cap, at most that many issues are kept per code and severity.
/// Further ones are only counted, and <see cref="ToResult"/> appends one summary issue per capped
/// code and severity ("… and N more"), in the order the cap was first exceeded. A capped error still
/// fails the result.
/// </para>
/// </remarks>
internal sealed class IssueCollector
{
  /// <summary>Issues in reporting order.</summary>
  private readonly List<LilIssue> _issues = [];

  /// <summary>Most issues kept per code and severity; 0 = unlimited.</summary>
  private readonly int _maxIssuesPerCode;

  /// <summary>Issues reported so far per code and severity, kept or not; filled only with a cap.</summary>
  private readonly Dictionary<(EnIssueCode Code, EnIssueSeverity Severity), int> _reportedCounts = [];

  /// <summary>Codes and severities whose cap was exceeded, in the order it first happened.</summary>
  private readonly List<(EnIssueCode Code, EnIssueSeverity Severity)> _capped = [];

  /// <summary>Initializes a new collector.</summary>
  /// <param name="maxIssuesPerCode">Most issues kept per code and severity; 0 (default) = unlimited.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxIssuesPerCode"/> is negative.</exception>
  public IssueCollector(int maxIssuesPerCode = 0)
  {
    if (maxIssuesPerCode < 0)
      throw new ArgumentOutOfRangeException(nameof(maxIssuesPerCode), maxIssuesPerCode, "The issue cap must not be negative (0 = unlimited).");
    _maxIssuesPerCode = maxIssuesPerCode;
  }

  /// <summary>True when at least one error was reported (kept or capped); warnings do not count.</summary>
  public bool HasErrors { get; private set; }

  /// <summary>Number of issues kept so far (capped issues and summaries not included).</summary>
  public int Count => _issues.Count;

  /// <summary>Adds an error.</summary>
  /// <param name="code">Code of the error.</param>
  /// <param name="message">Non-empty description.</param>
  /// <param name="subjects">Objects involved.</param>
  public void Error(EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    Add(EnIssueSeverity.Error, code, message, subjects);
    HasErrors = true;
  }

  /// <summary>Adds a warning.</summary>
  /// <param name="code">Code of the warning.</param>
  /// <param name="message">Non-empty description.</param>
  /// <param name="subjects">Objects involved.</param>
  public void Warn(EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    Add(EnIssueSeverity.Warning, code, message, subjects);
  }

  /// <summary>Creates an immutable snapshot of the issues added so far, with one summary per capped code and severity.</summary>
  /// <returns>The result; later additions to this collector do not change it.</returns>
  public LilResult ToResult()
  {
    if (_capped.Count == 0) return LilResult.FromIssues(_issues);

    var issues = new List<LilIssue>(_issues);
    foreach (var key in _capped)
    {
      var omitted = _reportedCounts[key] - _maxIssuesPerCode;
      issues.Add(new LilIssue(key.Severity, key.Code, Invariant($"… and {omitted} more {key.Code} issue(s) not listed (cap {_maxIssuesPerCode} per code).")));
    }

    return LilResult.FromIssues(issues);
  }

  /// <summary>Keeps the issue, or only counts it when its code and severity reached the cap.</summary>
  /// <param name="severity">Severity.</param>
  /// <param name="code">Code.</param>
  /// <param name="message">Non-empty description.</param>
  /// <param name="subjects">Objects involved.</param>
  private void Add(EnIssueSeverity severity, EnIssueCode code, string message, LilIssueSubject[] subjects)
  {
    // Built first, so an invalid issue throws even when it would be capped.
    var issue = new LilIssue(severity, code, message, subjects);
    if (_maxIssuesPerCode > 0)
    {
      var key = (code, severity);
      var reported = _reportedCounts.TryGetValue(key, out var count) ? count + 1 : 1;
      _reportedCounts[key] = reported;
      if (reported > _maxIssuesPerCode)
      {
        if (reported == _maxIssuesPerCode + 1) _capped.Add(key);
        return;
      }
    }

    _issues.Add(issue);
  }
}
