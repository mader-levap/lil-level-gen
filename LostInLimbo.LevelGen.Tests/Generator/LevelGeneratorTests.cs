using System.Diagnostics;

using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Status;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator;

/// <summary>
/// Tests level generator functionality, grouped into suites by concern: construction,
/// Execute semantics, failure/cancellation, pause requests, the debug stop after a phase,
/// completion, elapsed time and runs on the default config.
/// </summary>
/// <remarks>
/// The pause and cancellation suites spawn worker threads with timing margins, so every
/// suite is pinned to the <c>LevelGeneratorTests</c> xunit collection: the suites never
/// run in parallel with each other.
/// </remarks>
public sealed class LevelGeneratorTests
{
  /// <summary>
  /// Config with the test builder sleep disabled so Execute-based tests run instantly,
  /// and with a configurable number of test builder steps (default from <see cref="CnfDebug"/>).
  /// </summary>
  private static CnfLevelGeneration FastConfig(int testBuilderSteps = CnfDebug.DefaultTestBuilderSteps)
  {
    return TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 0, TestBuilderSteps = testBuilderSteps });
  }

  /// <summary>
  /// Reads the world paired with the store's current snapshot, which exists once a run
  /// has published a paused or finished terminal state. The generator keeps its world private,
  /// so the store is the only observation point for tests. Fails the test when the
  /// snapshot does not carry a world.
  /// </summary>
  /// <param name="statusStore">Store whose snapshot carries the published world.</param>
  /// <returns>The published world.</returns>
  private static LilWorld PublishedWorld(GenerationStatusStore statusStore)
  {
    // Assert: A paused or finished run always publishes its world with the status.
    var world = statusStore.CurrentSnapshot.World;
    Assert.NotNull(world);
    return world;
  }

  /// <summary>Tests <see cref="LevelGenerator"/> construction: argument validation.</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class ConstructionTests
  {
    [Fact]
    public void Constructor_WithNullStatusStore_ThrowsArgumentNullException()
    {
      // Arrange: Valid run kind and config, but null store.
      var config = CnfLevelGeneration.Default;

      // Act: Constructing with null store.
      // Assert: ArgumentNullException is thrown naming the statusStore parameter.
      Assert.Throws<ArgumentNullException>("statusStore",
        () => new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, null!));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Constructor_WithRunIdBelowOne_ThrowsArgumentOutOfRangeException(long runId)
    {
      // Arrange: Valid run kind, config and store.
      var config = CnfLevelGeneration.Default;

      // Act: Constructing with a run id below 1.
      // Assert: ArgumentOutOfRangeException is thrown naming the runId parameter.
      Assert.Throws<ArgumentOutOfRangeException>("runId",
        () => new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, new GenerationStatusStore(), runId));
    }
  }

  /// <summary>Tests <see cref="LevelGenerator.Execute"/> semantics: run kinds, step counts, world mutation and run-kind switching.</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class ExecuteTests
  {
    [Fact]
    public void Execute_AcrossPauseAndResume_PublishesDetachedWorldCopies()
    {
      // Arrange: Generator and a first run paused after one step, so its world is published.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      generator.Execute();

      // Assert: The first run paused after its one step, in the map phase.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Map, PublishedWorld(statusStore).Phase);
      LilWorld worldBefore = PublishedWorld(statusStore);
      Assert.Equal(1L, worldBefore.Stats.Steps);

      // Act: Claim and run the remainder to completion the way Resume does.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.SetRunKind(EnRunKind.All);
      generator.Execute();

      // Assert: Each terminal state published a fresh frozen copy: the resumed run finished
      // with the full step budget in its own copy, while the earlier copy still shows the
      // partial state it was published with (proof it was detached from the live world).
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      LilWorld worldAfter = PublishedWorld(statusStore);
      Assert.NotSame(worldBefore, worldAfter);
      Assert.Equal(CnfDebug.DefaultTestBuilderSteps, worldAfter.Stats.Steps);
      Assert.Equal(1L, worldBefore.Stats.Steps);
    }

    [Fact]
    public void Execute_WithAllRunKind_PublishesFinished()
    {
      // Arrange: Generator running the whole level at once, without test builder sleep.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation to completion.
      generator.Execute();

      // Assert: Whole-level run finishes successfully.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void SetRunKind_FromStepToAll_ThenExecute_PublishesFinished()
    {
      // Arrange: Generator originally created as a stepwise run, run already claimed.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Upgrade the kind the way Resume does, then execute.
      generator.SetRunKind(EnRunKind.All);
      generator.Execute();

      // Assert: The updated run kind is honored.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void SetRunKind_FromAllToStep_ThenExecute_PublishesPaused()
    {
      // Arrange: Generator originally created as a full run, run already claimed.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Downgrade the kind to a single step, then execute.
      generator.SetRunKind(EnRunKind.Step);
      generator.Execute();

      // Assert: The updated run kind is honored.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Map, PublishedWorld(statusStore).Phase);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void Execute_AfterClaimedRun_PublishesPaused()
    {
      // Arrange: Store already claims a run is in progress (as Start does before launching
      // the thread) and a generator is writing into it. Test builder sleep is disabled.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Execute the claimed step run.
      generator.Execute();

      // Assert: Status reports paused and no error.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Map, PublishedWorld(statusStore).Phase);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void Execute_WithStepKind_RunsExactlyOneStep()
    {
      // Arrange: Claimed stepwise run without test builder sleep.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Run a single execution.
      generator.Execute();

      // Assert: Exactly one step was made and the run pauses with the rest still pending.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Map, PublishedWorld(statusStore).Phase);
      Assert.Equal(1L, PublishedWorld(statusStore).Stats.Steps);
    }

    [Fact]
    public void Execute_WithAreaKind_WhenNoAreaIsPending_RunsExactlyOneStep()
    {
      // Arrange: Claimed area run; the test builder makes no areas, so every step is a run of its own.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Area, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Run a single execution.
      generator.Execute();

      // Assert: Exactly one step was made and the run pauses with the rest still pending.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Map, PublishedWorld(statusStore).Phase);
      Assert.Equal(1L, PublishedWorld(statusStore).Stats.Steps);
    }

    [Fact]
    public void Execute_WithAllRunKind_RunsAllSteps()
    {
      // Arrange: Claimed full run over a three-step test builder level.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(testBuilderSteps: 3), DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation to completion.
      generator.Execute();

      // Assert: Every step was made and the run finished.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Equal(3L, PublishedWorld(statusStore).Stats.Steps);
    }

    [Fact]
    public void Execute_WithStepKind_RepeatedlyEventuallyFinishes()
    {
      // Arrange: Claimed stepwise run over a three-step test builder level.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(testBuilderSteps: 3), DebugThemeCatalog.Shared, statusStore);

      // Act: Execute one step at a time until no step remains (guard against an endless pause).
      var executions = 0;
      while (statusStore.Current.Result != EnGenResult.Finished && executions < 10)
      {
        generator.Execute();
        executions++;
      }

      // Assert: Three steps total, so the third execution finished the level.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Equal(3, executions);
      Assert.Equal(3L, PublishedWorld(statusStore).Stats.Steps);
    }

    [Fact]
    public void Execute_WithAllRunKind_AdvancesPhaseFromPrepassToCompleted()
    {
      // Arrange: Claimed full run over a fresh world, which starts in the prepass phase.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation to completion.
      generator.Execute();

      // Assert: The run passed through every phase and completed.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
    }

    [Fact]
    public void Execute_AfterPausedStepRun_AdvancesOnlyMapPhaseOnResume()
    {
      // Arrange: A stepwise run whose first execution covers the graph pass plus one map step. Each graph pass adds
      // one debug warning, and a resumed run keeps the warnings reported so far, so their number counts the passes.
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 0, TestBuilderSteps = 3, WarnGraphValidation = true });
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, config, DebugThemeCatalog.Shared, statusStore);
      generator.Execute();

      // Assert: The first run paused after one map step, with one warning from its graph pass.
      Assert.Single(statusStore.Current.ValidationIssues, issue => issue.Code == EnIssueCode.DebugWarning);
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      LilWorld partialWorld = PublishedWorld(statusStore);
      Assert.Equal(1L, partialWorld.Stats.Steps);
      Assert.Equal(EnPhase.Map, partialWorld.Phase);

      // Act: Claim and run the remainder as a full run the way Resume does.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.SetRunKind(EnRunKind.All);
      generator.Execute();

      // Assert: The resumed run completes map and level generation; the graph pass ran only once.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      LilWorld finishedWorld = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Completed, finishedWorld.Phase);
      Assert.Equal(3L, finishedWorld.Stats.Steps);
      Assert.Single(statusStore.Current.ValidationIssues, issue => issue.Code == EnIssueCode.DebugWarning);
      DeepAssert.Equal(partialWorld.Graph, finishedWorld.Graph);
    }
  }

  /// <summary>Tests <see cref="LevelGenerator.Execute"/> failure reporting and cancellation-token handling.</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class FailureAndCancellationTests
  {
    [Fact]
    public void Execute_WithFailAtStartDebugConfig_PublishesError()
    {
      // Arrange: Generator configured to fail immediately at start.
      var statusStore = new GenerationStatusStore();
      var config = TestConfigs.WithDebug(new CnfDebug { FailAtStart = true });
      var generator = new LevelGenerator(EnRunKind.Step, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation. The exception must not propagate; it is reported via status.
      generator.Execute();

      // Assert: Status reports an error carrying the deliberate failure, and is not stuck running.
      Assert.Equal(EnGenResult.Error, statusStore.Current.Result);
      Assert.Null(statusStore.CurrentSnapshot.World);
      var error = Assert.IsType<InvalidOperationException>(statusStore.Current.Error);
      Assert.Equal("Deliberate failure at start.", error.Message);
    }

    [Fact]
    public void Execute_WithFailingGraphBuild_PublishesErrorWithoutWorld()
    {
      // Arrange: Generator whose graph build reports failure via the debug hook.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { FailGraphBuild = true, TestBuilderSleep = 0 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation. The failed build must fail the run, not pause it.
      generator.Execute();

      // Assert: Status reports the failure and hides the partially built world, so a
      // consumer can never observe the invalid graph and resume cannot re-run the build.
      Assert.Equal(EnGenResult.Error, statusStore.Current.Result);
      var error = Assert.IsType<InvalidOperationException>(statusStore.Current.Error);
      Assert.Equal("Graph generation failed. Reason: Error DebugFailure: Deliberate failure at the very start.", error.Message);
      Assert.Null(statusStore.CurrentSnapshot.World);
    }

    [Fact]
    public void Execute_WithValidationFailure_PublishesValidationErrorWithWorld()
    {
      // Arrange: Generator whose graph builds fine but fails validation via the debug hook.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { FailGraphValidation = true, TestBuilderSleep = 0 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation. The validation failure must not become a plain error.
      generator.Execute();

      // Assert: The run reports the dedicated validation result, not an exception, and keeps
      // the reason so the consumer can show why validation failed.
      Assert.Equal(EnGenResult.ValidationError, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
      IssueAssert.SingleError(LilResult.FromIssues(statusStore.Current.ValidationIssues), EnIssueCode.DebugFailure, "Deliberate validation failure.");

      // Assert: The fully built graph is published for debugging, still in the graph phase
      // (the map phase was never entered).
      LilWorld world = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Graph, world.Phase);
      Assert.NotEmpty(world.Graph.Nodes);
    }

    [Fact]
    public void Execute_WithValidationWarning_FinishesAndPublishesWarning()
    {
      // Arrange: Generator whose graph validation reports a warning via the debug hook.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { WarnGraphValidation = true, TestBuilderSleep = 0 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation.
      generator.Execute();

      // Assert: A warning never fails the run, but reaches the consumer through the status.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      var issue = Assert.Single(statusStore.Current.ValidationIssues);
      Assert.Equal(EnIssueSeverity.Warning, issue.Severity);
      Assert.Equal(EnIssueCode.DebugWarning, issue.Code);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
    }

    [Fact]
    public void Execute_WithPreCanceledToken_PublishesCancelledWithoutError()
    {
      // Arrange: A claimed run and a token canceled before Execute is entered.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();

      // Act: Run generation with the already canceled token.
      generator.Execute(cancellationTokenSource.Token);

      // Assert: The first checkpoint stops the run before any pass and reports cancellation.
      Assert.Equal(EnGenResult.Cancelled, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void Execute_WithPreCanceledTokenAndFailAtStart_PublishesCancelledNotError()
    {
      // Arrange: Token already canceled and debug config that would fail at start.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { FailAtStart = true, TestBuilderSleep = 0 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();

      // Act: Run generation with the canceled token.
      generator.Execute(cancellationTokenSource.Token);

      // Assert: The cancellation checkpoint runs before any pass, so cancellation wins.
      Assert.Equal(EnGenResult.Cancelled, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void Execute_CancelDuringStep_ReturnsAtNextStepBoundary()
    {
      // Arrange: A run whose test builder steps take 100 ms each (10 000 ms over 100 steps),
      // so sleeping through the whole test builder duration would far outlast the join window.
      const int sleepMilliseconds = 10_000;
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = sleepMilliseconds, TestBuilderSteps = 100 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();

      // Act: Run generation on a worker thread and cancel while a step is under way.
      var stopwatch = Stopwatch.StartNew();
      var worker = new Thread(() => generator.Execute(cancellationTokenSource.Token))
      {
        IsBackground = true,
        Name = "LevelGeneratorTests.CancelProbe",
      };
      worker.Start();
      Thread.Sleep(200); // Give the worker time to enter the test builder step.
      cancellationTokenSource.Cancel();
      var joined = worker.Join(TimeSpan.FromSeconds(5));
      stopwatch.Stop();

      // Assert: The run stopped at the next step boundary instead of sleeping through the rest.
      Assert.True(joined, $"Generator did not react to cancellation within 5 s (slept {stopwatch.Elapsed}).");
      Assert.True(stopwatch.Elapsed < TimeSpan.FromMilliseconds(sleepMilliseconds),
        $"Generator ran for {stopwatch.Elapsed}, expected well below the {sleepMilliseconds} ms test builder sleep.");
      Assert.Equal(EnGenResult.Cancelled, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
    }

    [Fact]
    public void Execute_WithUncanceledToken_CompletesNormally()
    {
      // Arrange: Claimed run with a live (never canceled) token.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();

      // Act: Run generation to completion with the token attached.
      generator.Execute(cancellationTokenSource.Token);

      // Assert: A token nobody cancels has no effect on the outcome.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Null(statusStore.Current.Error);
    }
  }

  /// <summary>Tests <see cref="LevelGenerator.TryRequestPause"/>: accepted pauses, boundary behavior and terminal-state refusals.</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class PauseTests
  {
    [Fact]
    public void TryRequestPause_BeforeExecute_PublishesPausedWithZeroSteps()
    {
      // Arrange: A claimed run whose generator is asked to pause before any work happens.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Request the pause, then run the claimed execution.
      var accepted = generator.TryRequestPause();
      generator.Execute();

      // Assert: The request was accepted and the run stopped before its first step.
      Assert.True(accepted, "Pause request was refused.");
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
      var partialWorld = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Prepass, partialWorld.Phase);
      Assert.Equal(0L, partialWorld.Stats.Steps);
    }

    [Fact]
    public void TryRequestPause_DuringStep_StopsAtNextStepBoundary()
    {
      // Arrange: A run whose test builder steps take 100 ms each (10 000 ms over 100 steps),
      // so sleeping through the whole test builder duration would far outlast the join window.
      const int sleepMilliseconds = 10_000;
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = sleepMilliseconds, TestBuilderSteps = 100 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation on a worker thread and pause while a step is under way.
      var stopwatch = Stopwatch.StartNew();
      var worker = new Thread(() => generator.Execute()) { IsBackground = true, Name = "LevelGeneratorTests.PauseProbe" };
      worker.Start();
      Thread.Sleep(200); // Give the worker time to enter the test builder step.
      var accepted = generator.TryRequestPause();
      var joined = worker.Join(TimeSpan.FromSeconds(5));
      stopwatch.Stop();

      // Assert: The request was accepted for the in-flight run.
      Assert.True(accepted, "Pause request was refused.");

      // Assert: The run stopped at the next step boundary instead of sleeping through the rest.
      Assert.True(joined, $"Generator did not react to pause within 5 s (slept {stopwatch.Elapsed}).");
      Assert.True(stopwatch.Elapsed < TimeSpan.FromMilliseconds(sleepMilliseconds),
        $"Generator ran for {stopwatch.Elapsed}, expected well below the {sleepMilliseconds} ms test builder sleep.");
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
      var partialWorld = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Map, partialWorld.Phase);
      Assert.True(partialWorld.Stats.Steps > 0 && partialWorld.Stats.Steps < 10,
        $"Expected a partial step count, got {partialWorld.Stats.Steps}.");
    }

    [Fact]
    public void TryRequestPause_OnFinalStep_PublishesPausedOnFinalization()
    {
      // Arrange: A single-step run taking 400 ms; pausing while that step sleeps means the
      // step completes the map before the pause is observed, so the run pauses before finalization.
      const int sleepMilliseconds = 400;
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = sleepMilliseconds, TestBuilderSteps = 1 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation on a worker thread and pause while the only step is under way.
      var worker = new Thread(() => generator.Execute()) { IsBackground = true, Name = "LevelGeneratorTests.PauseFinalStepProbe" };
      worker.Start();
      Thread.Sleep(100); // The worker is now inside the single step's sleep.
      var accepted = generator.TryRequestPause();
      var joined = worker.Join(TimeSpan.FromSeconds(5));

      // Assert: The request was accepted, but the in-flight step completed the map anyway.
      Assert.True(accepted, "Pause request was refused.");
      Assert.True(joined, "Generator did not finish within 5 s.");
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
      var partialWorld = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Finalization, partialWorld.Phase);
      Assert.Equal(1L, partialWorld.Stats.Steps);
    }

    [Fact]
    public void TryRequestPause_WithPreCanceledToken_PublishesPausedNotCancelled()
    {
      // Arrange: A pause requested before the run gets going and a token that is also canceled.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();
      Assert.True(generator.TryRequestPause(), "TryRequestPause was refused.");

      // Act: Run generation; both the pause and the cancellation are pending at the first checkpoint.
      generator.Execute(cancellationTokenSource.Token);

      // Assert: Pause has precedence over cancellation, so the run pauses instead of canceling.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
      var partialWorld = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Prepass, partialWorld.Phase);
      Assert.Equal(0L, partialWorld.Stats.Steps);
    }

    [Fact]
    public void TryRequestPause_AfterFinished_ReturnsFalse()
    {
      // Arrange: A run that already completed all of its steps.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      generator.Execute();

      // Assert: The run has finished.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);

      // Act: Attempting to pause the finished run.
      var accepted = generator.TryRequestPause();

      // Assert: There is nothing left to pause, and the terminal state is not disturbed.
      Assert.False(accepted, "Pause request should be refused.");
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
    }

    [Fact]
    public void TryRequestPause_AfterCanceledRun_ReturnsFalse()
    {
      // Arrange: A run that already reported cancellation.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();
      generator.Execute(cancellationTokenSource.Token);

      // Assert: The run is canceled.
      Assert.Equal(EnGenResult.Cancelled, statusStore.Current.Result);

      // Act: Attempting to pause the canceled run.
      var accepted = generator.TryRequestPause();

      // Assert: Cancelled is terminal, so there is nothing left to pause.
      Assert.False(accepted, "Pause request should be refused.");
      Assert.Equal(EnGenResult.Cancelled, statusStore.Current.Result);
    }

    [Fact]
    public void Execute_AfterPauseRequestedRun_RunsToCompletion()
    {
      // Arrange: A run that was paused through an explicit request.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(testBuilderSteps: 3), DebugThemeCatalog.Shared, statusStore);
      Assert.True(generator.TryRequestPause(), "TryRequestPause was refused.");
      generator.Execute();
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Prepass, PublishedWorld(statusStore).Phase);
      Assert.Equal(0L, PublishedWorld(statusStore).Stats.Steps);

      // Act: Claim and execute the next run the way Resume does.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();

      // Assert: The consumed pause request does not leak into the next run, which finishes.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Equal(3L, PublishedWorld(statusStore).Stats.Steps);
    }
  }

  /// <summary>Tests <see cref="CnfDebug.EndAtPhase"/>: a debug stop after a phase finishes, reported as a pause.</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class EndAtPhaseTests
  {
    /// <summary>Fast config that stops after the given phase.</summary>
    /// <param name="endAtPhase">Phase after which the run stops.</param>
    /// <param name="testBuilderSteps">Number of test builder map steps.</param>
    /// <param name="failGraphValidation">If true, graph validation reports failure.</param>
    private static CnfLevelGeneration EndAtConfig(EnPhase endAtPhase, int testBuilderSteps = CnfDebug.DefaultTestBuilderSteps, bool failGraphValidation = false)
    {
      return TestConfigs.WithDebug(new CnfDebug
      {
        TestBuilderSleep = 0,
        TestBuilderSteps = testBuilderSteps,
        EndAtPhase = endAtPhase,
        FailGraphValidation = failGraphValidation,
      });
    }

    /// <summary>Claims a run and executes a fresh generator once.</summary>
    /// <param name="enRunKind">Kind of run.</param>
    /// <param name="config">Generation config.</param>
    /// <returns>The store and the generator, for further runs.</returns>
    private static (GenerationStatusStore Store, LevelGenerator Generator) ExecuteOnce(EnRunKind enRunKind, CnfLevelGeneration config)
    {
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(enRunKind, config, DebugThemeCatalog.Shared, statusStore);
      generator.Execute();
      return (statusStore, generator);
    }

    [Fact]
    public void Execute_WithEndAtPhaseGraph_PublishesPausedAtMapWithGraph()
    {
      // Arrange/Act: Full run configured to stop once the graph is done.
      var (statusStore, _) = ExecuteOnce(EnRunKind.All, EndAtConfig(EnPhase.Graph));

      // Assert: Paused at the start of the map phase with a complete graph and no map steps.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Null(statusStore.Current.Error);
      var world = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Map, world.Phase);
      Assert.NotEmpty(world.Graph.Nodes);
      Assert.Equal(0L, world.Stats.Steps);
    }

    [Fact]
    public void Execute_WithEndAtPhasePrepass_PublishesPausedAtGraphWithEmptyGraph()
    {
      // Arrange/Act: Full run configured to stop once the prepass is done.
      var (statusStore, _) = ExecuteOnce(EnRunKind.All, EndAtConfig(EnPhase.Prepass));

      // Assert: Paused at the start of the graph phase; no graph was built yet.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      var world = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Graph, world.Phase);
      Assert.Empty(world.Graph.Nodes);
      Assert.Equal(0L, world.Stats.Steps);
    }

    [Fact]
    public void Execute_WithEndAtPhaseMap_PublishesPausedAtFinalizationWithAllSteps()
    {
      // Arrange/Act: Full run over three map steps configured to stop once the map is done.
      var (statusStore, _) = ExecuteOnce(EnRunKind.All, EndAtConfig(EnPhase.Map, testBuilderSteps: 3));

      // Assert: Paused at the start of finalization with every map step done.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      var world = PublishedWorld(statusStore);
      Assert.Equal(EnPhase.Finalization, world.Phase);
      Assert.Equal(3L, world.Stats.Steps);
    }

    [Fact]
    public void Execute_WithEndAtPhaseMapAndStepKind_PausesOnlyWhenMapCompletes()
    {
      // Arrange: Stepwise run over three map steps configured to stop once the map is done.
      var statusStore = new GenerationStatusStore();
      var generator = new LevelGenerator(EnRunKind.Step, EndAtConfig(EnPhase.Map, testBuilderSteps: 3), DebugThemeCatalog.Shared, statusStore);

      // Act/Assert: The first two runs pause normally mid-map.
      for (var step = 1; step <= 2; step++)
      {
        Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
        generator.Execute();
        Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
        Assert.Equal(EnPhase.Map, PublishedWorld(statusStore).Phase);
        Assert.Equal(step, PublishedWorld(statusStore).Stats.Steps);
      }

      // Act: The third run makes the last map step.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();

      // Assert: The debug stop fires right after the map completes, before finalization.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnPhase.Finalization, PublishedWorld(statusStore).Phase);
      Assert.Equal(3L, PublishedWorld(statusStore).Stats.Steps);
    }

    [Theory]
    [InlineData(EnPhase.Finalization)]
    [InlineData(EnPhase.Completed)]
    public void Execute_WithEndAtPhaseFinalizationOrCompleted_PublishesFinished(EnPhase endAtPhase)
    {
      // Arrange/Act: Full run configured to stop after a phase that ends the level anyway.
      var (statusStore, _) = ExecuteOnce(EnRunKind.All, EndAtConfig(endAtPhase));

      // Assert: Nothing is left to pause, so the run finishes normally.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
    }

    [Fact]
    public void Execute_AfterEndAtPhaseStop_ResumeRunsToCompletion()
    {
      // Arrange: Full run stopped after the graph phase.
      var (statusStore, generator) = ExecuteOnce(EnRunKind.All, EndAtConfig(EnPhase.Graph, testBuilderSteps: 3));
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);

      // Act: Claim and execute the next run the way Resume does.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();

      // Assert: The stop fires only once, so the resumed run finishes the level.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnPhase.Completed, PublishedWorld(statusStore).Phase);
      Assert.Equal(3L, PublishedWorld(statusStore).Stats.Steps);
    }

    [Fact]
    public void Execute_WithGraphWarningAndResume_KeepsWarning()
    {
      // Arrange: Run with a graph validation warning, stopped after the graph phase.
      var config = EndAtConfig(EnPhase.Graph, testBuilderSteps: 3) with
      {
        Debug = EndAtConfig(EnPhase.Graph, testBuilderSteps: 3).Debug! with { WarnGraphValidation = true },
      };
      var (statusStore, generator) = ExecuteOnce(EnRunKind.All, config);
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(EnIssueCode.DebugWarning, Assert.Single(statusStore.Current.ValidationIssues).Code);

      // Act: Resume; graph validation does not run again.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();

      // Assert: The warning reported before the pause is still part of the finished status.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(EnIssueCode.DebugWarning, Assert.Single(statusStore.Current.ValidationIssues).Code);
    }

    [Fact]
    public void Execute_WithEndAtPhaseGraphAndFailGraphValidation_PublishesValidationError()
    {
      // Arrange/Act: Run stopping after the graph whose validation fails.
      var (statusStore, _) = ExecuteOnce(EnRunKind.All, EndAtConfig(EnPhase.Graph, failGraphValidation: true));

      // Assert: The graph phase never finished, so validation failure wins over the debug stop.
      Assert.Equal(EnGenResult.ValidationError, statusStore.Current.Result);
      Assert.Equal(EnPhase.Graph, PublishedWorld(statusStore).Phase);
    }

    [Fact]
    public void Execute_WithEndAtPhaseGraph_GraphMatchesFullRun()
    {
      // Arrange/Act: The same config once stopped after the graph and once run to the end.
      var (stoppedStore, _) = ExecuteOnce(EnRunKind.All, EndAtConfig(EnPhase.Graph));
      var (fullStore, _) = ExecuteOnce(EnRunKind.All, FastConfig());

      // Assert: Stopping early changes nothing about the generated graph.
      Assert.Equal(EnGenResult.Finished, fullStore.Current.Result);
      Graph.GraphTestAssert.AssertEqualGraphs(PublishedWorld(fullStore).Graph, PublishedWorld(stoppedStore).Graph);
    }
  }

  /// <summary>
  /// Tests <see cref="GenerationStatus.Completion"/> reported by <see cref="LevelGenerator"/>: weighted, monotonic progress.
  /// </summary>
  [Collection("LevelGeneratorTests")]
  public sealed class CompletionTests
  {
    [Fact]
    public void Execute_WhenFinished_CompletionIsOne()
    {
      // Arrange: Claimed full run.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, FastConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation to completion.
      generator.Execute();

      // Assert: A finished run reports full progress.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(1.0f, statusStore.Current.Completion);
    }

    [Fact]
    public void Execute_WithStepRunKind_CompletionIncreasesAcrossRuns()
    {
      // Arrange: Stepwise generator over four map steps.
      const int testBuilderSteps = 4;
      var statusStore = new GenerationStatusStore();
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(testBuilderSteps), DebugThemeCatalog.Shared, statusStore);
      var completions = new List<float>();

      // Act: Run one step at a time until the level is finished, recording each terminal progress.
      for (var run = 0; run < testBuilderSteps + 1 && statusStore.Current.Result != EnGenResult.Finished; run++)
      {
        Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
        generator.Execute();
        completions.Add(statusStore.Current.Completion);
      }

      // Assert: The first pause sits one map step into the map phase.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Equal(GenerationProgress.Compute(EnPhase.Map, 1.0f / testBuilderSteps), completions[0], 5);

      // Assert: Progress strictly increases between runs and ends at exactly 1.
      for (var index = 1; index < completions.Count; index++)
        Assert.True(completions[index] > completions[index - 1], $"Completion did not increase: {string.Join(", ", completions)}.");
      Assert.Equal(1.0f, completions[^1]);
    }

    [Fact]
    public void Execute_WithEndAtPhaseGraph_CompletionIsStartOfMap()
    {
      // Arrange: Full run configured to stop once the graph is done.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 0, EndAtPhase = EnPhase.Graph });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation until the debug stop.
      generator.Execute();

      // Assert: Progress covers prepass and graph, but nothing of the map.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.Equal(GenerationProgress.Compute(EnPhase.Map, 0.0f), statusStore.Current.Completion, 5);
      Assert.Equal(GenerationProgress.PrepassWeight + GenerationProgress.GraphWeight, statusStore.Current.Completion, 5);
    }

    [Fact]
    public void Execute_WhenCanceledAfterPause_KeepsLastCompletion()
    {
      // Arrange: Stepwise run paused after one map step.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, FastConfig(), DebugThemeCatalog.Shared, statusStore);
      generator.Execute();
      var pausedCompletion = statusStore.Current.Completion;
      Assert.True(pausedCompletion > 0.0f, $"Paused completion {pausedCompletion} should be above zero.");

      // Act: Resume with an already canceled token.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();
      generator.Execute(cancellationTokenSource.Token);

      // Assert: The canceled run reports the progress it had reached, not 0 or 1.
      Assert.Equal(EnGenResult.Cancelled, statusStore.Current.Result);
      Assert.Equal(pausedCompletion, statusStore.Current.Completion);
    }

    [Fact]
    public void Execute_OnGraphValidationError_KeepsCompletionAtStartOfGraph()
    {
      // Arrange: Claimed run whose graph validation fails.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 0, FailGraphValidation = true });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run generation until validation fails.
      generator.Execute();

      // Assert: The graph phase never finished, so progress stays at its start.
      Assert.Equal(EnGenResult.ValidationError, statusStore.Current.Result);
      Assert.Equal(GenerationProgress.Compute(EnPhase.Graph, 0.0f), statusStore.Current.Completion, 5);
    }

    [Fact]
    public void Execute_WhileRunning_PublishesNonDecreasingIntermediateCompletion()
    {
      // Arrange: A run of ten 50 ms test builder steps (500 ms in all), observed from the test thread.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = 500, TestBuilderSteps = 10 });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);
      var observed = new List<float>();

      // Act: Run on a worker thread and poll the store until the run leaves Running.
      var worker = new Thread(() => generator.Execute())
      {
        IsBackground = true,
        Name = "LevelGeneratorTests.CompletionProbe",
      };
      worker.Start();
      while (worker.IsAlive)
      {
        var status = statusStore.Current;
        if (status.Result == EnGenResult.Running) observed.Add(status.Completion);
        Thread.Sleep(5);
      }
      Assert.True(worker.Join(TimeSpan.FromSeconds(5)), "Generator did not finish in time.");

      // Assert: Intermediate progress was visible and never went backwards.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.Contains(observed, completion => completion > 0.0f && completion < 1.0f);
      for (var index = 1; index < observed.Count; index++)
        Assert.True(observed[index] >= observed[index - 1], $"Completion decreased: {observed[index - 1]} -> {observed[index]}.");
    }
  }

  /// <summary>Tests <see cref="GenerationStatus.Elapsed"/> as measured by the generator.</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class ElapsedTests
  {
    /// <summary>Total test builder sleep of <see cref="SleepyConfig"/>, in milliseconds.</summary>
    private const int TotalSleepMs = 40;
    /// <summary>Test builder steps of <see cref="SleepyConfig"/>; divides <see cref="TotalSleepMs"/> evenly.</summary>
    private const int Steps = 2;

    /// <summary>Config whose map phase sleeps a known total, giving a lower bound for Elapsed.</summary>
    private static CnfLevelGeneration SleepyConfig() => TestConfigs.WithDebug(new CnfDebug { TestBuilderSleep = TotalSleepMs, TestBuilderSteps = Steps });

    [Fact]
    public void Status_BeforeAnyRun_ElapsedIsZero()
    {
      // Arrange: Fresh store, nothing ran.
      var statusStore = new GenerationStatusStore();

      // Act/Assert: No time reported.
      Assert.Equal(TimeSpan.Zero, statusStore.Current.Elapsed);
    }

    [Fact]
    public void Execute_FinishedRun_ReportsElapsedCoveringTheWork()
    {
      // Arrange: Run with a known test builder sleep.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, SleepyConfig(), DebugThemeCatalog.Shared, statusStore);

      // Act: Run to completion.
      generator.Execute();

      // Assert: Finished, and the elapsed time is at least the sleep the run performed.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.True(statusStore.Current.Elapsed >= TimeSpan.FromMilliseconds(TotalSleepMs),
        $"Elapsed {statusStore.Current.Elapsed.TotalMilliseconds} ms < {TotalSleepMs} ms.");
    }

    [Fact]
    public void Execute_StoppedAfterMapPhase_ReportsPositiveElapsed()
    {
      // Arrange: Real prepass and graph, then the test builder's map, stopped before finalization.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var config = TestConfigs.WithDebug(new CnfDebug { EndAtPhase = EnPhase.Map });
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run until the debug stop.
      generator.Execute();

      // Assert: Paused with measured time.
      Assert.Equal(EnGenResult.Paused, statusStore.Current.Result);
      Assert.True(statusStore.Current.Elapsed > TimeSpan.Zero, $"Elapsed {statusStore.Current.Elapsed} should be above zero.");
    }

    [Fact]
    public void Execute_AcrossPauseAndResume_ElapsedAccumulates()
    {
      // Arrange: First segment runs one step and pauses.
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.Step, SleepyConfig(), DebugThemeCatalog.Shared, statusStore);
      generator.Execute();
      var afterFirst = statusStore.Current.Elapsed;

      // Act: Resume the rest the way Resume does.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.SetRunKind(EnRunKind.All);
      generator.Execute();

      // Assert: Time grew over both segments and covers the whole sleep.
      Assert.Equal(EnGenResult.Finished, statusStore.Current.Result);
      Assert.True(afterFirst > TimeSpan.Zero, $"Elapsed after first run {afterFirst} should be above zero.");
      Assert.True(statusStore.Current.Elapsed > afterFirst, $"Elapsed {statusStore.Current.Elapsed} should grow past {afterFirst}.");
      Assert.True(statusStore.Current.Elapsed >= TimeSpan.FromMilliseconds(TotalSleepMs),
        $"Elapsed {statusStore.Current.Elapsed.TotalMilliseconds} ms < {TotalSleepMs} ms.");
    }
  }

  /// <summary>Tests runs on the default config, whose root builder is the placeholder (nothing forced).</summary>
  [Collection("LevelGeneratorTests")]
  public sealed class PlaceholderTests
  {
    /// <summary>Default config (placeholder root builder) with an optional debug section.</summary>
    private static CnfLevelGeneration DefaultConfig(CnfDebug? debug = null) => CnfLevelGeneration.Default with { Debug = debug };

    /// <summary>Text of the area's builder string.</summary>
    private static string BuilderOf(LilWorld world, int index) => world.Map.Strings[world.Map.Areas[index].Builder];

    [Fact]
    public void Execute_StepRuns_AdvanceOneStepEachAndRealizeAtEveryStop()
    {
      // Arrange: Stepwise generator on the default config.
      var statusStore = new GenerationStatusStore();
      var generator = new LevelGenerator(EnRunKind.Step, DefaultConfig(), DebugThemeCatalog.Shared, statusStore);
      var worlds = new List<LilWorld>();
      var results = new List<EnGenResult>();

      // Act: Four Step runs: prepass, graph and the root step; the outside expansion; the room's geometry; the room's
      // entities followed by finalization.
      for (var run = 0; run < 4; run++)
      {
        Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
        generator.Execute();
        worlds.Add(PublishedWorld(statusStore));
        results.Add(statusStore.Current.Result);
      }

      // Assert: Run 1 planned outside; run 2 split it into a planned room and a finalized rest; run 3 built the room's
      // geometry (building, stage 1); run 4 furnished and finalized it, and finished.
      Assert.True(results.SequenceEqual([EnGenResult.Paused, EnGenResult.Paused, EnGenResult.Paused, EnGenResult.Finished]),
        $"Results: {string.Join(", ", results)}.");
      Assert.True(worlds.Select(world => world.Stats.Steps).SequenceEqual([1L, 2L, 3L, 4L]),
        $"Steps: {string.Join(", ", worlds.Select(world => world.Stats.Steps))}.");
      EnAreaState[][] expectedStates =
      [
        [EnAreaState.Planned],
        [EnAreaState.Expanded, EnAreaState.Planned, EnAreaState.Finalized],
        [EnAreaState.Expanded, EnAreaState.Building, EnAreaState.Finalized],
        [EnAreaState.Expanded, EnAreaState.Finalized, EnAreaState.Finalized],
      ];
      for (var run = 0; run < 4; run++)
      {
        var states = worlds[run].Map.Areas.Select(area => area.State).ToArray();
        Assert.True(states.SequenceEqual(expectedStates[run]), $"Run {run + 1} area states: {string.Join(", ", states)}.");
        var stale = MapCompare.StaleChunks(worlds[run].Map);
        Assert.True(stale.Count == 0, $"Run {run + 1} left stale chunks: {string.Join(", ", stale)}.");
      }
      Assert.True(worlds[3].Phase == EnPhase.Completed, $"Final phase: {worlds[3].Phase}.");

      // Assert: Pieces follow the map: none before the room; geometry and openings but no entities after run 3;
      // entities after run 4.
      int Count(LilWorld world, EnPieceSource kind) => world.Map.Pieces.Count(piece => piece.Source.Kind == kind);
      Assert.True(worlds[0].Map.Pieces.Count == 0 && worlds[1].Map.Pieces.Count == 0,
        $"Pieces before the room: {worlds[0].Map.Pieces.Count}, {worlds[1].Map.Pieces.Count}.");
      Assert.True(Count(worlds[2], EnPieceSource.Faces) > 0 && Count(worlds[2], EnPieceSource.Opening) >= 2 && Count(worlds[2], EnPieceSource.Entity) == 0,
        $"Run 3 pieces: {Count(worlds[2], EnPieceSource.Faces)} faces, {Count(worlds[2], EnPieceSource.Opening)} openings, " +
        $"{Count(worlds[2], EnPieceSource.Entity)} entities.");
      Assert.True(Count(worlds[3], EnPieceSource.Entity) == worlds[3].Map.Entities.Count(entity => entity.Kind != EnEntityKind.Reserve),
        $"Run 4: {Count(worlds[3], EnPieceSource.Entity)} entity pieces for {worlds[3].Map.Entities.Count} entities.");
    }

    [Fact]
    public void Execute_SteppedAndFullRuns_GiveSameMapUpToPieceOrderAndRevisions()
    {
      // Arrange: A stepped and a full generator on the default config.
      var steppedStore = new GenerationStatusStore();
      var stepped = new LevelGenerator(EnRunKind.Step, DefaultConfig(), DebugThemeCatalog.Shared, steppedStore);
      var fullStore = new GenerationStatusStore();
      var full = new LevelGenerator(EnRunKind.All, DefaultConfig(), DebugThemeCatalog.Shared, fullStore);

      // Act: Step until finished (capped); run the other at once.
      for (var run = 0; run < 20 && steppedStore.Current.Result != EnGenResult.Finished; run++)
      {
        Assert.True(steppedStore.TryBeginRun(), "TryBeginRun was refused.");
        stepped.Execute();
      }
      Assert.True(fullStore.TryBeginRun(), "TryBeginRun was refused.");
      full.Execute();

      // Assert: Both finished with the same map and the same set of pieces.
      Assert.True(steppedStore.Current.Result == EnGenResult.Finished && fullStore.Current.Result == EnGenResult.Finished,
        $"Results: {steppedStore.Current.Result}, {fullStore.Current.Result}.");
      MapCompare.EqualIgnoringOrderAndRevisions(PublishedWorld(fullStore).Map, PublishedWorld(steppedStore).Map);
    }

    [Fact]
    public void Execute_AreaRuns_EachFinishTheirArea()
    {
      // Arrange: Area-by-area generator and an uninterrupted one on the default config.
      var statusStore = new GenerationStatusStore();
      var generator = new LevelGenerator(EnRunKind.Area, DefaultConfig(), DebugThemeCatalog.Shared, statusStore);
      var fullStore = new GenerationStatusStore();
      Assert.True(fullStore.TryBeginRun(), "TryBeginRun was refused.");
      new LevelGenerator(EnRunKind.All, DefaultConfig(), DebugThemeCatalog.Shared, fullStore).Execute();
      var worlds = new List<LilWorld>();
      var results = new List<EnGenResult>();

      // Act: Three Area runs: the root; the outside expansion; the room, built in two stages.
      for (var run = 0; run < 3; run++)
      {
        Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
        generator.Execute();
        worlds.Add(PublishedWorld(statusStore));
        results.Add(statusStore.Current.Result);
      }

      // Assert: Every run ended with its area finished, the last one with the level.
      Assert.True(results.SequenceEqual([EnGenResult.Paused, EnGenResult.Paused, EnGenResult.Finished]), $"Results: {string.Join(", ", results)}.");
      Assert.True(worlds.Select(world => world.Stats.Steps).SequenceEqual([1L, 2L, 4L]),
        $"Steps: {string.Join(", ", worlds.Select(world => world.Stats.Steps))}.");
      Assert.True(worlds.All(world => world.Map.Areas.All(area => area.State != EnAreaState.Building)), "A run stopped in the middle of an area.");

      // Assert: The map is the one of the uninterrupted run.
      MapCompare.EqualIgnoringOrderAndRevisions(PublishedWorld(fullStore).Map, worlds[^1].Map);
    }

    [Fact]
    public void Execute_AreaRunPausedInsideAnArea_IsFinishedByTheNextAreaRun()
    {
      // Arrange: Two Area runs done, so the next one builds the room; it is asked to pause before the room's second stage.
      var statusStore = new GenerationStatusStore();
      var generator = new LevelGenerator(EnRunKind.Area, DefaultConfig(), DebugThemeCatalog.Shared, statusStore);
      for (var run = 0; run < 2; run++)
      {
        Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
        generator.Execute();
      }
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var reached = 0;
      var accepted = false;
      generator.StopCheckTestHook = () =>
      {
        // The hook runs after a boundary's pause check, so a request at the first boundary takes effect at the second.
        if (++reached == 1) accepted = generator.TryRequestPause();
      };

      // Act: Run into the pause.
      generator.Execute();
      generator.StopCheckTestHook = null;

      // Assert: Stopped at the step boundary, with the room partially built.
      Assert.True(accepted, "Pause request was refused.");
      var paused = PublishedWorld(statusStore);
      Assert.True(statusStore.Current.Result == EnGenResult.Paused && paused.Stats.Steps == 3,
        $"Result {statusStore.Current.Result} after {paused.Stats.Steps} steps.");
      Assert.True(paused.Map.Areas.Count(area => area.State == EnAreaState.Building) == 1, "The room is not partially built.");

      // Act: Run once more.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();

      // Assert: The room is finished and the level with it.
      var finished = PublishedWorld(statusStore);
      Assert.True(statusStore.Current.Result == EnGenResult.Finished && finished.Stats.Steps == 4,
        $"Result {statusStore.Current.Result} after {finished.Stats.Steps} steps.");
    }

    /// <summary>
    /// Runs a new generator and cancels it at the given step boundary, just after its pause check.
    /// </summary>
    /// <param name="checkpoint">1-based step boundary: 1 prepass, 2 graph, 3-6 map steps, 7 finalization.</param>
    /// <param name="requestPause">True to request a pause right after the cancel.</param>
    /// <returns>The generator, its status store and whether the pause was accepted.</returns>
    private static (LevelGenerator Generator, GenerationStatusStore Store, bool PauseAccepted) RunCanceledAt(int checkpoint, bool requestPause)
    {
      var statusStore = new GenerationStatusStore();
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      var generator = new LevelGenerator(EnRunKind.All, DefaultConfig(), DebugThemeCatalog.Shared, statusStore);
      using var cancellationTokenSource = new CancellationTokenSource();
      var reached = 0;
      var accepted = false;
      generator.StopCheckTestHook = () =>
      {
        if (++reached != checkpoint) return;
        cancellationTokenSource.Cancel();
        if (requestPause) accepted = generator.TryRequestPause();
      };
      generator.Execute(cancellationTokenSource.Token);
      generator.StopCheckTestHook = null;
      Assert.True(reached == checkpoint, $"Run stopped at checkpoint {reached}, expected {checkpoint}.");
      return (generator, statusStore, accepted);
    }

    [Theory]
    [InlineData(1, EnPhase.Prepass, 0)]
    [InlineData(2, EnPhase.Graph, 0)]
    [InlineData(3, EnPhase.Map, 0)]
    [InlineData(4, EnPhase.Map, 1)]
    [InlineData(5, EnPhase.Map, 2)]
    [InlineData(6, EnPhase.Map, 3)]
    [InlineData(7, EnPhase.Finalization, 4)]
    public void Execute_PauseRightAfterCancel_PublishesRealizedMapAndResumes(int checkpoint, EnPhase phase, long steps)
    {
      // Arrange: An uninterrupted run to compare with.
      var fullStore = new GenerationStatusStore();
      Assert.True(fullStore.TryBeginRun(), "TryBeginRun was refused.");
      new LevelGenerator(EnRunKind.All, DefaultConfig(), DebugThemeCatalog.Shared, fullStore).Execute();

      // Act: Cancel at the checkpoint, with a pause requested before the result is published.
      var (generator, statusStore, accepted) = RunCanceledAt(checkpoint, requestPause: true);

      // Assert: The pause wins, and the published world stopped there with up-to-date pieces.
      Assert.True(accepted, "Pause request was refused.");
      Assert.True(statusStore.Current.Result == EnGenResult.Paused, $"Result: {statusStore.Current.Result}, error: {statusStore.Current.Error}.");
      Assert.True(statusStore.Current.Error is null, $"Error: {statusStore.Current.Error}.");
      var world = PublishedWorld(statusStore);
      Assert.True(world.Phase == phase && world.Stats.Steps == steps, $"Stopped in {world.Phase} after {world.Stats.Steps} steps.");
      var stale = MapCompare.StaleChunks(world.Map);
      Assert.True(stale.Count == 0, $"Stale chunks: {string.Join(", ", stale)}.");

      // Act: Resume without interruptions.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();

      // Assert: The run finishes with the map of the uninterrupted run.
      Assert.True(statusStore.Current.Result == EnGenResult.Finished, $"Resumed result: {statusStore.Current.Result}.");
      MapCompare.EqualIgnoringOrderAndRevisions(PublishedWorld(fullStore).Map, PublishedWorld(statusStore).Map);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    public void Execute_CancelWithoutPause_PublishesCancelledWithoutWorld(int checkpoint)
    {
      // Act: Cancel at the checkpoint; nobody requests a pause.
      var (generator, statusStore, _) = RunCanceledAt(checkpoint, requestPause: false);

      // Assert: The run is canceled, hides its world and can no longer be paused.
      Assert.True(statusStore.Current.Result == EnGenResult.Cancelled, $"Result: {statusStore.Current.Result}.");
      Assert.True(statusStore.CurrentSnapshot.World is null, "A canceled run published its world.");
      Assert.False(generator.TryRequestPause(), "A canceled run accepted a pause request.");
      Assert.True(statusStore.Current.Result == EnGenResult.Cancelled, $"Result after the pause request: {statusStore.Current.Result}.");
    }

    [Fact]
    public void Execute_CanceledBeforeMapStep_LeavesMapUnchanged()
    {
      // Arrange: A run stopped right after the graph phase, so the map phase has not started.
      var statusStore = new GenerationStatusStore();
      var generator = new LevelGenerator(EnRunKind.All, DefaultConfig(new CnfDebug { EndAtPhase = EnPhase.Graph }), DebugThemeCatalog.Shared, statusStore);
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();
      var paused = PublishedWorld(statusStore);
      Assert.True(paused.Phase == EnPhase.Map && paused.Map.Spaces.Count == 0, $"Paused at {paused.Phase} with {paused.Map.Spaces.Count} spaces.");

      // Act: Resume with a canceled token, then run a single step.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();
      generator.Execute(cancellationTokenSource.Token);
      var canceledResult = statusStore.Current.Result;
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.SetRunKind(EnRunKind.Step);
      generator.Execute();
      var afterStep = PublishedWorld(statusStore);

      // Assert: The canceled run did no map step: the single step afterward is the root step.
      Assert.True(canceledResult == EnGenResult.Cancelled, $"Canceled run result: {canceledResult}.");
      Assert.True(afterStep.Stats.Steps == 1, $"Steps after the single step: {afterStep.Stats.Steps}.");
      Assert.True(afterStep.Map.Areas.Count == 1 && afterStep.Map.Areas[0].State == EnAreaState.Planned,
        $"Areas after the single step: {afterStep.Map.Areas.Count}.");
    }

    [Fact]
    public void Execute_DefaultConfig_ForcesNothingAndUsesPlaceholder()
    {
      // Arrange: Whole-level generator on the default config.
      var statusStore = new GenerationStatusStore();
      var config = DefaultConfig();
      var generator = new LevelGenerator(EnRunKind.All, config, DebugThemeCatalog.Shared, statusStore);

      // Act: Run to the end.
      Assert.True(statusStore.TryBeginRun(), "TryBeginRun was refused.");
      generator.Execute();
      var world = PublishedWorld(statusStore);

      // Assert: Nothing forced; the map is the placeholder's outside, room and rest in one space.
      Assert.Null(config.Map.DebugOpts.ForcedBuilder);
      Assert.True(statusStore.Current.Result == EnGenResult.Finished, $"Result: {statusStore.Current.Result}.");
      Assert.True(world.Map.Spaces.Count == 1 && world.Map.Areas.Count == 3,
        $"Spaces: {world.Map.Spaces.Count}, areas: {world.Map.Areas.Count}.");
      Assert.True(BuilderOf(world, 0) == "placeholder", $"Builder: '{BuilderOf(world, 0)}'.");
    }
  }
}
