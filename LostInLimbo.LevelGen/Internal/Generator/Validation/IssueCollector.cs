using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Internal.Generator.Validation;

/// <summary>
/// Mutable accumulator of <see cref="LilIssue"/>s used by validators while they run; turned into
/// an immutable <see cref="LilResult"/> by <see cref="ToResult"/>.
/// </summary>
/// <remarks>Keeps issues in the order they were added, so output is deterministic. Not thread-safe.</remarks>
internal sealed class IssueCollector
{
  /// <summary>Issues in reporting order.</summary>
  private readonly List<LilIssue> _issues = [];

  /// <summary>True when at least one error was added; warnings do not count.</summary>
  public bool HasErrors { get; private set; }

  /// <summary>Number of issues added so far.</summary>
  public int Count => _issues.Count;

  /// <summary>Adds an error.</summary>
  /// <param name="code">Code of the error.</param>
  /// <param name="message">Non-empty description.</param>
  /// <param name="subjects">Objects involved.</param>
  public void Error(EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    _issues.Add(new LilIssue(EnIssueSeverity.Error, code, message, subjects));
    HasErrors = true;
  }

  /// <summary>Adds a warning.</summary>
  /// <param name="code">Code of the warning.</param>
  /// <param name="message">Non-empty description.</param>
  /// <param name="subjects">Objects involved.</param>
  public void Warn(EnIssueCode code, string message, params LilIssueSubject[] subjects)
  {
    _issues.Add(new LilIssue(EnIssueSeverity.Warning, code, message, subjects));
  }

  /// <summary>Creates an immutable snapshot of the issues added so far.</summary>
  /// <returns>The result; later additions to this collector do not change it.</returns>
  public LilResult ToResult() => LilResult.FromIssues(_issues);
}
