using LostInLimbo.LevelGen.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Data.Status;

/// <summary>Tests <see cref="LilResult"/>, <see cref="LilIssue"/> and <see cref="LilIssueSubject"/>.</summary>
public sealed class LilResultTests
{
  /// <summary>Creates a warning issue.</summary>
  private static LilIssue Warning(string message = "Odd.") => new(EnIssueSeverity.Warning, EnIssueCode.DebugWarning, message);

  /// <summary>Creates an error issue.</summary>
  private static LilIssue Error(string message = "Broken.") => new(EnIssueSeverity.Error, EnIssueCode.DebugFailure, message);

  /// <summary>Tests factories and the success rule.</summary>
  public sealed class SuccessTests
  {
    [Fact]
    public void Succeed_HasNoIssues()
    {
      // Act: Create a success.
      var result = LilResult.Succeed();

      // Assert: Successful and empty.
      Assert.True(result.Success, "Empty result should succeed.");
      Assert.Empty(result.Issues);
      Assert.Empty(result.Errors);
      Assert.Empty(result.Warnings);
      Assert.False(result.HasWarnings, "Empty result should have no warnings.");
      Assert.Equal("", result.Summary());
    }

    [Fact]
    public void Fail_HoldsSingleErrorWithSubjects()
    {
      // Arrange: A node subject.
      var subject = LilIssueSubject.Node(new Guid(1, 0, 0, new byte[8]));

      // Act: Create a failure.
      var result = LilResult.Fail(EnIssueCode.GraphEmpty, "Graph has no nodes.", subject);

      // Assert: One error carrying code, message and subject.
      Assert.False(result.Success, "Result with an error should fail.");
      var issue = Assert.Single(result.Issues);
      Assert.Equal(EnIssueSeverity.Error, issue.Severity);
      Assert.Equal(EnIssueCode.GraphEmpty, issue.Code);
      Assert.Equal("Graph has no nodes.", issue.Message);
      Assert.Equal([subject], issue.Subjects);
      Assert.Same(issue, Assert.Single(result.Errors));
    }

    [Fact]
    public void FromIssues_WarningsOnly_Succeeds()
    {
      // Act: Result with two warnings.
      var result = LilResult.FromIssues([Warning("A."), Warning("B.")]);

      // Assert: Warnings never fail a result.
      Assert.True(result.Success, "Warnings alone should not fail a result.");
      Assert.True(result.HasWarnings, "Result should report its warnings.");
      Assert.Equal(2, result.Warnings.Count);
      Assert.Empty(result.Errors);
    }

    [Fact]
    public void FromIssues_WarningAndError_FailsAndKeepsOrder()
    {
      // Arrange: Warning reported before the error.
      var warning = Warning();
      var error = Error();

      // Act: Build the result.
      var result = LilResult.FromIssues([warning, error]);

      // Assert: One error is enough to fail; reporting order is kept.
      Assert.False(result.Success, "Result with an error should fail.");
      Assert.Equal([warning, error], result.Issues);
      Assert.Equal([error], result.Errors);
      Assert.Equal([warning], result.Warnings);
    }

    [Fact]
    public void FromIssues_CopiesInput()
    {
      // Arrange: A mutable source list.
      var source = new System.Collections.Generic.List<LilIssue> { Error() };

      // Act: Build the result, then change the source.
      var result = LilResult.FromIssues(source);
      source.Add(Warning());

      // Assert: The result is unaffected.
      Assert.Single(result.Issues);
    }

    [Fact]
    public void Summary_ListsOneLinePerIssue()
    {
      // Act: Summary of an error and a warning.
      var summary = LilResult.FromIssues([Error("Broken."), Warning("Odd.")]).Summary();

      // Assert: Severity, code and message per line.
      Assert.Equal("Error DebugFailure: Broken.\nWarning DebugWarning: Odd.", summary);
    }
  }

  /// <summary>Tests input validation.</summary>
  public sealed class ValidationTests
  {
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Issue_WithEmptyMessage_ThrowsArgumentException(string message)
    {
      // Act + Assert: Empty messages are rejected.
      Assert.Throws<ArgumentException>("message", () => new LilIssue(EnIssueSeverity.Error, EnIssueCode.DebugFailure, message));
    }

    [Fact]
    public void Issue_WithUndefinedSeverity_ThrowsArgumentOutOfRangeException()
    {
      // Act + Assert: Default (0) severity is not defined.
      Assert.Throws<ArgumentOutOfRangeException>("severity", () => new LilIssue(default, EnIssueCode.DebugFailure, "Broken."));
    }

    [Fact]
    public void Issue_WithUndefinedCode_ThrowsArgumentOutOfRangeException()
    {
      // Act + Assert: Default (0) code is not defined.
      Assert.Throws<ArgumentOutOfRangeException>("code", () => new LilIssue(EnIssueSeverity.Error, default, "Broken."));
    }

    [Fact]
    public void FromIssues_WithNullItem_ThrowsArgumentNullException()
    {
      // Act + Assert: Null items are rejected.
      Assert.Throws<ArgumentNullException>(() => LilResult.FromIssues([Error(), null!]));
    }

    [Fact]
    public void Issue_WithNullSubjects_HasEmptySubjects()
    {
      // Act: Issue created without subjects.
      var issue = new LilIssue(EnIssueSeverity.Error, EnIssueCode.DebugFailure, "Broken.", null);

      // Assert: Empty, never null.
      Assert.Empty(issue.Subjects);
    }
  }

  /// <summary>Tests structural equality.</summary>
  public sealed class EqualityTests
  {
    [Fact]
    public void Results_WithEqualIssues_AreEqual()
    {
      // Arrange: Two results built separately from equal issues with subjects.
      var id = new Guid(7, 0, 0, new byte[8]);
      LilResult Build() => LilResult.Fail(EnIssueCode.NodesUnreachable, "1 node(s) unreachable.", LilIssueSubject.Node(id));

      // Act: Build both.
      var first = Build();
      var second = Build();

      // Assert: Equal by value, including subjects, with equal hash codes.
      Assert.Equal(first, second);
      Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    [Fact]
    public void Issues_WithDifferentSubjects_AreNotEqual()
    {
      // Arrange: Same issue pointing at a node vs. an edge with the same id.
      var id = new Guid(7, 0, 0, new byte[8]);
      var node = new LilIssue(EnIssueSeverity.Error, EnIssueCode.DebugFailure, "Broken.", [LilIssueSubject.Node(id)]);
      var edge = new LilIssue(EnIssueSeverity.Error, EnIssueCode.DebugFailure, "Broken.", [LilIssueSubject.Edge(id)]);

      // Assert: Subjects are part of equality.
      Assert.NotEqual(node, edge);
    }

    [Fact]
    public void Subject_Factories_SetKindAndGraphId()
    {
      // Arrange: Some id.
      var id = new Guid(3, 0, 0, new byte[8]);

      // Assert: Each factory sets its kind and leaves the map id at 0.
      Assert.Equal(new LilIssueSubject(EnIssueSubjectKind.Node, id, 0), LilIssueSubject.Node(id));
      Assert.Equal(new LilIssueSubject(EnIssueSubjectKind.Edge, id, 0), LilIssueSubject.Edge(id));
      Assert.Equal(new LilIssueSubject(EnIssueSubjectKind.Poi, id, 0), LilIssueSubject.Poi(id));
    }
  }
}
