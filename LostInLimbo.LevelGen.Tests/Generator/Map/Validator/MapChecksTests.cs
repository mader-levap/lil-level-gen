using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Generator.Validation;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Validator;

/// <summary>Tests <see cref="MapChecks"/>.</summary>
public sealed class MapChecksTests
{
  /// <summary>Tests <see cref="MapChecks.RunChecks"/>.</summary>
  public sealed class RunChecksTests
  {
    [Fact]
    public void RunChecks_RunsEveryCheckInOrder()
    {
      // Arrange: Three checks recording when they ran.
      var ran = new List<int>();

      // Act: Run them.
      MapChecks.RunChecks(new LilMap(), new IssueCollector(), CancellationToken.None,
        (_, _, _) => ran.Add(1), (_, _, _) => ran.Add(2), (_, _, _) => ran.Add(3));

      // Assert: Each ran once, in the given order.
      Assert.Equal([1, 2, 3], ran);
    }

    [Fact]
    public void RunChecks_PassesMapIssuesAndToken()
    {
      // Arrange: Inputs to hand through, and a check capturing what it got.
      var map = new LilMap();
      var issues = new IssueCollector();
      using var source = new CancellationTokenSource();
      (LilMap Map, IssueCollector Issues, CancellationToken Token)? seen = null;

      // Act: Run the capturing check.
      MapChecks.RunChecks(map, issues, source.Token, (m, i, t) => seen = (m, i, t));

      // Assert: The check received exactly the given inputs.
      Assert.NotNull(seen);
      Assert.Same(map, seen.Value.Map);
      Assert.Same(issues, seen.Value.Issues);
      Assert.Equal(source.Token, seen.Value.Token);
    }

    [Fact]
    public void RunChecks_WhenCancelled_ThrowsBeforeTheNextCheck()
    {
      // Arrange: A first check that cancels, and a second that must not run.
      using var source = new CancellationTokenSource();
      var secondRan = false;

      // Act/Assert: Cancellation stops the run before the second check.
      Assert.ThrowsAny<OperationCanceledException>(() => MapChecks.RunChecks(new LilMap(), new IssueCollector(), source.Token,
        (_, _, _) => source.Cancel(), (_, _, _) => secondRan = true));
      Assert.False(secondRan, "The check after the cancellation should not run.");
    }
  }

  /// <summary>Tests <see cref="MapChecks.ReportBoundsNotTight"/>.</summary>
  public sealed class ReportBoundsNotTightTests
  {
    /// <summary>Stored box of the reports.</summary>
    private static readonly LilBox Stored = new(new LilPoint(0, 0, 0), new LilPoint(4, 4, 2));

    /// <summary>Tight box of the reports.</summary>
    private static readonly LilBox Tight = new(new LilPoint(1, 1, 0), new LilPoint(2, 2, 1));

    /// <summary>Reports one bounds error for area 5 in space 3 and returns the single issue.</summary>
    private static LilIssue Report(LilBox? stored, LilBox? expected)
    {
      var issues = new IssueCollector();
      MapChecks.ReportBoundsNotTight(issues, EnIssueCode.MapAreaBoundsNotTight, LilIssueSubject.Area(5), "Area 5",
        "its cells", 3, stored, expected);
      return Assert.Single(issues.ToResult().Issues);
    }

    [Fact]
    public void ReportBoundsNotTight_WithBothBoxes_ReportsOwnerStoredAndTight()
    {
      // Act: Report a stale stored box.
      var issue = Report(Stored, Tight);

      // Assert: An error with the owner, then both boxes in the owner's space, and both boxes in the message.
      Assert.True(issue.IsError, "The report should be an error.");
      Assert.Equal(EnIssueCode.MapAreaBoundsNotTight, issue.Code);
      Assert.Equal([LilIssueSubject.Area(5), LilIssueSubject.Cells(3, Stored), LilIssueSubject.Cells(3, Tight)], issue.Subjects);
      Assert.StartsWith("Area 5 has Bounds ", issue.Message);
      Assert.Contains("; its cells span ", issue.Message);
    }

    [Fact]
    public void ReportBoundsNotTight_WithNullStored_OmitsStoredSubject()
    {
      // Act: Report missing stored bounds.
      var issue = Report(null, Tight);

      // Assert: Only the owner and the tight box.
      Assert.Equal([LilIssueSubject.Area(5), LilIssueSubject.Cells(3, Tight)], issue.Subjects);
    }

    [Fact]
    public void ReportBoundsNotTight_WithNullExpected_OmitsTightSubject()
    {
      // Act: Report stored bounds where no cells are in use.
      var issue = Report(Stored, null);

      // Assert: Only the owner and the stored box.
      Assert.Equal([LilIssueSubject.Area(5), LilIssueSubject.Cells(3, Stored)], issue.Subjects);
    }
  }
}
