using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// One problem found by a validator or a generation pass: severity, stable code, human-readable
/// message and the objects involved.
/// </summary>
/// <remarks>
/// Immutable. Equality is structural, including <see cref="Subjects"/> compared element by element
/// in order.
/// </remarks>
public sealed record LilIssue
{
  /// <summary>
  /// Initializes a new instance of the <see cref="LilIssue"/> record.
  /// </summary>
  /// <param name="severity">Value for <see cref="Severity"/>; must be a defined value.</param>
  /// <param name="code">Value for <see cref="Code"/>; must be a defined value.</param>
  /// <param name="message">Value for <see cref="Message"/>; must not be empty.</param>
  /// <param name="subjects">Value for <see cref="Subjects"/>; <see langword="null"/> means none. Copied.</param>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="severity"/> or <paramref name="code"/> is not defined.</exception>
  /// <exception cref="ArgumentException"><paramref name="message"/> is null, empty or whitespace.</exception>
  public LilIssue(EnIssueSeverity severity, EnIssueCode code, string message, IEnumerable<LilIssueSubject>? subjects = null)
  {
    if (!Enum.IsDefined(typeof(EnIssueSeverity), severity))
      throw new ArgumentOutOfRangeException(nameof(severity), severity, "Issue severity must be a defined value.");
    if (!Enum.IsDefined(typeof(EnIssueCode), code))
      throw new ArgumentOutOfRangeException(nameof(code), code, "Issue code must be a defined value.");
    if (string.IsNullOrWhiteSpace(message))
      throw new ArgumentException("Issue message must not be empty.", nameof(message));

    Severity = severity;
    Code = code;
    Message = message;
    Subjects = subjects?.ToArray() ?? [];
  }

  /// <summary>Severity; only <see cref="EnIssueSeverity.Error"/> fails a result.</summary>
  public EnIssueSeverity Severity { get; }

  /// <summary>Stable kind of the issue; match on this rather than on <see cref="Message"/>.</summary>
  public EnIssueCode Code { get; }

  /// <summary>Human-readable description.</summary>
  public string Message { get; }

  /// <summary>Objects involved, in the order the check found them; empty when not tied to objects.</summary>
  public IReadOnlyList<LilIssueSubject> Subjects { get; }

  /// <summary>True for <see cref="EnIssueSeverity.Error"/>.</summary>
  public bool IsError => Severity == EnIssueSeverity.Error;

  /// <inheritdoc/>
  public bool Equals(LilIssue? other)
  {
    if (other is null) return false;
    if (ReferenceEquals(this, other)) return true;
    return Severity == other.Severity
           && Code == other.Code
           && Message == other.Message
           && Subjects.SequenceEqual(other.Subjects);
  }

  /// <inheritdoc/>
  public override int GetHashCode()
  {
    var hash = new HashCode();
    hash.Add(Severity);
    hash.Add(Code);
    hash.Add(Message);
    foreach (var subject in Subjects) hash.Add(subject);
    return hash.ToHashCode();
  }

  /// <summary>One-line description, e.g. <c>Error NodeIdDuplicate: Duplicate node id ...</c>.</summary>
  /// <returns>The description.</returns>
  public override string ToString() => $"{Severity} {Code}: {Message}";
}
