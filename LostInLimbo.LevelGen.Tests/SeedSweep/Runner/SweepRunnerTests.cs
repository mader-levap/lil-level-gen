using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Runner;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Runner;

/// <summary>Tests <see cref="SweepRunner"/>: tiny sweeps end to end, run kinds, warm-up, world comparison and helpers.</summary>
public sealed class SweepRunnerTests
{
  /// <summary>Tiny sweep: three runs at difficulty 5, every run checked for determinism, no warm-up.</summary>
  private static readonly SweepOptions TinySweep = new()
  {
    Runs = 3,
    DifficultyMin = 5,
    DifficultyMax = 5,
    DeterminismEvery = 1,
    Parallelism = 1,
    WarmupRuns = 0,
  };

  /// <summary>Per-run timeout of tests that call the runner directly; also how long they wait for a run to stop.</summary>
  private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(SweepOptions.DefaultTimeoutSeconds);

  [Fact]
  public void RunAll_TinySweep_GeneratesCleanDeterministicRuns()
  {
    // Act: Run the sweep.
    var records = SweepRunner.RunAll(TinySweep).Records;

    // Assert: Three runs in index order, all generated, no errors (incl. determinism reruns).
    Assert.Equal([0, 1, 2], records.Select(r => r.Index));
    Assert.All(records, r => Assert.Equal("Finished", r.Status));
    Assert.All(records, r => Assert.Empty(r.Issues));
    Assert.All(records, r => Assert.Equal(5, r.Difficulty));
    Assert.All(records, r => Assert.True(r.Generated, $"Run {r.Label} was not generated."));
  }

  [Fact]
  public void RunAll_EndAtGraph_GeneratesCleanPausedRuns()
  {
    // Act: Tiny sweep that stops after the graph phase; every run checked for determinism.
    var records = SweepRunner.RunAll(TinySweep with { EndAtPhase = EnPhase.Graph }).Records;

    // Assert: Runs pause after the graph, count as generated and analyzed, no errors (incl. determinism reruns).
    Assert.All(records, r => Assert.Equal("Paused", r.Status));
    Assert.All(records, r => Assert.True(r.Generated, $"Run {r.Label} was not generated."));
    Assert.All(records, r => Assert.Empty(r.Issues));
    Assert.All(records, r => Assert.True(r.Nodes > 0, $"#{r.Index} has no nodes"));
  }

  [Fact]
  public void Run_ExceptionBeforeGeneration_HasExceptionStatus()
  {
    // Arrange: Props the library refuses, so it throws before a session starts.
    var spec = new RunSpec(0, -1, false, "sweep-0");

    // Act: Run it.
    var record = SweepRunner.Run(spec, checkDeterminism: false, Timeout);

    // Assert: The exception is an error of the run, and the status names it instead of staying empty.
    Assert.True(record.HasErrors, "The exception was not recorded as an error.");
    Assert.StartsWith("exception ", record.Issues[0]);
    Assert.Equal("Exception", record.Status);
    Assert.False(record.Generated, "A run without a world counts as generated.");
  }

  [Theory]
  [InlineData(EnRunKind.All)]
  [InlineData(EnRunKind.Step)]
  public void RunDetailed_ValidationError_ReturnsRejectedWorld(EnRunKind runKind)
  {
    // Arrange: A run whose graph is built and then rejected by validation.
    var spec = new RunSpec(0, 5, false, "sweep-0");

    // Act: Run it.
    var (record, _, world) = SweepRunner.RunDetailed(spec, checkDeterminism: true, Timeout, runKind: runKind,
      adjustConfig: config => config with { Debug = new CnfDebug { FailGraphValidation = true } });

    // Assert: The rejected graph is returned, but the run counts as failed and wasn't analyzed.
    Assert.True(world is not null, "The rejected world was dropped.");
    Assert.True(world.Graph.Nodes.Count > 0, "The rejected graph has no nodes.");
    Assert.Equal("ValidationError", record.Status);
    Assert.StartsWith("status ValidationError: ", Assert.Single(record.Issues));
    Assert.False(record.Generated, "A rejected run counts as generated.");
    Assert.True(record.Nodes == 0, $"A rejected run was analyzed: {record.Nodes} nodes.");
  }

  [Fact]
  public void RunDetailed_GenerationError_ReturnsNoWorld()
  {
    // Arrange: A run that fails before it builds anything.
    var spec = new RunSpec(0, 5, false, "sweep-0");

    // Act: Run it.
    var (record, _, world) = SweepRunner.RunDetailed(spec, checkDeterminism: false, Timeout,
      adjustConfig: config => config with { Debug = new CnfDebug { FailAtStart = true } });

    // Assert: An error, and no world to look at.
    Assert.Equal("Error", record.Status);
    Assert.True(record.HasErrors, "The failure was not recorded as an error.");
    Assert.True(world is null, "A failed run returned a world.");
  }

  #region Timeouts

  /// <summary>Per-run timeout far below the time a <see cref="SlowConfig"/> run needs.</summary>
  private static readonly TimeSpan TinyTimeout = TimeSpan.FromMilliseconds(20);

  /// <summary>Props of the slow runs.</summary>
  private static readonly RunSpec SlowSpec = new(0, 5, false, "sweep-0");

  /// <summary>
  /// Makes a run slow and hard to cancel: the library's test map builder sleeps for half a second in its only step, and
  /// a running step is never interrupted.
  /// </summary>
  private static CnfLevelGeneration SlowConfig(CnfLevelGeneration config) => config with
  {
    Debug = new CnfDebug { TestBuilderSleep = 500, TestBuilderSteps = 1 },
    Map = config.Map with { Start = new CnfMapStart { Builder = "test" } },
  };

  /// <summary>Session with a slow run in flight.</summary>
  private static LevelGenSession StartSlowSession()
  {
    var session = new LevelGenSession();
    Assert.True(session.Start(EnRunKind.All, SlowConfig(LevelGenConfig.Execute(SlowSpec.ToProps(), DebugThemeCatalog.Shared)), DebugThemeCatalog.Shared), "The session refused to start.");
    return session;
  }

  [Fact]
  public void WaitForStop_CanceledSession_ReturnsOnceItStopped()
  {
    // Arrange: A slow run that was asked to stop.
    var session = StartSlowSession();
    session.Cancel();

    // Act: Wait for it.
    var stopped = SweepRunner.WaitForStop(session, Timeout);

    // Assert: The worker is done, not just asked to stop.
    Assert.True(stopped, "The session did not stop in time.");
    Assert.Equal(EnGenResult.Cancelled, session.Status().Result);
  }

  [Fact]
  public void WaitForStop_RunningSessionAndNoTime_ReturnsFalse()
  {
    // Arrange: A slow run that nobody asked to stop.
    var session = StartSlowSession();

    // Act: Look without waiting.
    var stopped = SweepRunner.WaitForStop(session, TimeSpan.Zero);

    // Assert: It is still running.
    Assert.False(stopped, "A running session counts as stopped.");

    // Cleanup: Nothing keeps running after the test.
    session.Cancel();
    SweepRunner.WaitForStop(session, Timeout);
  }

  [Fact]
  public void Generate_Timeout_ReturnsAfterRunStopped()
  {
    // Arrange: A run far slower than its timeout.
    var config = SlowConfig(LevelGenConfig.Execute(SlowSpec.ToProps(), DebugThemeCatalog.Shared));

    // Act: Generate with the tiny timeout.
    var outcome = SweepRunner.Generate(config, TinyTimeout);

    // Assert: Timed out, with the final status of a stopped run and no world.
    Assert.True(outcome.TimedOut, "The run did not time out.");
    Assert.Equal(EnGenResult.Cancelled, outcome.Status.Result);
    Assert.True(outcome.World is null, "A run that timed out returned a world.");
  }

  [Fact]
  public void RunDetailed_Timeout_ExplainsStatus()
  {
    // Act: Run far slower than its timeout.
    var (record, _, world) = SweepRunner.RunDetailed(SlowSpec, checkDeterminism: true, TinyTimeout, adjustConfig: SlowConfig);

    // Assert: One error that tells the timeout, and nothing to look at.
    Assert.Equal("Timeout", record.Status);
    Assert.Equal(["status Timeout: canceled after 0.02 s"], record.Issues);
    Assert.True(world is null && !record.Generated, "A run that timed out counts as generated.");
  }

  [Theory]
  [InlineData(true, EnGenResult.Running, true)]
  [InlineData(true, EnGenResult.Cancelled, false)]
  [InlineData(false, EnGenResult.Finished, false)]
  public void CheckStopped_ReportsOnlyRunsStillRunning(bool timedOut, EnGenResult result, bool expectError)
  {
    // Arrange: Outcome with the given last status.
    var record = new RunRecord();
    var outcome = new GenerationOutcome(new GenerationStatus { Result = result }, null, timedOut, 0);

    // Act: Check whether the run stopped.
    SweepRunner.CheckStopped(record, outcome);

    // Assert: An error only for a timed-out run that is still running.
    Assert.Equal(expectError ? ["timeout: still running 10 s after it was canceled; it may distort later timings"] : [], record.Issues);
  }

  #endregion

  #region Run kinds

  [Theory]
  [InlineData(EnRunKind.Step)]
  [InlineData(EnRunKind.Area)]
  public void RunAll_StepByStepRuns_FinishCleanAndMatchAllRuns(EnRunKind runKind)
  {
    // Act: Tiny sweep driven step by step; every run is compared with an All rerun (DeterminismEvery = 1).
    var records = SweepRunner.RunAll(TinySweep with { RunKind = runKind }).Records;

    // Assert: Runs finish over several executions, with no errors (so each world equals its All world).
    Assert.All(records, r => Assert.Equal("Finished", r.Status));
    Assert.All(records, r => Assert.Empty(r.Issues));
    Assert.All(records, r => Assert.True(r.Generated, $"Run {r.Label} was not generated."));
    Assert.All(records, r => Assert.True(r.Executions > 1, $"Run {r.Label} used {r.Executions} execution(s)."));
  }

  [Fact]
  public void RunAll_AllRuns_UseOneExecution()
  {
    // Act: Tiny sweep with the default run kind.
    var records = SweepRunner.RunAll(TinySweep with { DeterminismEvery = 0 }).Records;

    // Assert: One execution per run.
    Assert.All(records, r => Assert.Equal(1, r.Executions));
  }

  [Fact]
  public void RunAll_StepRunsEndAtGraph_PauseAfterFirstExecution()
  {
    // Act: Step runs that stop after the graph phase.
    var records = SweepRunner.RunAll(TinySweep with { RunKind = EnRunKind.Step, EndAtPhase = EnPhase.Graph }).Records;

    // Assert: Prepass and graph complete in the first execution, which is the debug stop.
    Assert.All(records, r => Assert.Equal("Paused", r.Status));
    Assert.All(records, r => Assert.Empty(r.Issues));
    Assert.All(records, r => Assert.Equal(1, r.Executions));
    Assert.All(records, r => Assert.True(r.Nodes > 0, $"#{r.Index} has no nodes"));
  }

  [Fact]
  public void RunAll_StepRunsEndAtMap_PauseAfterCompleteMap()
  {
    // Act: Step runs that stop after the map phase; every run compared with an All rerun.
    var records = SweepRunner.RunAll(TinySweep with { RunKind = EnRunKind.Step, EndAtPhase = EnPhase.Map }).Records;

    // Assert: Resumed until the map completed, then stopped with a built map.
    Assert.All(records, r => Assert.Equal("Paused", r.Status));
    Assert.All(records, r => Assert.Empty(r.Issues));
    Assert.All(records, r => Assert.True(r.Executions > 1, $"Run {r.Label} used {r.Executions} execution(s)."));
    Assert.All(records, r => Assert.True(r.MapAreas > 0, $"#{r.Index} has no map areas"));
  }

  [Theory]
  [InlineData(EnPhase.Map, null, false)]
  [InlineData(EnPhase.Map, EnPhase.Graph, true)]
  [InlineData(EnPhase.Map, EnPhase.Map, false)]
  [InlineData(EnPhase.Finalization, EnPhase.Map, true)]
  [InlineData(EnPhase.Graph, EnPhase.Graph, false)]
  public void ReachedEnd_ComparesWorldPhaseWithEndPhase(EnPhase worldPhase, EnPhase? endAtPhase, bool expected)
  {
    // Act: Ask whether a paused world is past the end phase.
    var reached = SweepRunner.ReachedEnd(worldPhase, endAtPhase);

    // Assert: Only a world past the end phase ends the run; without an end phase, a pause never does.
    Assert.True(expected == reached, $"ReachedEnd({worldPhase}, {endAtPhase}) = {reached}.");
  }

  [Theory]
  [InlineData(EnRunKind.All, "determinism: rerun produced different world")]
  [InlineData(EnRunKind.Step, "run kind: step world differs from all world")]
  public void CompareWithRerun_DifferentWorlds_RecordsErrorForRunKind(EnRunKind runKind, string expected)
  {
    // Arrange: Worlds of two different seeds.
    var first = GenerateWorld("compare-0");
    var second = GenerateWorld("compare-1");
    var record = new RunRecord();

    // Act: Compare them as a run and its rerun.
    SweepRunner.CompareWithRerun(record, first, second, runKind);

    // Assert: One error naming what was compared.
    Assert.Equal([expected], record.Issues);
  }

  [Fact]
  public void CompareWithRerun_SameWorld_RecordsNothing()
  {
    // Arrange: One world and a deterministic regeneration of it.
    var first = GenerateWorld("compare-0");
    var second = GenerateWorld("compare-0");
    var record = new RunRecord();

    // Act: Compare them as a step run and its All rerun.
    SweepRunner.CompareWithRerun(record, first, second, EnRunKind.Step);

    // Assert: No error.
    Assert.Empty(record.Issues);
  }

  [Fact]
  public void SameContent_ReorderedPiecesAndOtherRevisions_IsTrue()
  {
    // Arrange: A world and a copy with reversed pieces and raised revisions, as after a step-by-step run.
    var world = GenerateWorld("compare-0");
    var stepped = WorldCopy.Copy(world)!;
    stepped.Map.Pieces.Reverse();
    stepped.Map.Revision += 3;
    stepped.Map.RealizedRevision += 3;
    foreach (var space in stepped.Map.Spaces)
      foreach (var key in space.ChunkRevisions.Keys.ToList()) space.ChunkRevisions[key] += 3;

    // Act: Compare by content.
    var same = SweepRunner.SameContent(world, stepped);

    // Assert: Same content; the comparison left the revisions as they were.
    Assert.True(world.Map.Pieces.Count > 1, "The world should have pieces to reorder.");
    Assert.True(same, "Piece order and revisions should not count.");
    Assert.Equal(world.Map.Revision + 3, stepped.Map.Revision);
  }

  [Fact]
  public void SameContent_ChangedPiece_IsFalse()
  {
    // Arrange: A copy whose last piece uses another variant.
    var world = GenerateWorld("compare-0");
    var changed = WorldCopy.Copy(world)!;
    changed.Map.Pieces[^1] = changed.Map.Pieces[^1] with { Variant = changed.Map.Pieces[^1].Variant + 1 };

    // Act/Assert: Differs.
    Assert.False(SweepRunner.SameContent(world, changed), "A changed piece should count.");
  }

  [Fact]
  public void SameContent_DuplicatedInsteadOfOtherPiece_IsFalse()
  {
    // Arrange: A copy where the first piece replaces the last one (same count, other multiset).
    var world = GenerateWorld("compare-0");
    var changed = WorldCopy.Copy(world)!;
    changed.Map.Pieces[^1] = changed.Map.Pieces[0] with { };

    // Act/Assert: Differs.
    Assert.False(SweepRunner.SameContent(world, changed), "Piece multiplicity should count.");
  }

  [Fact]
  public void SameContent_ChangedArea_IsFalse()
  {
    // Arrange: A copy with an extra tag on an area (outside the pieces).
    var world = GenerateWorld("compare-0");
    var changed = WorldCopy.Copy(world)!;
    changed.Map.Areas[0].Tags.Add(99);

    // Act/Assert: Differs.
    Assert.False(SweepRunner.SameContent(world, changed), "Map data other than pieces should count.");
  }

  [Fact]
  public void Generate_StepRun_CountsExecutions()
  {
    // Arrange: Config of one difficulty-5 run.
    var config = LevelGenConfig.Execute(new RunSpec(0, 5, false, "steps-0").ToProps(), DebugThemeCatalog.Shared);

    // Act: Generate it step by step.
    var outcome = SweepRunner.Generate(config, Timeout, runKind: EnRunKind.Step);

    // Assert: Finished after several executions, with a world and allocations.
    Assert.True(outcome.Status.Result == EnGenResult.Finished, $"Result {outcome.Status.Result}.");
    Assert.NotNull(outcome.World);
    Assert.True(outcome.Executions > 1, $"Executions {outcome.Executions}.");
    Assert.True(outcome.AllocatedBytes > 0, $"AllocatedBytes {outcome.AllocatedBytes}.");
  }

  /// <summary>Generates the whole level of a difficulty-5 run with <paramref name="textSeed"/>.</summary>
  private static LilWorld GenerateWorld(string textSeed)
  {
    var config = LevelGenConfig.Execute(new RunSpec(0, 5, false, textSeed).ToProps(), DebugThemeCatalog.Shared);
    var outcome = SweepRunner.Generate(config, Timeout);
    return outcome.World ?? throw new InvalidOperationException($"Seed {textSeed} ended {outcome.Status.Result}.");
  }

  #endregion

  [Theory]
  [InlineData(null, EnGenResult.Finished)]
  [InlineData(EnPhase.Graph, EnGenResult.Paused)]
  [InlineData(EnPhase.Map, EnGenResult.Paused)]
  public void ExpectedResult_ReturnsSuccessStatusForEndPhase(EnPhase? endAtPhase, EnGenResult expected)
  {
    // Act: Ask for the success status.
    var result = SweepRunner.ExpectedResult(endAtPhase);

    // Assert: Whole pipeline finishes; an end phase pauses.
    Assert.Equal(expected, result);
  }

  [Fact]
  public void StatusMessage_ValidationError_ListsErrorsOnly()
  {
    // Arrange: Validation-failed status with a warning and two errors.
    var status = new GenerationStatus
    {
      Result = EnGenResult.ValidationError,
      ValidationIssues =
      [
        new LilIssue(EnIssueSeverity.Warning, EnIssueCode.DebugWarning, "Odd."),
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.GraphEmpty, "Graph has no nodes."),
        new LilIssue(EnIssueSeverity.Error, EnIssueCode.DebugFailure, "Broken."),
      ],
    };

    // Act: Explain the status.
    var message = SweepRunner.StatusMessage(status);

    // Assert: Errors with their codes, warnings left out.
    Assert.Equal("GraphEmpty: Graph has no nodes.; DebugFailure: Broken.", message);
  }

  [Fact]
  public void StatusMessage_Error_UsesExceptionMessage()
  {
    // Arrange: Status of a failed run without validation issues.
    var status = new GenerationStatus { Result = EnGenResult.Error, Error = new System.InvalidOperationException("Boom.") };

    // Act/Assert: Falls back to the exception message.
    Assert.Equal("Boom.", SweepRunner.StatusMessage(status));
  }

  [Fact]
  public void RunAll_TinySweep_RecordsGenerationTimeWithinWallTime()
  {
    // Act: Run the sweep.
    var records = SweepRunner.RunAll(TinySweep with { DeterminismEvery = 0 }).Records;

    // Assert: Library-measured time is positive and never exceeds the harness' wall time.
    Assert.All(records, r => Assert.True(r.GenerationMs > 0, $"#{r.Index} GenerationMs {r.GenerationMs}"));
    Assert.All(records, r => Assert.True(r.GenerationMs <= r.WallMs, $"#{r.Index} GenerationMs {r.GenerationMs} > WallMs {r.WallMs}"));
  }

  [Fact]
  public void RunAll_TinySweep_RecordsAllocatedBytes()
  {
    // Act: Run the sweep.
    var records = SweepRunner.RunAll(TinySweep with { DeterminismEvery = 0 }).Records;

    // Assert: Every generated run allocated something (a world cannot be built without allocating).
    Assert.All(records, r => Assert.True(r.AllocatedKb > 0, $"#{r.Index} AllocatedKb {r.AllocatedKb}"));
  }

  [Fact]
  public void Generate_NormalRun_ReportsAllocatedBytes()
  {
    // Arrange: Config of one difficulty-5 run.
    var config = LevelGenConfig.Execute(new RunSpec(0, 5, false, "alloc-0").ToProps(), DebugThemeCatalog.Shared);

    // Act: Generate it.
    var outcome = SweepRunner.Generate(config, Timeout);

    // Assert: The run finished and allocated something.
    Assert.True(outcome.Status.Result == EnGenResult.Finished, $"Result {outcome.Status.Result}.");
    Assert.True(outcome.AllocatedBytes > 0, $"AllocatedBytes {outcome.AllocatedBytes}.");
  }

  [Fact]
  public void RunAll_SingleThread_RecordsConsecutiveThreadOrdinalsAndCounters()
  {
    // Arrange: One harness thread, so ordinals of the three runs follow each other.
    var options = TinySweep with { DeterminismEvery = 0 };

    // Act: Run the sweep on a dedicated thread, so earlier tests cannot share its counter.
    IReadOnlyList<RunRecord> records = [];
    var thread = new Thread(() => records = SweepRunner.RunAll(options).Records);
    thread.Start();
    thread.Join();

    // Assert: Fresh thread starts at 1 and counts up; counters are in range.
    Assert.Equal([1, 2, 3], records.Select(r => r.ThreadRunOrdinal));
    Assert.All(records, r => Assert.True(r.JitMethods >= 0, $"Run {r.Label} has negative JIT method count {r.JitMethods}."));
    Assert.All(records, r => Assert.InRange(r.GcGeneration, -1, GC.MaxGeneration));
  }

  [Theory]
  [InlineData(new[] { 5, 2, 1 }, new[] { 5, 2, 1 }, -1)]
  [InlineData(new[] { 5, 2, 1 }, new[] { 6, 2, 1 }, 0)]
  [InlineData(new[] { 5, 2, 1 }, new[] { 7, 3, 2 }, 2)]
  public void HighestCollectedGeneration_ReturnsHighestGrownGeneration(int[] before, int[] after, int expected)
  {
    // Act: Compare samples.
    var generation = SweepRunner.HighestCollectedGeneration(before, after);

    // Assert: Highest generation that grew, or -1.
    Assert.Equal(expected, generation);
  }

  [Fact]
  public void ShouldSpin_BelowSpinPhase_ReturnsTrue()
  {
    // Act: Ask at the start and just before the spin phase ends.
    var atStart = SweepRunner.ShouldSpin(TimeSpan.Zero);
    var justBefore = SweepRunner.ShouldSpin(SweepRunner.SpinPhase - TimeSpan.FromTicks(1));

    // Assert: Both still spin.
    Assert.True(atStart, "Should spin at the start.");
    Assert.True(justBefore, "Should spin just before the spin phase ends.");
  }

  [Fact]
  public void ShouldSpin_AtOrAfterSpinPhase_ReturnsFalse()
  {
    // Act: Ask exactly at the end of the spin phase and well after it.
    var atEnd = SweepRunner.ShouldSpin(SweepRunner.SpinPhase);
    var later = SweepRunner.ShouldSpin(TimeSpan.FromSeconds(1));

    // Assert: Both fall back to sleeping.
    Assert.False(atEnd, "Should sleep at the end of the spin phase.");
    Assert.False(later, "Should sleep after the spin phase.");
  }

  [Fact]
  public void RunAll_WithWarmup_ReturnsOnlySweepRecords()
  {
    // Act: Sweep with a few warm-up runs.
    var result = SweepRunner.RunAll(TinySweep with { DeterminismEvery = 0, WarmupRuns = 2 });

    // Assert: Warm-up kept apart; measured runs keep their indices and sweep seeds.
    Assert.Equal(2, result.WarmupRecords.Count);
    Assert.Equal([0, 1, 2], result.Records.Select(r => r.Index));
    Assert.All(result.Records, r => Assert.StartsWith("sweep-", r.Seed));
  }

  [Fact]
  public void WarmUp_GivenCount_ReturnsThatManyGeneratedRuns()
  {
    // Act: Warm up with three runs.
    var records = SweepRunner.WarmUp(3, 2, Timeout);

    // Assert: Three clean runs with warm-up seeds, cycling difficulty from 0.
    Assert.Equal(3, records.Count);
    Assert.Equal(["warmup-0", "warmup-1", "warmup-2"], records.Select(r => r.Seed));
    Assert.Equal([0, 1, 2], records.Select(r => r.Difficulty));
    Assert.All(records, r => Assert.Empty(r.Issues));
  }

  [Fact]
  public void RunAll_WithTheDefaultStart_EqualsARunWithoutOne()
  {
    // Act: Sweep without a start builder and with the one the library takes by itself.
    var (usual, named) = (SweepRunner.RunAll(TinySweep).Records, SweepRunner.RunAll(TinySweep with { StartBuilder = "placeholder" }).Records);

    // Assert: The same maps.
    Assert.All(named, r => Assert.Empty(r.Issues));
    Assert.Equal(usual.Select(r => (r.MapAreas, r.MapCellsOwned, r.MapEntities, r.MapPieces)),
      named.Select(r => (r.MapAreas, r.MapCellsOwned, r.MapEntities, r.MapPieces)));
    Assert.All(named, r => Assert.True(r.MapPieces > 0, $"Run {r.Label} is empty."));
  }

  [Theory]
  [InlineData(EnRunKind.All)]
  [InlineData(EnRunKind.Step)]
  public void RunAll_WithAStart_UsesItEverywhere(EnRunKind runKind)
  {
    // Act: Sweep with the test builder, which builds nothing, warm-up and determinism reruns included.
    var result = SweepRunner.RunAll(TinySweep with { StartBuilder = "test", RunKind = runKind, WarmupRuns = 2 });

    // Assert: No run has any geometry, and that is all that is wrong with them.
    Assert.All(result.Records.Concat(result.WarmupRecords), r => Assert.Equal(["map: no live space"], r.Issues));
    Assert.All(result.Records.Concat(result.WarmupRecords), r => Assert.Equal((0, 0), (r.MapAreas, r.MapPieces)));
  }

  [Theory]
  [InlineData("room.bathroom")]
  [InlineData("room.toilet")]
  public void RunAll_OfARoomOfHome_FurnishesItWithoutLeavingAnythingOut(string builder)
  {
    // Act: Sweep one room, started by its registered name, step by step and with a determinism rerun.
    var records = SweepRunner.RunAll(TinySweep with { StartBuilder = builder, RunKind = EnRunKind.Step }, catalog: HomeCatalog.Shared).Records;

    // Assert: Clean rooms with furniture in them.
    Assert.All(records, r => Assert.Empty(r.Issues));
    Assert.All(records, r => Assert.True(r is { MapAreas: 1, MapEntities: > 3, FixturesLeftOut: 0 },
      $"{r.Label}: {r.MapAreas} areas, {r.MapEntities} entities."));
  }

  [Fact]
  public void WarmUp_Zero_DoesNothing()
  {
    // Act: No warm-up.
    var records = SweepRunner.WarmUp(0, 2, Timeout);

    // Assert: Empty.
    Assert.Empty(records);
  }

  [Fact]
  public void WarmUp_NegativeCount_Throws()
  {
    // Act: Invalid count.
    var act = () => SweepRunner.WarmUp(-1, 2, Timeout);

    // Assert: Rejected.
    Assert.Throws<ArgumentOutOfRangeException>(act);
  }

  [Fact]
  public void WarmUp_ZeroParallelism_Throws()
  {
    // Act: Invalid degree of parallelism.
    var act = () => SweepRunner.WarmUp(3, 0, Timeout);

    // Assert: Rejected, naming the parameter.
    Assert.Throws<ArgumentOutOfRangeException>("parallelism", act);
  }

  [Fact]
  public void RunAll_WhenCanceled_ThrowsOperationCanceledException()
  {
    // Arrange: Already canceled token; warm-up enabled so it is canceled as well.
    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();

    // Act: Run the sweep.
    var act = () => SweepRunner.RunAll(TinySweep with { WarmupRuns = 2 }, cancellationToken: cancellation.Token);

    // Assert: Cancellation respected.
    Assert.ThrowsAny<OperationCanceledException>(act);
  }
}
