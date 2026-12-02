using LostInLimbo.LevelGen.Data.Status;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// Tests the code-and-subject assertions of <see cref="IssueAssert"/>: each passes on a matching result and
/// fails when the count, code, subjects or success differ.
/// </summary>
public sealed class IssueAssertTests
{
  /// <summary>Two distinct subjects.</summary>
  private static readonly LilIssueSubject First = LilIssueSubject.Area(1), Second = LilIssueSubject.Area(2);

  /// <summary>Creates an error issue.</summary>
  private static LilIssue Error(EnIssueCode code, params LilIssueSubject[] subjects) => new(EnIssueSeverity.Error, code, "Broken.", subjects);

  /// <summary>Creates a warning issue.</summary>
  private static LilIssue Warning() => new(EnIssueSeverity.Warning, EnIssueCode.DebugWarning, "Odd.");

  /// <summary>Creates a result from issues.</summary>
  private static LilResult Result(params LilIssue[] issues) => LilResult.FromIssues(issues);

  /// <summary>Asserts that the assertion fails.</summary>
  private static void Fails(Action assertion) => Assert.ThrowsAny<XunitException>(assertion);

  /// <summary><see cref="IssueAssert.SingleIssue"/>.</summary>
  public sealed class SingleIssueTests
  {
    [Fact]
    public void SingleIssue_Matching_PassesAndReturnsIssue()
    {
      // Arrange: One error with two subjects.
      var issue = Error(EnIssueCode.DebugFailure, First, Second);

      // Act: Assert it.
      var returned = IssueAssert.SingleIssue(Result(issue), EnIssueCode.DebugFailure, First, Second);

      // Assert: The issue is handed back.
      Assert.Same(issue, returned);
    }

    [Fact]
    public void SingleIssue_NoSubjectsExpectedOrPresent_Passes()
    {
      // Act/Assert: No subjects on either side match.
      IssueAssert.SingleIssue(Result(Error(EnIssueCode.DebugFailure)), EnIssueCode.DebugFailure);
    }

    [Fact]
    public void SingleIssue_Mismatches_Fail()
    {
      // Arrange: A matching issue to break in each case.
      var issue = Error(EnIssueCode.DebugFailure, First);

      // Act/Assert: A second issue, a wrong code, wrong or missing subjects, an unexpected subject, a success.
      Fails(() => IssueAssert.SingleIssue(Result(issue, issue), EnIssueCode.DebugFailure, First));
      Fails(() => IssueAssert.SingleIssue(Result(issue), EnIssueCode.GraphEmpty, First));
      Fails(() => IssueAssert.SingleIssue(Result(issue), EnIssueCode.DebugFailure, Second));
      Fails(() => IssueAssert.SingleIssue(Result(Error(EnIssueCode.DebugFailure)), EnIssueCode.DebugFailure, First));
      Fails(() => IssueAssert.SingleIssue(Result(issue), EnIssueCode.DebugFailure));
      Fails(() => IssueAssert.SingleIssue(Result(Warning()), EnIssueCode.DebugWarning));
    }
  }

  /// <summary><see cref="IssueAssert.Contains"/>.</summary>
  public sealed class ContainsTests
  {
    [Fact]
    public void Contains_OneOfSeveralMatches_Passes()
    {
      // Act/Assert: The second issue matches.
      IssueAssert.Contains(Result(Error(EnIssueCode.GraphEmpty), Error(EnIssueCode.DebugFailure, First, Second)), EnIssueCode.DebugFailure, First, Second);
    }

    [Fact]
    public void Contains_Mismatches_Fail()
    {
      // Arrange: One error on two subjects.
      var result = Result(Error(EnIssueCode.DebugFailure, First, Second));

      // Act/Assert: Code only, subjects reordered, a subset, a wrong code.
      Fails(() => IssueAssert.Contains(result, EnIssueCode.DebugFailure));
      Fails(() => IssueAssert.Contains(result, EnIssueCode.DebugFailure, Second, First));
      Fails(() => IssueAssert.Contains(result, EnIssueCode.DebugFailure, First));
      Fails(() => IssueAssert.Contains(result, EnIssueCode.GraphEmpty, First, Second));
    }
  }

  /// <summary><see cref="IssueAssert.Success"/>.</summary>
  public sealed class SuccessTests
  {
    [Fact]
    public void Success_WarningsOnly_Passes()
    {
      // Act/Assert: Warnings do not fail a result.
      IssueAssert.Success(Result(Warning()));
    }

    [Fact]
    public void Success_WithError_Fails()
    {
      // Act/Assert: An error does.
      Fails(() => IssueAssert.Success(Result(Warning(), Error(EnIssueCode.DebugFailure))));
    }
  }

  /// <summary><see cref="IssueAssert.OnlyCode"/>.</summary>
  public sealed class OnlyCodeTests
  {
    [Fact]
    public void OnlyCode_Matching_Passes()
    {
      // Act/Assert: Two issues of the code.
      IssueAssert.OnlyCode(Result(Error(EnIssueCode.DebugFailure, First), Error(EnIssueCode.DebugFailure, Second)), EnIssueCode.DebugFailure, 2);
    }

    [Fact]
    public void OnlyCode_Mismatches_Fail()
    {
      // Act/Assert: A wrong count, a mixed code.
      Fails(() => IssueAssert.OnlyCode(Result(Error(EnIssueCode.DebugFailure)), EnIssueCode.DebugFailure, 2));
      Fails(() => IssueAssert.OnlyCode(Result(Error(EnIssueCode.DebugFailure), Error(EnIssueCode.GraphEmpty)), EnIssueCode.DebugFailure, 2));
    }
  }
}
