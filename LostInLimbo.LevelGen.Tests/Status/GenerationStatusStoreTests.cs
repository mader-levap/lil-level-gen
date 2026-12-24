using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Status;
using LostInLimbo.LevelGen.Internal.Status.Data;

namespace LostInLimbo.LevelGen.Tests.Status;

/// <summary>
/// Tests the generation status store, grouped into suites by API area: publish/read
/// snapshots, run claims, idle resets and the concurrency guarantees.
/// </summary>
/// <remarks>
/// The concurrency suite spawns threads with barriers, so every suite is pinned to the
/// <c>GenerationStatusStoreTests</c> xunit collection, so the suites never run in parallel
/// with each other.
/// </remarks>
public sealed class GenerationStatusStoreTests
{
  /// <summary>
  /// Tests <see cref="GenerationStatusStore.Current"/>, <see cref="GenerationStatusStore.Publish"/> and world pairing in
  /// snapshots.
  /// </summary>
  [Collection("GenerationStatusStoreTests")]
  public sealed class PublishTests
  {
    [Fact]
    public void Current_Initially_ReturnsNoneResult()
    {
      // Arrange: Fresh store.
      var store = new GenerationStatusStore();

      // Act/Assert: Store starts with result None (never ran).
      Assert.Equal(EnGenResult.None, store.Current.Result);
      Assert.Null(store.Current.Error);
    }

    [Fact]
    public void Publish_ReplacesWholeSnapshot()
    {
      // Arrange: Fresh store.
      var store = new GenerationStatusStore();
      var published = new GenerationStatus { Result = EnGenResult.Finished };

      // Act: Publish a new snapshot.
      store.Publish(published);

      // Assert: Reading returns exactly the published snapshot.
      Assert.Same(published, store.Current);
    }

    [Fact]
    public void Publish_WithWorld_PairsWorldWithStatusAsOneSnapshot()
    {
      // Arrange: Fresh store and a world instance to pair with a terminal status.
      var store = new GenerationStatusStore();
      var world = new LilWorld();

      // Act: Publish a paused snapshot that exposes its world.
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused }, world);

      // Assert: Status and world come from one read and describe the same run.
      var snapshot = store.CurrentSnapshot;
      Assert.Equal(EnGenResult.Paused, snapshot.Status.Result);
      Assert.Same(world, snapshot.World);
      Assert.Same(snapshot.Status, store.Current);
    }

    [Fact]
    public void Publish_WithoutWorld_KeepsWorldHidden()
    {
      // Arrange: Fresh store and a status that must not expose a world.
      var store = new GenerationStatusStore();

      // Act: Publish without pairing a world (the world argument is left out).
      store.Publish(new GenerationStatus { Result = EnGenResult.Cancelled });

      // Assert: The snapshot carries no world alongside the status.
      var snapshot = store.CurrentSnapshot;
      Assert.Equal(EnGenResult.Cancelled, snapshot.Status.Result);
      Assert.Null(snapshot.World);
    }
  }

  /// <summary>
  /// Tests <see cref="GenerationStatusStore.TryBeginRun"/>, <see cref="GenerationStatusStore.TryBeginResume"/>,
  /// <see cref="GenerationStatusStore.TryRestorePaused"/> and claim-id bumping.
  /// </summary>
  [Collection("GenerationStatusStoreTests")]
  public sealed class ClaimTests
  {
    [Fact]
    public void TryBeginRun_WhenIdle_ReturnsTrueAndMarksRunning()
    {
      // Arrange: Fresh store.
      var store = new GenerationStatusStore();

      // Act: Claim the run.
      var claimed = store.TryBeginRun();

      // Assert: Claim succeeded and store now reports running.
      Assert.True(claimed, "Claim was refused.");
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public void TryBeginRun_WhileRunning_ReturnsFalse()
    {
      // Arrange: Store already claims a run.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");

      // Act: Attempting a second claim.
      var claimed = store.TryBeginRun();

      // Assert: Second claim is refused.
      Assert.False(claimed, "Claim should be refused.");
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public void TryBeginRun_AfterFinished_SucceedsAgain()
    {
      // Arrange: Store finished a run successfully.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished });

      // Act: Claim a new run.
      var claimed = store.TryBeginRun();

      // Assert: New claim succeeds.
      Assert.True(claimed, "Claim was refused.");
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public void TryBeginRun_AfterError_SucceedsAgain()
    {
      // Arrange: Store finished a failed run.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Error, Error = new InvalidOperationException() });

      // Act: Claim a new run.
      var claimed = store.TryBeginRun();

      // Assert: New claim succeeds and clears the previous error.
      Assert.True(claimed, "Claim was refused.");
      Assert.Equal(EnGenResult.Running, store.Current.Result);
      Assert.Null(store.Current.Error);
    }

    [Fact]
    public void TryBeginRun_AfterTerminalWithWorld_DropsWorldFromSnapshot()
    {
      // Arrange: Store whose terminal snapshot exposes a world.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished }, new LilWorld());

      // Act: Claim the next run.
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");

      // Assert: The claim replaces the whole pair, so the new run's Running status never keeps
      // the previous run's world attached.
      var snapshot = store.CurrentSnapshot;
      Assert.Equal(EnGenResult.Running, snapshot.Status.Result);
      Assert.Null(snapshot.World);
    }

    [Fact]
    public void TryBeginResume_WhenPaused_ReturnsTrueAndMarksRunning()
    {
      // Arrange: Store has a paused run.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused });

      // Act: Claim the resume.
      var claimed = store.TryBeginResume(out _);

      // Assert: Claim succeeded and store now reports running.
      Assert.True(claimed, "Claim was refused.");
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public void TryBeginResume_WhenPaused_KeepsPausedCompletion()
    {
      // Arrange: Store has a run paused halfway through.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused, Completion = 0.5f });

      // Act: Claim the resume.
      Assert.True(store.TryBeginResume(out _), "TryBeginResume was refused.");

      // Assert: The resumed run continues from the paused progress instead of dropping to 0.
      Assert.Equal(EnGenResult.Running, store.Current.Result);
      Assert.Equal(0.5f, store.Current.Completion);
    }

    /// <summary>A paused status with every field that a resume keeps set to a non-default value.</summary>
    private static GenerationStatus FullPausedStatus() => new()
    {
      Result = EnGenResult.Paused,
      Seed = 7L,
      Completion = 0.5f,
      Elapsed = TimeSpan.FromSeconds(3),
      ValidationIssues = [new LilIssue(EnIssueSeverity.Warning, EnIssueCode.DebugFailure, "Test warning.")],
    };

    [Fact]
    public void TryBeginResume_WhenPaused_KeepsWholeStatusExceptResult()
    {
      // Arrange: Store has a paused run that reported progress, elapsed time and a warning.
      var store = new GenerationStatusStore();
      var paused = FullPausedStatus();
      store.Publish(paused);

      // Act: Claim the resume.
      Assert.True(store.TryBeginResume(out _), "TryBeginResume was refused.");

      // Assert: Only the result changed. Comparing whole records covers fields added later too.
      var resumed = store.Current;
      Assert.True(resumed.Elapsed == paused.Elapsed, $"Elapsed: {resumed.Elapsed}, expected {paused.Elapsed}.");
      Assert.True(resumed.ValidationIssues.SequenceEqual(paused.ValidationIssues), $"Issues: {resumed.ValidationIssues.Count}, expected the paused warning.");
      Assert.True(resumed == paused with { Result = EnGenResult.Running }, $"Resumed status: {resumed}.");
    }

    [Fact]
    public void TryBeginResume_AfterFailedResume_HandsOutPausedSnapshotAndClearsError()
    {
      // Arrange: A paused run with a world and the reason of an earlier failed resume.
      var store = new GenerationStatusStore();
      store.Publish(FullPausedStatus() with { Error = new InvalidOperationException("Launch failure.") }, new LilWorld());
      var before = store.CurrentSnapshot;

      // Act: Claim the resume, then try once more.
      Assert.True(store.TryBeginResume(out var paused), "TryBeginResume was refused.");
      Assert.False(store.TryBeginResume(out var refused), "A running run was resumed.");

      // Assert: The very snapshot that was replaced, a clean running status, and nothing for a refusal.
      Assert.Same(before, paused);
      Assert.True(store.Current is { Result: EnGenResult.Running, Error: null }, $"Status: {store.Current}.");
      Assert.True(refused is null, "A refused claim handed out a snapshot.");
    }

    [Fact]
    public void TryBeginRun_AfterPausedRun_ResetsElapsedAndIssues()
    {
      // Arrange: Store has a paused run that reported elapsed time and a warning.
      var store = new GenerationStatusStore();
      store.Publish(FullPausedStatus());

      // Act: Claim a fresh run instead of resuming.
      Assert.True(store.TryBeginRun(2L), "TryBeginRun was refused.");

      // Assert: Nothing of the paused run is left.
      Assert.True(store.Current.Elapsed == TimeSpan.Zero, $"Elapsed: {store.Current.Elapsed}.");
      Assert.True(store.Current.ValidationIssues.Count == 0, $"Issues: {store.Current.ValidationIssues.Count}.");
    }

    [Fact]
    public void TryBeginRun_WithSeed_PublishesRunningStatusWithSeed()
    {
      // Arrange: Fresh store and the seed of the run about to be claimed.
      var store = new GenerationStatusStore();
      const long seed = 1234L;

      // Act: Claim a fresh run with the seed.
      Assert.True(store.TryBeginRun(seed), "TryBeginRun was refused.");

      // Assert: The Running status already reports the seed of the claimed run.
      Assert.Equal(EnGenResult.Running, store.Current.Result);
      Assert.Equal(seed, store.Current.Seed);
    }

    [Fact]
    public void TryBeginRun_AfterRunWithOtherSeed_ReportsNewSeed()
    {
      // Arrange: Store has a finished run with one seed.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished, Seed = 1L });

      // Act: Claim a fresh run with a different seed.
      Assert.True(store.TryBeginRun(2L), "TryBeginRun was refused.");

      // Assert: The new run reports its own seed, not the previous one.
      Assert.Equal(2L, store.Current.Seed);
    }

    [Fact]
    public void TryBeginResume_KeepsSeedOfPausedRun()
    {
      // Arrange: Store has a paused run with a known seed.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused, Seed = -42L });

      // Act: Claim the resume.
      Assert.True(store.TryBeginResume(out _), "TryBeginResume was refused.");

      // Assert: The resumed run continues with the paused run's seed.
      Assert.Equal(EnGenResult.Running, store.Current.Result);
      Assert.Equal(-42L, store.Current.Seed);
    }

    [Fact]
    public void TryBeginRun_AfterPartialRun_ResetsCompletionToZero()
    {
      // Arrange: Store has a run that was canceled halfway through.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Cancelled, Completion = 0.5f });

      // Act: Claim a fresh run.
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");

      // Assert: A fresh run starts from zero progress.
      Assert.Equal(EnGenResult.Running, store.Current.Result);
      Assert.Equal(0.0f, store.Current.Completion);
    }

    [Theory]
    [InlineData(EnGenResult.None)]
    [InlineData(EnGenResult.Running)]
    [InlineData(EnGenResult.Finished)]
    [InlineData(EnGenResult.ValidationError)]
    [InlineData(EnGenResult.Error)]
    [InlineData(EnGenResult.Cancelled)]
    public void TryBeginResume_WhenNotPaused_ReturnsFalse(EnGenResult result)
    {
      // Arrange: Store is in the given non-paused state (with an exception or a validation error when needed,
      // respecting the documented GenerationStatus invariants).
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus
      {
        Result = result,
        Error = result == EnGenResult.Error ? new InvalidOperationException() : null,
        ValidationIssues = result == EnGenResult.ValidationError
          ? [new LilIssue(EnIssueSeverity.Error, EnIssueCode.DebugFailure, "Test error.")]
          : [],
      });

      // Act: Attempting to claim a resume.
      var claimed = store.TryBeginResume(out _);

      // Assert: Claim is refused and the status is left untouched.
      Assert.False(claimed, "Claim should be refused.");
      Assert.Equal(result, store.Current.Result);
    }

    [Fact]
    public void TryBeginResume_AfterPausedWithWorld_DropsWorldFromSnapshot()
    {
      // Arrange: Store whose paused snapshot exposes the partial world of the paused run.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused }, new LilWorld());

      // Act: Claim the resume.
      Assert.True(store.TryBeginResume(out _), "TryBeginResume was refused.");

      // Assert: The claim replaces the whole pair, so the new run's Running status never keeps
      // the paused run's world attached.
      var snapshot = store.CurrentSnapshot;
      Assert.Equal(EnGenResult.Running, snapshot.Status.Result);
      Assert.Null(snapshot.World);
    }

    [Theory]
    [InlineData(EnGenResult.None)]
    [InlineData(EnGenResult.Paused)]
    [InlineData(EnGenResult.Finished)]
    [InlineData(EnGenResult.Cancelled)]
    [InlineData(EnGenResult.ValidationError)]
    [InlineData(EnGenResult.Error)]
    public void TryRestorePaused_WhenNotRunning_PublishesSnapshotAsNewClaim(EnGenResult result)
    {
      // Arrange: A store in the given state.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = result });
      var claim = store.ClaimId;
      var paused = new GenerationSnapshot(new GenerationStatus { Result = EnGenResult.Paused, Seed = 5 }, new LilWorld());

      // Act: Restore the paused snapshot.
      var restored = store.TryRestorePaused(paused);

      // Assert: That very snapshot is published; a clear meant for the previous run is refused, a resume is not.
      Assert.True(restored, "The restore was refused.");
      Assert.Same(paused, store.CurrentSnapshot);
      Assert.Equal(claim + 1, store.ClaimId);
      Assert.False(store.TryPublishIdle(claim), "A stale clear wiped the restored run.");
      Assert.True(store.TryBeginResume(out _), "The restored run can't be resumed.");
    }

    [Fact]
    public void TryRestorePaused_WhileRunning_ReturnsFalse()
    {
      // Arrange: A claimed run.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "The claim was refused.");
      var running = store.CurrentSnapshot;
      var claim = store.ClaimId;

      // Act: Try to restore a paused snapshot over it.
      var restored = store.TryRestorePaused(new GenerationSnapshot(new GenerationStatus { Result = EnGenResult.Paused }, new LilWorld()));

      // Assert: Nothing changed.
      Assert.False(restored, "The restore replaced a running run.");
      Assert.Same(running, store.CurrentSnapshot);
      Assert.Equal(claim, store.ClaimId);
    }

    [Fact]
    public void ClaimId_BumpsOnEachSuccessfulClaim()
    {
      // Arrange: Fresh store.
      var store = new GenerationStatusStore();
      var initialClaimId = store.ClaimId;

      // Act: One refused claim (already running) and two successful claims with a publish between them.
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      var firstClaimId = store.ClaimId;
      Assert.False(store.TryBeginRun(), "TryBeginRun should be refused."); // Refused: must not bump the id.
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused });
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      var secondClaimId = store.ClaimId;

      // Assert: Id grows strictly per successful claim; refused claims leave it alone.
      Assert.True(firstClaimId > initialClaimId, $"Claim id {firstClaimId} should grow past {initialClaimId}.");
      Assert.True(secondClaimId > firstClaimId, $"Claim id {secondClaimId} should grow past {firstClaimId}.");
      Assert.Equal(secondClaimId, store.ClaimId);
    }

    [Fact]
    public void ClaimId_BumpsOnSuccessfulResumeOnly()
    {
      // Arrange: A store that ran and finished, so it is not paused.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished });
      var beforeRefused = store.ClaimId;

      // Act: A refused resume, then a successful one from Paused.
      Assert.False(store.TryBeginResume(out _), "TryBeginResume should be refused.");
      var afterRefused = store.ClaimId;
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused });
      Assert.True(store.TryBeginResume(out _), "TryBeginResume was refused.");

      // Assert: Only the successful resume bumped the id.
      Assert.Equal(beforeRefused, afterRefused);
      Assert.True(store.ClaimId > afterRefused, $"Claim id {store.ClaimId} should grow past {afterRefused}.");
    }
  }

  /// <summary>Tests <see cref="GenerationStatusStore.TryPublishIdle"/>: resets of non-running states, stale claim ids and world dropping.</summary>
  [Collection("GenerationStatusStoreTests")]
  public sealed class IdleResetTests
  {
    [Theory]
    [InlineData(EnGenResult.None)]
    [InlineData(EnGenResult.Paused)]
    [InlineData(EnGenResult.Finished)]
    [InlineData(EnGenResult.Cancelled)]
    [InlineData(EnGenResult.Error)]
    public void TryPublishIdle_WhenNotRunning_ReturnsTrueAndRestoresDefault(EnGenResult result)
    {
      // Arrange: Store is in the given non-running state (with a real error object when needed,
      // respecting the documented GenerationStatus invariant). No claim has happened yet, so the
      // current claim id identifies the state to clear.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus
      {
        Result = result,
        Error = result == EnGenResult.Error ? new InvalidOperationException() : null,
      });
      var expectedClaimId = store.ClaimId;

      // Act: Attempting to reset to idle.
      var published = store.TryPublishIdle(expectedClaimId);

      // Assert: The reset succeeded and the pristine snapshot replaced the old one.
      Assert.True(published, "Publish was refused.");
      Assert.Same(GenerationStatus.Default, store.Current);
      Assert.Equal(EnGenResult.None, store.Current.Result);
      Assert.Null(store.Current.Error);
    }

    [Fact]
    public void TryPublishIdle_WhileRunning_ReturnsFalse()
    {
      // Arrange: Store already claims a run.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      var expectedClaimId = store.ClaimId;

      // Act: Attempting to reset to idle under the running claim.
      var published = store.TryPublishIdle(expectedClaimId);

      // Assert: The reset is refused and the running status is left untouched.
      Assert.False(published, "Publish should be refused.");
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public void TryPublishIdle_WithCurrentClaimIdAfterTerminal_ResetsToDefault()
    {
      // Arrange: A claimed run reached a terminal state and the id was captured for clearing.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished });
      var expectedClaimId = store.ClaimId;

      // Act: Resetting with the id of the run that actually produced this state.
      var published = store.TryPublishIdle(expectedClaimId);

      // Assert: The reset succeeds because the observed run still holds the claim.
      Assert.True(published, "Publish was refused.");
      Assert.Equal(EnGenResult.None, store.Current.Result);
    }

    [Fact]
    public void TryPublishIdle_ResetsSeedToZero()
    {
      // Arrange: A claimed run with a seed reached a terminal state.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(1234L), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished, Seed = 1234L });

      // Act: Reset to idle.
      Assert.True(store.TryPublishIdle(store.ClaimId), "TryPublishIdle was refused.");

      // Assert: The never-ran state carries no seed.
      Assert.Equal(0L, store.Current.Seed);
    }

    [Fact]
    public void TryPublishIdle_WithStaleClaimId_ReturnsFalse()
    {
      // Arrange: The caller observed run 1, but run 2 claimed afterward and finished on its own.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      var staleClaimId = store.ClaimId;
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused });
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished });

      // Act: Attempting to clear with the id captured before run 2 claimed.
      var published = store.TryPublishIdle(staleClaimId);

      // Assert: The reset is refused; run 2's state is never wiped by a stale clear.
      Assert.False(published, "Publish should be refused.");
      Assert.Equal(EnGenResult.Finished, store.Current.Result);
      Assert.NotEqual(staleClaimId, store.ClaimId);
    }

    [Fact]
    public void TryPublishIdle_AfterTerminalWithWorld_DropsWorldFromSnapshot()
    {
      // Arrange: Store whose terminal snapshot exposes a world and the claim id to clear with.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished }, new LilWorld());
      var expectedClaimId = store.ClaimId;

      // Act: Reset to idle.
      Assert.True(store.TryPublishIdle(expectedClaimId), "TryPublishIdle was refused.");

      // Assert: The pristine snapshot carries neither status nor world of the cleared run.
      Assert.Same(GenerationStatus.Default, store.Current);
      Assert.Null(store.CurrentSnapshot.World);
    }

    [Fact]
    public void TryPublishIdle_DoesNotBumpClaimId()
    {
      // Arrange: A finished run.
      var store = new GenerationStatusStore();
      Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
      store.Publish(new GenerationStatus { Result = EnGenResult.Finished });
      var claimId = store.ClaimId;

      // Act: Reset to idle.
      Assert.True(store.TryPublishIdle(claimId), "TryPublishIdle was refused.");

      // Assert: A reset is not a claim; the id stays.
      Assert.Equal(claimId, store.ClaimId);
    }
  }

  /// <summary>Tests the CAS guarantees under thread races: run claims, resume claims and clear-vs-claim.</summary>
  [Collection("GenerationStatusStoreTests")]
  public sealed class ConcurrencyTests
  {
    [Fact]
    public async Task TryBeginRun_WhenThreadsRace_ExactlyOneWins()
    {
      // Arrange: Store ready to be claimed and tasks synchronized on a barrier.
      var store = new GenerationStatusStore();
      const int taskCount = 4;
      using var barrier = new Barrier(taskCount);
      var wins = 0;
      var tasks = Enumerable.Range(0, taskCount)
        .Select(_ => Task.Run(() =>
        {
          barrier.SignalAndWait();
          if (store.TryBeginRun()) Interlocked.Increment(ref wins);
        }))
        .ToArray();

      // Act: Wait until every racer has attempted the claim.
      await Task.WhenAll(tasks);

      // Assert: The CAS guarantees exactly one winner, regardless of timing.
      Assert.Equal(1, Volatile.Read(ref wins));
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public async Task TryBeginResume_WhenThreadsRace_ExactlyOneWins()
    {
      // Arrange: Store has a paused run and tasks synchronized on a barrier.
      var store = new GenerationStatusStore();
      store.Publish(new GenerationStatus { Result = EnGenResult.Paused });
      const int taskCount = 4;
      using var barrier = new Barrier(taskCount);
      var wins = 0;
      var tasks = Enumerable.Range(0, taskCount)
        .Select(_ => Task.Run(() =>
        {
          barrier.SignalAndWait();
          if (store.TryBeginResume(out var _)) Interlocked.Increment(ref wins);
        }))
        .ToArray();

      // Act: Wait until every racer has attempted the claim.
      await Task.WhenAll(tasks);

      // Assert: The CAS guarantees exactly one winner, regardless of timing.
      Assert.Equal(1, Volatile.Read(ref wins));
      Assert.Equal(EnGenResult.Running, store.Current.Result);
    }

    [Fact]
    public async Task TryPublishIdle_WhenClaimRacesClear_NeverResetsAStaleRun()
    {
      // Repeat the race so both orderings (clear first, claim first) are exercised.
      for (var iteration = 0; iteration < 50; iteration++)
      {
        // Arrange: Run 1 finished and its claim id was captured for clearing; a concurrent
        // claim for run 2 (which then finishes on its own) races the reset.
        var store = new GenerationStatusStore();
        Assert.True(store.TryBeginRun(), "TryBeginRun was refused.");
        store.Publish(new GenerationStatus { Result = EnGenResult.Finished });
        var staleClaimId = store.ClaimId;
        using var barrier = new Barrier(2);
        var cleared = false;
        var claimed = false;

        var clearTask = Task.Run(() =>
        {
          barrier.SignalAndWait();
          cleared = store.TryPublishIdle(staleClaimId);
        });
        var claimTask = Task.Run(() =>
        {
          barrier.SignalAndWait();
          claimed = store.TryBeginRun();
          if (claimed) store.Publish(new GenerationStatus { Result = EnGenResult.Finished });
        });

        // Act: Wait until both racers have finished.
        await Task.WhenAll(clearTask, claimTask);

        if (cleared)
        {
          // Assert: The reset won, so the claim must have followed from idle and run 2's
          // terminal state is the last thing published - never wiped by the stale reset.
          Assert.True(claimed, "Claim was refused.");
          Assert.Equal(EnGenResult.Finished, store.Current.Result);
        }
        else
        {
          // Assert: A refusal must be explained by the concurrent claim winning first;
          // run 2's state is left untouched.
          Assert.True(claimed, "Claim was refused.");
          Assert.Equal(EnGenResult.Finished, store.Current.Result);
          Assert.NotEqual(staleClaimId, store.ClaimId);
        }
      }
    }
  }
}
