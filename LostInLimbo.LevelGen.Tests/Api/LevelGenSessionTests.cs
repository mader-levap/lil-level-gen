using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using System.Diagnostics;

using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Api;

/// <summary>
/// Tests the level generation session API end to end, grouped into suites by command
/// (Restore, Start, Resume, Pause, Cancel, Clear), plus suites for the initial state, the reported seed,
/// failed resumes, world isolation and the command races.
/// </summary>
/// <remarks>
/// Every test method gets a fresh <see cref="LevelGenSession"/> (xunit constructs a new
/// test-class instance per test), so each test starts from the pristine never-ran state with
/// no teardown, no shared global state, and no dependence on test order or suite selection.
/// </remarks>
public sealed class LevelGenSessionTests
{
  /// <summary>Longest wait for one run to reach a terminal state.</summary>
  private static readonly TimeSpan TerminalTimeout = TimeSpan.FromSeconds(10);

  /// <summary>
  /// Config with a short test builder sleep, giving tests a safe window to observe
  /// mid-run state (Running, hidden world) before the run reaches a terminal state.
  /// The sleep is split evenly across the test builder steps (100 ms per step by default).
  /// </summary>
  /// <param name="sleep">Total ms the generator should sleep instead of doing generation.</param>
  /// <param name="failAtStart">If true, the generator fails at start.</param>
  /// <param name="steps">How many test builder steps the generation is split into.</param>
  /// <param name="failGraphBuild">If true, the graph build reports failure.</param>
  /// <param name="failGraphValidation">If true, graph validation reports failure after a successful build.</param>
  /// <param name="endAtPhase">If not null, the run stops after this phase finishes.</param>
  /// <param name="warnGraphValidation">If true, a successful graph validation also reports a warning.</param>
  private static CnfLevelGeneration Config(int sleep = 1000, bool failAtStart = false, int steps = CnfDebug.DefaultTestBuilderSteps,
    bool failGraphBuild = false, bool failGraphValidation = false, EnPhase? endAtPhase = null, bool warnGraphValidation = false)
  {
    return TestConfigs.WithDebug(new CnfDebug
    {
      TestBuilderSleep = sleep,
      TestBuilderSteps = steps,
      FailAtStart = failAtStart,
      FailGraphBuild = failGraphBuild,
      FailGraphValidation = failGraphValidation,
      WarnGraphValidation = warnGraphValidation,
      EndAtPhase = endAtPhase,
    });
  }

  /// <summary>
  /// Config for a run that must still be in flight when the test issues its command
  /// (Cancel/Pause/Clear).
  /// </summary>
  private static CnfLevelGeneration InFlightConfig() => Config(sleep: 5_000, steps: 50);

  /// <summary>Polls the given session until no run is in flight; fails the test on timeout.</summary>
  private static void WaitForTerminal(LevelGenSession session)
  {
    var stopwatch = Stopwatch.StartNew();
    while (session.Status().Result == EnGenResult.Running)
    {
      if (stopwatch.Elapsed > TerminalTimeout)
        Assert.Fail($"Generation did not reach a terminal state within {TerminalTimeout}.");
      Thread.Sleep(2);
    }
  }

  /// <summary>
  /// Tests <see cref="LevelGenSession.Restore"/> and <see cref="LevelGenSession.CanRestore"/>: what is refused, the
  /// state after a restore and the commands on a restored run. That a restored run ends like an unsaved one is tested
  /// in <see cref="LevelGenSessionMapTests"/>.
  /// </summary>
  public sealed class RestoreTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    /// <summary>A world of the default config (or the given one) paused after that many Step runs.</summary>
    private static LilWorld PausedWorld(CnfLevelGeneration? config = null, int steps = 2)
    {
      var session = new LevelGenSession();
      Assert.True(session.Start(EnRunKind.Step, config ?? CnfLevelGeneration.Default, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(session);
      for (var step = 1; step < steps; step++)
      {
        Assert.True(session.Resume(EnRunKind.Step), "Resume was refused.");
        WaitForTerminal(session);
      }
      Assert.True(session.Status().Result == EnGenResult.Paused, $"Result: {session.Status().Result}.");
      return session.World()!;
    }

    /// <summary>Checks that both methods refuse a world for a reason holding the text, and that the session keeps its state.</summary>
    private void AssertRefused(LilWorld world, string reason)
    {
      var status = _session.Status();
      var before = _session.World();

      Assert.False(LevelGenSession.CanRestore(world, out var problem), "The world was accepted.");
      Assert.Contains(reason, problem);
      var exception = Assert.Throws<ArgumentException>(() => _session.Restore(world));
      Assert.Contains(reason, exception.Message);

      Assert.Same(status, _session.Status());
      DeepAssert.Equal(before, _session.World());
    }

    [Fact]
    public void Restore_OfPausedWorld_IsAccepted()
    {
      // Arrange: A paused world.
      var world = PausedWorld();

      // Act/Assert: The base case of the refusals below.
      Assert.True(LevelGenSession.CanRestore(world, out var problem), $"Refused: {problem}");
      Assert.Null(problem);
      Assert.True(_session.Restore(world), "The restore was refused.");
    }

    [Fact]
    public void Restore_WithNullWorld_ThrowsArgumentNullException()
    {
      // Act/Assert: Both methods require a world.
      Assert.Throws<ArgumentNullException>(() => _session.Restore(null!));
      Assert.Throws<ArgumentNullException>(() => LevelGenSession.CanRestore(null!, out _));
    }

    [Fact]
    public void Restore_WithoutConfig_IsRefused()
    {
      // Arrange: A paused world that lost its config.
      var world = PausedWorld();
      world.Meta.Config = null;

      // Act/Assert: The reason names the configuration.
      AssertRefused(world, "no configuration");
    }

    [Fact]
    public void Restore_WithInvalidConfig_IsRefused()
    {
      // Arrange: A paused world whose config violates its own invariants.
      var world = PausedWorld();
      world.Meta.Config = Config(steps: 0);

      // Act/Assert: The reason names the configuration.
      AssertRefused(world, "configuration is invalid");
    }

    [Fact]
    public void Restore_WithoutCatalog_IsRefused()
    {
      // Arrange: A paused world that lost its catalog.
      var world = PausedWorld();
      world.Meta.Catalog = null;

      // Act/Assert: The reason names the catalog.
      AssertRefused(world, "no theme catalog");
    }

    [Fact]
    public void Restore_WithErrorsInCatalog_IsRefused_ButNotWithWarnings()
    {
      // Arrange: Two paused worlds, one with a theme that has no assets, one with a theme that has no material for railings.
      var (broken, odd) = (PausedWorld(), PausedWorld());
      var debug = DebugThemeCatalog.Create();
      broken.Meta.Catalog = ThmCatalog.CreateUnchecked(new ThmAssets(), debug.Degeneration, debug.Themes.Values);
      var theme = debug.Themes["debug"];
      var finishes = theme.Defaults!.Finishes.Where(finish => finish.Key != EnSurfaceRole.Railing).ToDictionary(finish => finish.Key, finish => finish.Value);
      odd.Meta.Catalog = ThmCatalog.CreateUnchecked(debug.Assets, debug.Degeneration, [theme with { Defaults = theme.Defaults with { Finishes = finishes } }]);
      var warnings = ThemeCatalogValidation.Validate(odd.Meta.Catalog);
      Assert.True(warnings.Success && warnings.Issues.Count > 0, "The odd catalog has no warnings.");

      // Act/Assert: Only errors are refused, with the reason.
      AssertRefused(broken, "theme catalog is invalid");
      Assert.True(LevelGenSession.CanRestore(odd, out var problem), $"Refused: {problem}");
    }

    [Fact]
    public void Restore_OfCompletedWorld_IsRefused_AndSessionKeepsItsRun()
    {
      // Arrange: A finished run; its session is the one asked to restore.
      Assert.True(_session.Start(EnRunKind.All, CnfLevelGeneration.Default, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      var world = _session.World()!;

      // Act/Assert: A completed world has nothing left to continue.
      AssertRefused(world, "complete");
    }

    [Fact]
    public void Restore_WithUndefinedPhase_IsRefused()
    {
      // Arrange: A paused world in a phase that does not exist.
      var world = PausedWorld();
      world.Phase = (EnPhase)200;

      // Act/Assert: The reason names the phase.
      AssertRefused(world, "phase");
    }

    [Theory]
    [InlineData(EnPhase.Prepass)]
    [InlineData(EnPhase.Graph)]
    public void Restore_WithGraphBuiltBeforeItsPhaseEnded_IsRefused(EnPhase phase)
    {
      // Arrange: A built graph in a phase before its end; a failed graph validation leaves one in the graph phase.
      var world = PausedWorld();
      world.Phase = phase;

      // Act/Assert: Both phases need an empty graph.
      AssertRefused(world, "graph");
    }

    [Fact]
    public void Restore_OfValidationErrorWorld_IsRefused()
    {
      // Arrange: A run whose graph failed validation.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0, failGraphValidation: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Status().Result == EnGenResult.ValidationError, $"Result: {_session.Status().Result}.");

      // Act/Assert: The graph is already built, which the graph phase doesn't allow.
      AssertRefused(_session.World()!, "graph");
    }

    [Fact]
    public void Restore_WithInvalidGraph_IsRefusedOnlyWhenValidationIsEnabled()
    {
      // Arrange: A paused world whose graph lost its nodes.
      var config = CnfLevelGeneration.Default;
      var world = PausedWorld(config);
      world.Graph.Nodes.Clear();
      world.Meta.Config = config with { Graph = config.Graph with { ValidatorOpts = config.Graph.ValidatorOpts with { Enabled = true } } };

      // Act/Assert: Refused with validation, as such a graph could not have got this far.
      AssertRefused(world, "graph");

      // Act/Assert: Without validation nobody asked for a valid graph.
      world.Meta.Config = config with { Graph = config.Graph with { ValidatorOpts = config.Graph.ValidatorOpts with { Enabled = false } } };
      Assert.True(LevelGenSession.CanRestore(world, out var problem), $"Refused: {problem}");
    }

    [Theory]
    [InlineData("Graph")]
    [InlineData("Nodes")]
    [InlineData("Edges")]
    [InlineData("Node")]
    [InlineData("Pois")]
    [InlineData("Poi")]
    [InlineData("Reach")]
    [InlineData("OpenReach")]
    [InlineData("Reach solutions")]
    [InlineData("Edge")]
    [InlineData("Conditions")]
    [InlineData("Condition")]
    [InlineData("Map")]
    [InlineData("Stats")]
    [InlineData("Meta")]
    public void Restore_WithMissingData_IsRefused(string what)
    {
      // Arrange: Graph validation off, so nothing else notices.
      var config = CnfLevelGeneration.Default;
      var world = PausedWorld(config);
      world.Meta.Config = config with { Graph = config.Graph with { ValidatorOpts = config.Graph.ValidatorOpts with { Enabled = false } } };
      var reason = what;
      switch (what)
      {
        case "Graph": world.Graph = null!; break;
        case "Nodes": world.Graph = new() { Nodes = null! }; reason = "Graph"; break;
        case "Edges": world.Graph = new() { Edges = null! }; reason = "Graph"; break;
        case "Node": world.Graph.Nodes.Add(null!); reason = "Graph"; break;
        case "Pois": world.Graph.Nodes[0] = world.Graph.Nodes[0] with { Pois = null! }; reason = "Graph"; break;
        case "Poi": world.Graph.Nodes[0] = world.Graph.Nodes[0] with { Pois = [new LilPoi { Id = Guid.NewGuid(), Type = default }, null!] }; reason = "Graph"; break;
        case "Reach": world.Graph.Nodes[0] = world.Graph.Nodes[0] with { Reach = null! }; reason = "Graph"; break;
        case "OpenReach": world.Graph.Nodes[0] = world.Graph.Nodes[0] with { OpenReach = null! }; reason = "Graph"; break;
        case "Reach solutions":
          world.Graph.Nodes[0] = world.Graph.Nodes[0] with { Reach = new() { [Guid.NewGuid()] = [], [Guid.NewGuid()] = null! } };
          reason = "Graph";
          break;
        case "Edge": world.Graph.Edges.Add(null!); reason = "Graph"; break;
        case "Conditions":
          world.Graph.Edges.Add(new LilEdge { Id = Guid.NewGuid(), From = Guid.NewGuid(), To = Guid.NewGuid(), Conditions = null! });
          reason = "Graph";
          break;
        case "Condition":
          world.Graph.Edges.Add(new LilEdge { Id = Guid.NewGuid(), From = Guid.NewGuid(), To = Guid.NewGuid(), Conditions = [new LilCondition { Type = EnConditionType.ReqSolution, RequiresPoi = Guid.NewGuid() }, null!] });
          reason = "Graph";
          break;
        case "Map": world.Map = null!; break;
        case "Meta": world.Meta = null!; break;
        default: world.Stats = null!; break;
      }

      // Act/Assert: Without the session check, whose world comparison is covered elsewhere.
      Assert.False(LevelGenSession.CanRestore(world, out var problem), "The world was accepted.");
      Assert.Contains(reason, problem, StringComparison.OrdinalIgnoreCase);
      Assert.Throws<ArgumentException>(() => _session.Restore(world));
    }

    [Fact]
    public void Restore_WithBrokenMap_IsRefused()
    {
      // Arrange: A dangling reference, and in another world a cycle of parents.
      var dangling = PausedWorld();
      dangling.Map.Areas[0] = dangling.Map.Areas[0] with { SpaceId = 99 };
      var cycle = PausedWorld();
      cycle.Map.Areas[0].ParentId = cycle.Map.Areas[1].Id;

      // Act/Assert: Both are refused as broken maps.
      AssertRefused(dangling, "map is broken");
      AssertRefused(cycle, "map is broken");
    }

    [Theory]
    [InlineData(EnAreaState.Planned)]
    [InlineData(EnAreaState.Building)]
    public void Restore_WithPendingAreaOfUnknownBuilder_IsRefused(EnAreaState state)
    {
      // Arrange: A pending area whose builder this library doesn't have.
      var world = PausedWorld();
      var area = world.Map.Areas.First(area => area.State is EnAreaState.Planned or EnAreaState.Building);
      world.Map.Strings.Add("castle");
      area.Builder = world.Map.Strings.Count - 1;
      area.State = state;

      // Act/Assert: Resuming would fail and lose the world.
      AssertRefused(world, "castle");

      // Act/Assert: A removed or finished area is never built, so its builder does not matter.
      area.State = EnAreaState.Finalized;
      Assert.True(LevelGenSession.CanRestore(world, out var problem), $"Refused: {problem}");
      world.Map.Areas.Add(area with { Id = world.Map.Areas.Count + 1, State = state, Removed = true });
      Assert.True(LevelGenSession.CanRestore(world, out problem), $"Refused: {problem}");
    }

    [Fact]
    public void Restore_WhileRunning_ReturnsFalseAndKeepsRun()
    {
      // Arrange: A run in flight.
      var world = PausedWorld();
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");

      // Act: Restore over the run.
      var restored = _session.Restore(world);

      // Assert: Refused; the run can still be canceled, and the next run takes the next id.
      Assert.False(restored, "The restore replaced a running run.");
      Assert.True(_session.Status().Result == EnGenResult.Running, $"Result: {_session.Status().Result}.");
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Status().Result == EnGenResult.Cancelled, $"Result: {_session.Status().Result}.");
      Assert.True(_session.Restore(world), "The restore was refused.");
      Assert.Equal(2, _session.World()!.RunId);
    }

    [Fact]
    public void Restore_TakesNextRunId_KeptByResume()
    {
      // Arrange: A session with one run.
      Assert.True(_session.Start(EnRunKind.Step, CnfLevelGeneration.Default, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      var world = PausedWorld();

      // Act: Restore a world, then resume it to the end.
      Assert.True(_session.Restore(world), "The restore was refused.");
      var restored = _session.World()!.RunId;
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      WaitForTerminal(_session);

      // Assert: Its own id, then the next one for a new run.
      Assert.Equal(2, restored);
      Assert.Equal(2, _session.World()!.RunId);
      Assert.True(_session.Start(EnRunKind.All, CnfLevelGeneration.Default, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(3, _session.World()!.RunId);
    }

    [Fact]
    public void Restore_ReportsSeedCompletionAndWarnings()
    {
      // Arrange: A paused run with a seed and a graph warning.
      var config = Config(sleep: 0, warnGraphValidation: true);
      config = config with { General = config.General with { Seed = 77 } };
      var world = PausedWorld(config, steps: 3);

      // Act: Restore it.
      Assert.True(_session.Restore(world), "The restore was refused.");

      // Assert: 3 of 10 map steps are done: 5% before the map, 90% for the map.
      var status = _session.Status();
      Assert.Equal(77, status.Seed);
      Assert.Equal(0.05f + 0.9f * 0.3f, status.Completion, 4);
      Assert.Equal(EnIssueCode.DebugWarning, Assert.Single(status.ValidationIssues).Code);
      Assert.Null(status.Error);
    }

    [Fact]
    public void Restore_TakesCopy_AndDoesNotChangeGivenWorld()
    {
      // Arrange: A paused world without a run id, and another session that restored a copy of it.
      var world = PausedWorld();
      world.RunId = 0;
      var untouched = WorldCopy.Copy(world)!;
      var reference = new LevelGenSession();
      Assert.True(reference.Restore(untouched), "The restore was refused.");
      untouched = WorldCopy.Copy(world)!;

      // Act: Restore, check the given world, then wreck it.
      Assert.True(_session.Restore(world), "The restore was refused.");
      DeepAssert.Equal(untouched, world);
      var shown = _session.World()!;
      world.Map.Areas.Clear();
      world.Graph.Nodes.Clear();
      world.Stats.Steps = 1000;
      world.Phase = EnPhase.Completed;
      shown.Map.Strings.Clear();

      // Assert: The session is not affected, and ends like the other one.
      foreach (var session in new[] { reference, _session })
      {
        Assert.True(session.Resume(EnRunKind.All), "Resume was refused.");
        WaitForTerminal(session);
        Assert.True(session.Status().Result == EnGenResult.Finished, $"Result: {session.Status().Result} ({session.Status().Error?.Message}).");
      }
      DeepAssert.Equal(reference.World(), _session.World());
    }

    [Fact]
    public void World_OfRestoredRun_SampledBeforeResume_IsNotChangedByIt()
    {
      // Arrange: A restored run that is resumed to the end between sampling and copying the world.
      var world = PausedWorld();
      Assert.True(_session.Restore(world), "The restore was refused.");
      var expected = _session.World();
      _session.WorldSampleTestHook = () =>
      {
        _session.WorldSampleTestHook = null;
        Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
        WaitForTerminal(_session);
      };

      // Act: Read the world; the hook resumes the run meanwhile.
      var sampled = _session.World();

      // Assert: Still the paused world, although the run finished.
      Assert.True(_session.Status().Result == EnGenResult.Finished, $"Result: {_session.Status().Result}.");
      DeepAssert.Equal(expected, sampled);
    }

    [Fact]
    public void Commands_OnRestoredRun_WorkLikeOnPausedOne()
    {
      // Arrange: A restored run of a slow config.
      var world = PausedWorld(Config(sleep: 0));
      world.Meta.Config = InFlightConfig();
      Assert.True(_session.Restore(world), "The restore was refused.");

      // Act/Assert: Nothing to pause or cancel yet.
      Assert.False(_session.Pause(), "A paused run was paused.");
      Assert.False(_session.Cancel(), "A paused run was canceled.");

      // Act/Assert: Resume, then pause.
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      Assert.True(_session.Pause(), "Pause was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Status().Result == EnGenResult.Paused, $"Result: {_session.Status().Result}.");

      // Act/Assert: Restore again over it, resume and cancel.
      Assert.True(_session.Restore(world), "The second restore was refused.");
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Status().Result == EnGenResult.Cancelled, $"Result: {_session.Status().Result}.");

      // Act/Assert: Restore and clear.
      Assert.True(_session.Restore(world), "The third restore was refused.");
      Assert.True(_session.Clear(TimeSpan.Zero), "Clear was refused.");
      Assert.True(_session.Status() == GenerationStatus.Default, $"Status: {_session.Status()}.");
      Assert.False(_session.Resume(EnRunKind.All), "A cleared run was resumed.");
    }

    [Fact]
    public void Resume_OfRestoredRun_WhenLaunchFails_KeepsIt()
    {
      // Arrange: A restored run and a hook that fails the thread start.
      Assert.True(_session.Restore(PausedWorld()), "The restore was refused.");
      var status = _session.Status();
      var world = _session.World();
      var failure = new InvalidOperationException("Launch failure.");
      _session.BeforeThreadStartTestHook = () => throw failure;

      // Act: Resume it while the hook throws.
      var resumed = _session.Resume(EnRunKind.All);
      _session.BeforeThreadStartTestHook = null;

      // Assert: Still paused with the reason, and it can be resumed again.
      Assert.False(resumed, "A failed resume should return false.");
      Assert.True(_session.Status() == status with { Error = failure }, $"Status: {_session.Status()}.");
      DeepAssert.Equal(world, _session.World());
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Status().Result == EnGenResult.Finished, $"Result: {_session.Status().Result}.");
    }

    [Fact]
    public void Start_WithInvalidProps_ThrowsWithoutClaimingRun()
    {
      // Act/Assert: Props that could not be saved later are refused at once.
      Assert.Throws<ArgumentOutOfRangeException>(
        () => _session.Start(EnRunKind.All, CnfLevelGeneration.Default, DebugThemeCatalog.Shared, props: new PropMain { Difficulty = -1 }));
      Assert.Equal(EnGenResult.None, _session.Status().Result);
    }
  }

  /// <summary>Tests the pristine never-ran state exposed before any command runs.</summary>
  public sealed class InitialStateTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void Status_BeforeAnyRun_ReportsNoneWithNullWorld()
    {
      // Arrange: A fresh session starts in the never-ran state.

      // Act/Assert: The session reports the never-ran status and exposes no world.
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.Null(_session.World());
    }
  }

  /// <summary>
  /// Tests <see cref="LevelGenSession.Start(EnRunKind, CnfLevelGeneration, ThmCatalog, CancellationToken, PropMain)"/>: claims,
  /// validation and start failures.
  /// </summary>
  public sealed class StartTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void Start_WithStepKind_ReportsRunningWorldNull_ThenPausedWorldVisible()
    {
      // Arrange: Fresh session in its never-ran state.

      // Act: Start a stepwise run.
      var started = _session.Start(EnRunKind.Step, Config(), DebugThemeCatalog.Shared);

      // Assert: The run is in flight and its world stays hidden while being mutated.
      Assert.True(started, "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);
      Assert.Null(_session.World());

      // Act: Wait for the test builder work to end.
      WaitForTerminal(_session);

      // Assert: A paused run exposes its partial world.
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Start_WhileRunIsInProgress_ReturnsFalse()
    {
      // Arrange: A run is already in flight.
      Assert.True(_session.Start(EnRunKind.Step, Config(), DebugThemeCatalog.Shared), "Start was refused.");

      // Act: Attempting to start a second run.
      var startedAgain = _session.Start(EnRunKind.All, Config(), DebugThemeCatalog.Shared);

      // Assert: The second start is refused while the first run holds the claim.
      Assert.False(startedAgain, "Second start should be refused while the first run holds the claim.");

      // Act: Let the first run finish.
      WaitForTerminal(_session);

      // Assert: Only the first run ever executed.
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
    }

    [Fact]
    public void Start_WithInvalidConfig_ThrowsAndStatusIsNotStuck()
    {
      // Arrange: Idle state and a config violating its own invariants.
      var invalid = CnfLevelGeneration.Default with
      {
        General = new CnfGeneral { Degeneration = -1.0f },
      };

      // Act/Assert: Start validates the config before claiming the run.
      Assert.Throws<ArgumentOutOfRangeException>(() => _session.Start(EnRunKind.All, invalid, DebugThemeCatalog.Shared));

      // Assert: The failed call left no claim behind.
      Assert.NotEqual(EnGenResult.Running, _session.Status().Result);

      // Assert: A subsequent valid start still works.
      Assert.True(_session.Start(EnRunKind.All, Config(), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
    }

    [Fact]
    public void Start_WithNullConfig_ThrowsArgumentNullExceptionWithoutClaimingRun()
    {
      // Act/Assert: A null config is rejected before the run is claimed.
      Assert.Throws<ArgumentNullException>("config",
        () => _session.Start(EnRunKind.All, null!, DebugThemeCatalog.Shared));

      // Assert: No claim was taken.
      Assert.NotEqual(EnGenResult.Running, _session.Status().Result);
    }

    [Fact]
    public void Start_WithTestBuilderStepsBelowOne_ThrowsNamingParameter()
    {
      // Arrange: Idle state and a config with a test builder step count below one.
      var invalid = Config(steps: 0);

      // Act/Assert: Validation rejects the step count naming the offending parameter.
      Assert.Throws<ArgumentOutOfRangeException>("TestBuilderSteps",
        () => _session.Start(EnRunKind.All, invalid, DebugThemeCatalog.Shared));

      // Assert: The failed call left no claim behind.
      Assert.NotEqual(EnGenResult.Running, _session.Status().Result);
    }

    [Fact]
    public void Start_WithInvalidRunKind_ThrowsWithoutClaimingRun()
    {
      // Arrange: Idle state and an out-of-range cast of EnRunKind.
      var invalidKind = (EnRunKind)99;

      // Act/Assert: Start rejects an undefined run kind before claiming the run.
      Assert.Throws<ArgumentOutOfRangeException>("enRunKind",
        () => _session.Start(invalidKind, Config(), DebugThemeCatalog.Shared));

      // Assert: No claim was taken.
      Assert.NotEqual(EnGenResult.Running, _session.Status().Result);

      // Assert: A subsequent valid start still works.
      Assert.True(_session.Start(EnRunKind.All, Config(), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
    }

    [Fact]
    public void Start_WithFailAtStart_PublishesErrorAndWorldIsNull()
    {
      // Arrange: Debug config that fails immediately.
      var config = Config(failAtStart: true);

      // Act: Start the run and wait for the failure.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The error is reported with details and the partial world stays hidden.
      Assert.Equal(EnGenResult.Error, _session.Status().Result);
      Assert.NotNull(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Start_WithFailGraphBuild_PublishesErrorAndWorldIsNull()
    {
      // Arrange: Debug config that fails the graph build.
      var config = Config(failGraphBuild: true);

      // Act: Start the run and wait for the failure.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The failed build fails the run; the partially built graph stays hidden.
      Assert.Equal(EnGenResult.Error, _session.Status().Result);
      Assert.NotNull(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Start_WithValidationFailure_PublishesValidationErrorAndWorldVisible()
    {
      // Arrange: Debug config whose graph builds but fails validation.
      var config = Config(failGraphValidation: true);

      // Act: Start the run and wait for the validation failure.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: Unlike a plain error, the validation failure is reported distinctly, carries
      // its reason instead of an exception, and exposes the built graph for debugging.
      Assert.Equal(EnGenResult.ValidationError, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      IssueAssert.SingleError(LilResult.FromIssues(_session.Status().ValidationIssues), EnIssueCode.DebugFailure, "Deliberate validation failure.");
      var world = _session.World();
      Assert.NotNull(world);
      Assert.Equal(EnPhase.Graph, world.Phase);
      Assert.NotEmpty(world.Graph.Nodes);
    }

    [Fact]
    public void Start_WithEndAtPhaseGraph_PublishesPausedWithGraphAtMapPhase()
    {
      // Arrange: Fast config that stops once the graph is done.
      var config = Config(sleep: 0, endAtPhase: EnPhase.Graph);

      // Act: Start a full run and wait for it to stop.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The run pauses at the start of the map phase and exposes the built graph.
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      var world = _session.World();
      Assert.NotNull(world);
      Assert.Equal(EnPhase.Map, world.Phase);
      Assert.NotEmpty(world.Graph.Nodes);
      Assert.Equal(0L, world.Stats.Steps);
    }

    [Fact]
    public void Start_AfterValidationErrorRun_Succeeds()
    {
      // Arrange: A validation-failed run; ValidationError is terminal but a fresh Start may
      // claim a new run.
      Assert.True(_session.Start(EnRunKind.All, Config(failGraphValidation: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.ValidationError, _session.Status().Result);

      // Act: Starting a fresh run after the validation failure.
      var started = _session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared);

      // Assert: The fresh run completes normally and replaces the failed run's state,
      // including the stale failure reason.
      Assert.True(started, "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.Empty(_session.Status().ValidationIssues);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Start_WithValidationWarning_FinishesAndFreshStartClearsWarning()
    {
      // Arrange: A run whose graph validation reports a warning.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0, warnGraphValidation: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The warning does not fail the run and is visible in the status.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      var warning = Assert.Single(_session.Status().ValidationIssues);
      Assert.Equal(EnIssueSeverity.Warning, warning.Severity);
      Assert.NotNull(_session.World());

      // Act: Start a fresh run without the warning.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The fresh run does not inherit the old warning.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Empty(_session.Status().ValidationIssues);
    }

    [Fact]
    public void Start_AfterErrorRun_Succeeds()
    {
      // Arrange: A failed run; Error is terminal but a fresh Start may claim a new run.
      Assert.True(_session.Start(EnRunKind.All, Config(failAtStart: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Error, _session.Status().Result);

      // Act: Starting a fresh run after the failure.
      var started = _session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared);

      // Assert: The fresh run completes normally and replaces the failed run's state.
      Assert.True(started, "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.NotNull(_session.World());
    }
  }

  /// <summary>Tests <see cref="LevelGenSession.Resume"/>: stepwise and whole-level resumes.</summary>
  public sealed class ResumeTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void Start_WithStepKind_ThenResumeWithAllKind_Finishes()
    {
      // Arrange: A stepwise run paused after its first segment.
      Assert.True(_session.Start(EnRunKind.Step, Config(), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      // Act: Resume as a full run.
      var resumed = _session.Resume(EnRunKind.All);

      // Assert: Resume honors the new run kind and completes the level.
      Assert.True(resumed, "Resume was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());

      // Assert: Resuming an already finished run is refused.
      Assert.False(_session.Resume(EnRunKind.Step), "Resume should be refused.");
    }

    [Fact]
    public void Resume_WithStepKind_RepeatedlyEventuallyFinishes()
    {
      // Arrange: A stepwise run over a three-step test builder level.
      Assert.True(_session.Start(EnRunKind.Step, Config(sleep: 0, steps: 3), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      // Act: Resume one step at a time until no step remains (guard against an endless pause).
      var resumes = 0;
      while (_session.Status().Result == EnGenResult.Paused && resumes < 10)
      {
        Assert.True(_session.Resume(EnRunKind.Step), "Resume was refused.");
        WaitForTerminal(_session);
        resumes++;
      }

      // Assert: Three steps total, so the start plus two resumes finished the level.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Equal(2, resumes);
      Assert.NotNull(_session.World());

      // Assert: The result data counted every completed step.
      Assert.Equal(3L, _session.World()!.Stats.Steps);
    }

    [Fact]
    public void Resume_AfterExplicitPause_WithAllKind_Finishes()
    {
      // Arrange: A whole-level run over a 100 ms-per-step test builder level, long enough to
      // pause into but short enough that the resumed remainder still finishes well in time.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 1000, steps: 10), DebugThemeCatalog.Shared), "Start was refused.");

      // Act: Pause the run, wait for the boundary to be observed.
      Assert.True(_session.Pause(), "Pause was refused.");
      WaitForTerminal(_session);

      // Assert: The whole-level run paused with its partial world preserved.
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      Assert.NotNull(_session.World());

      // Act: Resume the paused generation as a whole-level run again.
      var resumed = _session.Resume(EnRunKind.All);

      // Assert: The resumed run completes the level from where the pause stopped it.
      Assert.True(resumed, "Resume was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
      Assert.Equal(10L, _session.World()!.Stats.Steps);
    }

    [Fact]
    public void Resume_AfterErrorRun_ReturnsFalse()
    {
      // Arrange: A failed run; only a paused run can be resumed.
      Assert.True(_session.Start(EnRunKind.All, Config(failAtStart: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Error, _session.Status().Result);

      // Act: Attempting to resume the failed run.
      var resumed = _session.Resume(EnRunKind.All);

      // Assert: Resuming is refused because failed runs cannot be continued, and the
      // error state is left untouched.
      Assert.False(resumed, "Resume should be refused.");
      Assert.Equal(EnGenResult.Error, _session.Status().Result);
      Assert.NotNull(_session.Status().Error);
    }

    [Fact]
    public void Resume_AfterValidationErrorRun_ReturnsFalse()
    {
      // Arrange: A validation-failed run; only a paused run can be resumed, so the
      // validation state stays terminal and keeps its world for inspection.
      Assert.True(_session.Start(EnRunKind.All, Config(failGraphValidation: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.ValidationError, _session.Status().Result);

      // Act: Attempting to resume the validation-failed run.
      var resumed = _session.Resume(EnRunKind.All);

      // Assert: Resuming is refused, the validation state is untouched, and the graph
      // built by the failed run is still visible for debugging.
      Assert.False(resumed, "Resume should be refused.");
      Assert.Equal(EnGenResult.ValidationError, _session.Status().Result);
      IssueAssert.SingleError(LilResult.FromIssues(_session.Status().ValidationIssues), EnIssueCode.DebugFailure, "Deliberate validation failure.");
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Resume_WithInvalidRunKind_ThrowsWithoutClaimingRun()
    {
      // Arrange: Idle state (nothing paused to resume).
      var invalidKind = (EnRunKind)99;

      // Act/Assert: Resume rejects an undefined run kind before touching any claim.
      Assert.Throws<ArgumentOutOfRangeException>("enRunKind",
        () => _session.Resume(invalidKind));

      // Assert: No claim was taken.
      Assert.Equal(EnGenResult.None, _session.Status().Result);
    }
  }

  /// <summary>Tests <see cref="LevelGenSession.Pause()"/>: accepted pauses and no-op refusals.</summary>
  public sealed class PauseTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void Pause_WhileRunningAllKind_PublishesPausedAndWorldVisible()
    {
      // Arrange: A whole-level run long enough that it cannot finish before it is paused.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);

      // Act: Request pause of the in-flight whole-level run.
      var paused = _session.Pause();

      // Assert: The run accepted the pause and reports it as its terminal state.
      Assert.True(paused, "Pause was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      // Assert: Pausing is not an error and the partial world is preserved for inspection.
      Assert.Null(_session.Status().Error);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Pause_BeforeAnyRun_ReturnsFalse()
    {
      // Act/Assert: A fresh session with no run at all has nothing to pause.
      Assert.False(_session.Pause(), "Pause should be refused.");
    }

    [Fact]
    public void Pause_AfterFinished_ReturnsFalse()
    {
      // Arrange: A completed run with a visible world.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);

      // Act: Attempting to pause the finished run.
      var paused = _session.Pause();

      // Assert: There is nothing left to pause and the terminal state stands.
      Assert.False(paused, "Pause should be refused.");
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Pause_AfterCanceledRun_ReturnsFalse()
    {
      // Arrange: A canceled run; canceled is terminal.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);

      // Act: Attempting to pause the canceled run.
      var paused = _session.Pause();

      // Assert: There is nothing left to pause and the terminal state stands.
      Assert.False(paused, "Pause should be refused.");
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
    }
  }

  /// <summary>Tests <see cref="LevelGenSession.Cancel()"/>: accepted cancellations, token cancellation and post-cancel recovery.</summary>
  public sealed class CancelTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void Cancel_WhileRunning_PublishesCancelledWorldNullErrorNull()
    {
      // Arrange: A run long enough that it cannot finish before it is canceled.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);

      // Act: Request cancellation of the in-flight run.
      var canceled = _session.Cancel();

      // Assert: The run accepted the cancellation and reports it as its terminal state.
      Assert.True(canceled, "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);

      // Assert: Cancellation is not an error and the partial world is discarded.
      Assert.Null(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Cancel_WhenNoRunIsInFlight_ReturnsFalse()
    {
      // Arrange/Act/Assert: A fresh session with no run at all has nothing to cancel.
      Assert.False(_session.Cancel(), "Cancel should be refused.");

      // Arrange: A completed run with a visible world.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);

      // Act: Canceling after the run already reached a terminal state.
      var canceled = _session.Cancel();

      // Assert: The call is a no-op and does not disturb the finished run.
      Assert.False(canceled, "Cancel should be refused.");
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Cancel_AfterPausedRun_ReturnsFalse()
    {
      // Arrange: A paused run; it is no longer in flight, so there is nothing to cancel.
      Assert.True(_session.Start(EnRunKind.Step, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      // Act: Canceling the paused run.
      var canceled = _session.Cancel();

      // Assert: The call is a no-op; a paused run is discarded by Clear or by a fresh Start.
      Assert.False(canceled, "Cancel should be refused.");
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Start_WithPreCanceledToken_PublishesCancelled()
    {
      // Arrange: A token that is already canceled before the run starts.
      using var cancellationTokenSource = new CancellationTokenSource();
      cancellationTokenSource.Cancel();

      // Act: Start the run with the canceled token.
      var started = _session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared, cancellationTokenSource.Token);

      // Assert: The run is accepted, then ends at its first checkpoint instead of generating.
      Assert.True(started, "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Start_WithExternalToken_CancelsRunWhenTokenFires()
    {
      // Arrange: A caller-owned token linked into the run.
      using var cancellationTokenSource = new CancellationTokenSource();
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared, cancellationTokenSource.Token), "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);

      // Act: The caller cancels through its own token, not through the session's Cancel().
      cancellationTokenSource.Cancel();

      // Assert: The linked source forwards the cancellation to the run.
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Resume_AfterCanceledRun_ReturnsFalse()
    {
      // Arrange: A canceled run. Cancelled is terminal, so only a fresh Start is allowed.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);

      // Act: Attempting to resume the canceled run.
      var resumed = _session.Resume(EnRunKind.All);

      // Assert: Resuming is refused because canceled runs cannot be continued.
      Assert.False(resumed, "Resume should be refused.");
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
    }

    [Fact]
    public void Start_AfterCanceledRun_Succeeds()
    {
      // Arrange: A canceled run that discarded its partial data.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);

      // Act: Starting a fresh run after the cancellation.
      var started = _session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared);

      // Assert: The fresh run completes normally and produces a world again.
      Assert.True(started, "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
    }
  }

  /// <summary>Tests <see cref="LevelGenSession.Clear"/>: resets of idle, running and terminal state.</summary>
  public sealed class ClearTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void Clear_WhenIdle_RestoresPristineState()
    {
      // Arrange: A completed run with a visible world.
      Assert.True(_session.Start(EnRunKind.All, Config(), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());

      // Act: Clear the session.
      var cleared = _session.Clear();

      // Assert: Back to the never-ran state.
      Assert.True(cleared, "Clear was refused.");
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Clear_WhileRunning_PausesStopsAndClears()
    {
      // Arrange: A whole-level run long enough that it cannot finish before it is cleared.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);

      // Act: Clear the session while the run is in flight.
      var cleared = _session.Clear();

      // Assert: The run was paused, stopped, and the state was reset to pristine.
      Assert.True(cleared, "Clear was refused.");
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Clear_WhileRunning_WithZeroTimeout_ReturnsFalseAndKeepsState()
    {
      // Arrange: A whole-level run whose first step is still sleeping.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);

      // Act: Clear with no patience for the in-flight run.
      var cleared = _session.Clear(TimeSpan.Zero);

      // Assert: Nothing was cleared; the run is still in flight (or just paused).
      Assert.False(cleared, "Clear should be refused.");
      Assert.NotEqual(EnGenResult.None, _session.Status().Result);

      // Act: The pause request landed, so the run stops on its own; clear again without rush.
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      var clearedAfterStop = _session.Clear();

      // Assert: With the worker stopped, clearing succeeds.
      Assert.True(clearedAfterStop, "Clear was refused.");
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Clear_WhenTheRunDoesNotStopWithinTheTimeout_ReturnsFalseAndKeepsState()
    {
      // Arrange: The clear comes while the run is claimed but its thread isn't started, so it can't stop meanwhile.
      bool? cleared = null;
      _session.BeforeThreadStartTestHook = () => cleared = _session.Clear(TimeSpan.FromMilliseconds(50));

      // Act: Start a run.
      var started = _session.Start(EnRunKind.All, Config(), DebugThemeCatalog.Shared);
      _session.BeforeThreadStartTestHook = null;

      // Assert: Nothing was cleared, and the run is still this session's.
      Assert.True(started, "Start was refused.");
      Assert.True(cleared == false, $"Clear should give up: {cleared}.");
      WaitForTerminal(_session);
      Assert.NotEqual(EnGenResult.None, _session.Status().Result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public void Clear_OnTerminalRun_WithZeroTimeout_Clears()
    {
      // Arrange: A completed run that is terminal but not yet cleared.
      Assert.True(_session.Start(EnRunKind.All, Config(), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);

      // Act: Clear the settled state with no patience.
      var cleared = _session.Clear(TimeSpan.Zero);

      // Assert: Zero timeout only refuses an in-flight run; an already terminal state clears.
      Assert.True(cleared, "Clear was refused.");
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Clear_WithNegativeTimeout_ThrowsArgumentOutOfRangeException()
    {
      // Act/Assert: A negative timeout is rejected before any state is touched.
      Assert.Throws<ArgumentOutOfRangeException>("timeout",
        () => _session.Clear(TimeSpan.FromMilliseconds(-1)));
      Assert.Equal(EnGenResult.None, _session.Status().Result);
    }

    [Fact]
    public void Clear_AfterCanceledRun_ClearsState()
    {
      // Arrange: A canceled run; canceled is terminal but not yet cleared.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);

      // Act: Clear the terminal-but-dirty state.
      var cleared = _session.Clear();

      // Assert: Back to pristine, with no lingering error or world.
      Assert.True(cleared, "Clear was refused.");
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Null(_session.Status().Error);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Clear_AfterValidationErrorRun_ClearsState()
    {
      // Arrange: A validation-failed run; terminal but not yet cleared.
      Assert.True(_session.Start(EnRunKind.All, Config(failGraphValidation: true), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.ValidationError, _session.Status().Result);

      // Act: Clear the terminal-but-dirty state.
      var cleared = _session.Clear();

      // Assert: Back to pristine, with no lingering failure reason or world.
      Assert.True(cleared, "Clear was refused.");
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Empty(_session.Status().ValidationIssues);
      Assert.Null(_session.World());
    }

    [Fact]
    public void Start_AfterClear_Succeeds()
    {
      // Arrange: A paused run with a partial world, then cleared.
      Assert.True(_session.Start(EnRunKind.Step, Config(), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      Assert.True(_session.Clear(), "Clear was refused.");

      // Act: Starting a fresh run after the clear.
      var started = _session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared);

      // Assert: The fresh run completes normally from scratch.
      Assert.True(started, "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
    }
  }

  /// <summary>
  /// Tests <see cref="GenerationStatus.Seed"/>: every status of a run reports the seed of its
  /// configuration, from the claim until <see cref="LevelGenSession.Clear"/>. A resumed run also keeps the elapsed
  /// time of its pause.
  /// </summary>
  public sealed class SeedTests
  {
    /// <summary>World seed the configs of this suite carry.</summary>
    private const long TestSeed = 1234L;

    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    /// <summary>Returns the given config with its world seed replaced.</summary>
    private static CnfLevelGeneration WithSeed(CnfLevelGeneration config, long seed = TestSeed)
    {
      return config with { General = config.General with { Seed = seed } };
    }

    [Fact]
    public void Start_WhenFinished_StatusSeedEqualsConfigSeed()
    {
      // Arrange: Config with a known seed.
      var config = WithSeed(Config(sleep: 0));

      // Act: Run the whole level.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The finished status reports the config seed.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);
    }

    [Fact]
    public void Start_WhileRunning_StatusSeedEqualsConfigSeed()
    {
      // Arrange: Config with a known seed for a run that stays in flight.
      var config = WithSeed(InFlightConfig());

      // Act: Start the run.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");

      // Assert: The Running status reports the seed right after the claim.
      Assert.Equal(EnGenResult.Running, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);

      // Cleanup: Stop the run.
      _session.Cancel();
      WaitForTerminal(_session);
    }

    [Fact]
    public void Resume_AfterPause_KeepsSeed()
    {
      // Arrange: A stepwise run paused after its first step.
      Assert.True(_session.Start(EnRunKind.Step, WithSeed(Config(sleep: 0)), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);

      // Act: Resume until the level is finished.
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      WaitForTerminal(_session);

      // Assert: The resumed run still reports the original seed.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);
    }

    [Fact]
    public void Resume_BeforeWorkerStarts_KeepsPausedElapsed()
    {
      // Arrange: A stepwise run paused after its first step, and a hook that reads the status before the worker starts.
      Assert.True(_session.Start(EnRunKind.Step, WithSeed(Config(sleep: 0)), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      var paused = _session.Status();
      Assert.True(paused.Result == EnGenResult.Paused && paused.Elapsed > TimeSpan.Zero, $"Paused status: {paused}.");
      GenerationStatus? claimed = null;
      _session.AfterClaimTestHook = () => claimed = _session.Status();

      // Act: Resume the run.
      try
      {
        Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      }
      finally
      {
        _session.AfterClaimTestHook = null;
      }
      WaitForTerminal(_session);

      // Assert: The claimed run already reports the paused time instead of zero.
      Assert.True(claimed is not null, "The hook did not run.");
      Assert.True(claimed.Result == EnGenResult.Running, $"Result: {claimed.Result}.");
      Assert.True(claimed.Elapsed == paused.Elapsed, $"Elapsed: {claimed.Elapsed}, expected {paused.Elapsed}.");
    }

    [Fact]
    public void Start_WhenFailing_StatusSeedEqualsConfigSeed()
    {
      // Arrange: Config with a known seed that fails at start.
      var config = WithSeed(Config(failAtStart: true));

      // Act: Start the failing run.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The error status still reports the seed.
      Assert.Equal(EnGenResult.Error, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);
    }

    [Fact]
    public void Start_WhenCanceled_StatusSeedEqualsConfigSeed()
    {
      // Arrange: A run with a known seed that stays in flight.
      Assert.True(_session.Start(EnRunKind.All, WithSeed(InFlightConfig()), DebugThemeCatalog.Shared), "Start was refused.");

      // Act: Cancel the run.
      Assert.True(_session.Cancel(), "Cancel was refused.");
      WaitForTerminal(_session);

      // Assert: The canceled status still reports the seed.
      Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);
    }

    [Fact]
    public void Start_WithValidationFailure_StatusSeedEqualsConfigSeed()
    {
      // Arrange: Config with a known seed whose graph validation fails.
      var config = WithSeed(Config(sleep: 0, failGraphValidation: true));

      // Act: Run the whole level.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The validation-failed status still reports the seed.
      Assert.Equal(EnGenResult.ValidationError, _session.Status().Result);
      Assert.Equal(TestSeed, _session.Status().Seed);
    }

    [Fact]
    public void Clear_ResetsSeedToZero()
    {
      // Arrange: A finished run with a known seed.
      Assert.True(_session.Start(EnRunKind.All, WithSeed(Config(sleep: 0)), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Act: Clear the session.
      Assert.True(_session.Clear(), "Clear was refused.");

      // Assert: The never-ran state carries no seed.
      Assert.Equal(EnGenResult.None, _session.Status().Result);
      Assert.Equal(0L, _session.Status().Seed);
    }

    [Fact]
    public void Start_WithConfigFromPropsWithoutTextSeed_StatusSeedEqualsBakedSeed()
    {
      // Arrange: Config generated from properties without a text seed, so the clock seed is baked in.
      var config = LevelGenConfig.Execute(new PropMain(), DebugThemeCatalog.Shared);

      // Act: Run the whole level.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The status reports exactly the seed baked into the config.
      Assert.Equal(config.General.Seed, _session.Status().Seed);
    }

    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1L)]
    [InlineData(long.MaxValue)]
    public void Start_WithExtremeSeed_StatusSeedEqualsConfigSeed(long seed)
    {
      // Arrange: Config with an extreme seed.
      var config = WithSeed(Config(sleep: 0), seed);

      // Act: Run the whole level.
      Assert.True(_session.Start(EnRunKind.All, config, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);

      // Assert: The status reports the seed unchanged.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.Equal(seed, _session.Status().Seed);
    }

    [Fact]
    public void Start_WhenFailingAfterClaim_PublishesErrorWithConfigSeed()
    {
      // Arrange: A claim-time failure, simulated by a hook that throws inside the claim.
      var failure = new InvalidOperationException("Claim-time failure.");
      _session.AfterClaimTestHook = () => throw failure;

      // Act: Start fails after claiming the run.
      bool started;
      try
      {
        started = _session.Start(EnRunKind.All, WithSeed(Config(sleep: 0)), DebugThemeCatalog.Shared);
      }
      finally
      {
        _session.AfterClaimTestHook = null;
      }

      // Assert: Refused, and the claim ended as an error carrying the exception and the config seed.
      Assert.False(started, "Start should be refused.");
      var status = _session.Status();
      Assert.Equal(EnGenResult.Error, status.Result);
      Assert.Same(failure, status.Error);
      Assert.Equal(TestSeed, status.Seed);

      // Assert: The status is not stuck at Running, so a new run may claim.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
    }
  }

  /// <summary>
  /// Tests a <see cref="LevelGenSession.Resume"/> that fails after claiming the run, inside the claim or at the
  /// start of the worker thread: the session stays paused with its world, and can be resumed again.
  /// </summary>
  public sealed class FailedResumeTests
  {
    /// <summary>Session under test.</summary>
    private readonly LevelGenSession _session = new();

    /// <summary>Pauses a run of the default config after two map steps, so its world has areas.</summary>
    private void PauseInMap()
    {
      Assert.True(_session.Start(EnRunKind.Step, CnfLevelGeneration.Default, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Resume(EnRunKind.Step), "Resume was refused.");
      WaitForTerminal(_session);
      Assert.True(_session.Status().Result == EnGenResult.Paused, $"Result: {_session.Status().Result}.");
    }

    /// <summary>Resumes while a hook throws, and checks that the session refuses.</summary>
    /// <param name="atThreadStart">True to fail at the thread start, false to fail inside the claim.</param>
    /// <param name="failure">Exception to throw.</param>
    /// <param name="beforeFailure">Runs in the hook before it throws.</param>
    private void FailResume(bool atThreadStart, Exception failure, Action? beforeFailure = null)
    {
      Action hook = () =>
      {
        beforeFailure?.Invoke();
        throw failure;
      };
      if (atThreadStart) _session.BeforeThreadStartTestHook = hook;
      else _session.AfterClaimTestHook = hook;
      try
      {
        Assert.False(_session.Resume(EnRunKind.All), "A failed resume should return false.");
      }
      finally
      {
        _session.BeforeThreadStartTestHook = null;
        _session.AfterClaimTestHook = null;
      }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resume_WhenLaunchFails_KeepsPausedStatusAndWorld(bool atThreadStart)
    {
      // Arrange: A paused run.
      PauseInMap();
      var status = _session.Status();
      var world = _session.World();
      Assert.NotNull(world);
      var failure = new InvalidOperationException("Launch failure.");

      // Act: Resume it while the hook throws.
      FailResume(atThreadStart, failure);

      // Assert: Only the reason was added to the status, and the world is the same.
      Assert.True(_session.Status() == status with { Error = failure }, $"Status: {_session.Status()}.");
      DeepAssert.Equal(world, _session.World());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resume_AfterFailedLaunch_FinishesLikeUninterruptedRun(bool atThreadStart)
    {
      // Arrange: An uninterrupted run to compare with, and a paused run whose resume failed twice.
      var full = new LevelGenSession();
      Assert.True(full.Start(EnRunKind.All, CnfLevelGeneration.Default, DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(full);
      PauseInMap();
      FailResume(atThreadStart, new InvalidOperationException("First failure."));
      var second = new InvalidOperationException("Second failure.");
      FailResume(atThreadStart, second);
      Assert.True(_session.Status().Result == EnGenResult.Paused, $"Result: {_session.Status().Result}.");
      Assert.Same(second, _session.Status().Error);

      // Act: Resume without a failure, reading the status before the worker starts.
      GenerationStatus? claimed = null;
      _session.AfterClaimTestHook = () => claimed = _session.Status();
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      _session.AfterClaimTestHook = null;
      WaitForTerminal(_session);

      // Assert: The old reason is gone from the claim on, and the level is the same.
      Assert.True(claimed is { Result: EnGenResult.Running, Error: null }, $"Claimed status: {claimed}.");
      Assert.True(_session.Status() is { Result: EnGenResult.Finished, Error: null }, $"Status: {_session.Status()}.");
      MapCompare.EqualIgnoringOrderAndRevisions(full.World()!.Map, _session.World()!.Map);
    }

    [Fact]
    public void Resume_AfterPauseDuringFailedLaunch_DoesNotPauseAgain()
    {
      // Arrange: A pause accepted between the claim and the failure.
      PauseInMap();
      var accepted = false;
      FailResume(atThreadStart: true, new InvalidOperationException("Launch failure."), () => accepted = _session.Pause());
      Assert.True(accepted, "Pause was refused.");
      Assert.True(_session.Status().Result == EnGenResult.Paused, $"Result: {_session.Status().Result}.");

      // Act: Resume again, this time without a failure.
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      WaitForTerminal(_session);

      // Assert: That request ended with the failed launch.
      Assert.True(_session.Status().Result == EnGenResult.Finished, $"Result: {_session.Status().Result}.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Clear_AfterFailedResume_ResetsSession(bool atThreadStart)
    {
      // Arrange: A paused run whose resume failed.
      PauseInMap();
      FailResume(atThreadStart, new InvalidOperationException("Launch failure."));

      // Act/Assert: Cleared like any paused session, including the reason.
      Assert.True(_session.Clear(TimeSpan.Zero), "Clear was refused.");
      Assert.True(_session.Status() == GenerationStatus.Default, $"Status: {_session.Status()}.");
      Assert.True(_session.World() is null, "The world was kept.");
    }

    [Fact]
    public void Start_WhenThreadStartFails_PublishesError()
    {
      // Arrange: A hook that fails the thread start.
      var failure = new InvalidOperationException("Launch failure.");
      _session.BeforeThreadStartTestHook = () => throw failure;

      // Act: Start a run while the hook throws.
      var started = _session.Start(EnRunKind.All, CnfLevelGeneration.Default, DebugThemeCatalog.Shared);
      _session.BeforeThreadStartTestHook = null;

      // Assert: A run from scratch has nothing to keep.
      Assert.False(started, "Start should be refused.");
      Assert.True(_session.Status().Result == EnGenResult.Error, $"Result: {_session.Status().Result}.");
      Assert.Same(failure, _session.Status().Error);
      Assert.True(_session.World() is null, "A failed start has no world.");
    }
  }

  /// <summary>
  /// Tests that <see cref="LevelGenSession.World()"/> hands out defensive copies:
  /// consumers can never affect the generator or later reads by mutating the returned world.
  /// </summary>
  public sealed class WorldIsolationTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public void World_AfterFinished_ReturnsFreshCopyEachCall()
    {
      // Arrange: A completed run with a visible world containing a built graph.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);

      // Act: Read the world twice.
      var first = _session.World();
      var second = _session.World();

      // Assert: Each call hands out its own instance carrying the same generated data.
      Assert.NotNull(first);
      Assert.NotNull(second);
      Assert.NotSame(first, second);
      Assert.NotSame(first!.Graph, second!.Graph);
      Assert.NotSame(first.Stats, second.Stats);
      Assert.NotSame(first.Graph.Nodes, second.Graph.Nodes);
      Assert.NotSame(first.Graph.Edges, second.Graph.Edges);
      Assert.Equal(first.Phase, second.Phase);
      Assert.Equal(first.Stats.Steps, second.Stats.Steps);
      Assert.Equal(first.Graph.Nodes.Count, second.Graph.Nodes.Count);
      Assert.Equal(first.Graph.Edges.Count, second.Graph.Edges.Count);
    }

    [Fact]
    public void World_MutatingReturnedWorld_DoesNotAffectSubsequentCalls()
    {
      // Arrange: A completed run with a visible world containing a built graph.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);

      // Act: Mutate every mutable surface of the handed-out world the way a misbehaving
      // consumer would: top-level sections and the nested node/edge containers.
      var world = _session.World();
      Assert.NotNull(world);
      foreach (var node in world!.Graph.Nodes)
        node.Pois.Clear();
      foreach (var edge in world.Graph.Edges)
        edge.Conditions.Clear();
      world.Graph.Nodes.Clear();
      world.Graph.Edges.Clear();
      world.Graph = new();
      world.Stats.Steps = 999;
      world.Stats = new();
      world.Phase = EnPhase.Prepass;

      // Assert: The next call still reports the consistent generated world.
      var next = _session.World();
      Assert.NotNull(next);
      Assert.Equal(EnPhase.Completed, next!.Phase);
      Assert.Equal(10L, next.Stats.Steps);
      Assert.NotEmpty(next.Graph.Nodes);
      Assert.Contains(next.Graph.Nodes, node => node.Pois.Count > 0);
    }

    [Fact]
    public void World_PausedWorldMutatedBeforeResume_DoesNotCorruptGeneration()
    {
      // Arrange: A stepwise run paused after its first segment: the graph is built and one
      // map step completed, so both the graph and the step counter carry real data.
      Assert.True(_session.Start(EnRunKind.Step, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      // Act: Mutate the handed-out world the way a misbehaving consumer would.
      var world = _session.World();
      Assert.NotNull(world);
      world!.Stats.Steps = 999;
      world.Graph.Nodes.Clear();
      world.Phase = EnPhase.Prepass;

      // Act: Continue generation from the paused state.
      Assert.True(_session.Resume(EnRunKind.All), "Resume was refused.");
      WaitForTerminal(_session);

      // Assert: The resumed run completes against its own untouched data, not the mutated
      // copy: full step budget, intact graph, correct final phase.
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      var finalWorld = _session.World();
      Assert.NotNull(finalWorld);
      Assert.Equal(10L, finalWorld!.Stats.Steps);
      Assert.NotEmpty(finalWorld.Graph.Nodes);
      Assert.Equal(EnPhase.Completed, finalWorld.Phase);
    }
  }

  /// <summary>Tests command races through the test seams: Clear/Start, Cancel/Pause during claim windows and World sampling.</summary>
  public sealed class RaceTests
  {
    /// <summary>Session under test, fresh for every test.</summary>
    private readonly LevelGenSession _session = new();

    [Fact]
    public async Task Clear_And_Start_WhenRaced_NeverLeaveInconsistentState()
    {
      // Repeat a synchronized Clear/Start race so both orderings (clear first, start first)
      // are exercised; each iteration settles back to pristine state before the next one.
      for (var iteration = 0; iteration < 10; iteration++)
      {
        // Arrange: Pristine state guaranteed by the previous iteration's settle.
        using var barrier = new Barrier(2);
        var started = false;
        var cleared = false;

        // Act: Race a fresh run against a clear with a zero wait budget.
        var startTask = Task.Run(() =>
        {
          barrier.SignalAndWait();
          started = _session.Start(EnRunKind.All, Config(sleep: 100), DebugThemeCatalog.Shared);
        });
        var clearTask = Task.Run(() =>
        {
          barrier.SignalAndWait();
          cleared = _session.Clear(TimeSpan.Zero);
        });
        await Task.WhenAll(startTask, clearTask);

        // Assert: Start is never refused: every iteration begins from a non-running state.
        Assert.True(started, "Start was refused.");

        // Act: Let whatever run won the race reach its terminal state.
        WaitForTerminal(_session);
        var result = _session.Status().Result;

        // Assert: Any stable state must expose its world - a state that reports Finished or
        // Paused with a null world means Clear wiped the run's generator mid-flight.
        if (result is EnGenResult.Finished or EnGenResult.Paused)
          Assert.NotNull(_session.World());

        // Assert: The winning run's state is coherent with what the clear could have done.
        Assert.True(result is EnGenResult.Finished or EnGenResult.Paused,
          $"Unexpected terminal state {result} after clear={cleared}, start={started}.");

        // Act: Settle back to pristine for the next iteration.
        var settled = _session.Clear();

        // Assert: Once the run reached a terminal state, clearing always succeeds.
        Assert.True(settled, "Clear of a terminal run was refused.");
        Assert.Equal(EnGenResult.None, _session.Status().Result);
        Assert.Null(_session.World());
      }

      // Assert: After the storm, a full run still starts and completes normally.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public async Task Clear_ConcurrentWithStartOfNewRun_NeverWipesTheNewRun()
    {
      // Arrange: A long-running first run; Clear runs in the background, so it pauses run 1
      // and then races its reset against the fresh Start below while run 1 stops.
      Assert.True(_session.Start(EnRunKind.All, InFlightConfig(), DebugThemeCatalog.Shared), "Start was refused.");
      var clearTask = Task.Run(() => _session.Clear());

      // Act: Wait for the pause to stop run 1, then claim the next run while Clear is
      // between observing the terminal state and publishing the reset.
      WaitForTerminal(_session);
      var startedNew = _session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared);

      // Act: Let the background clear reach its decision; it may reset or refuse, both are valid.
      await clearTask.WaitAsync(TerminalTimeout);

      // Act: Run 2 (or the run started after a successful clear) completes on its own.
      WaitForTerminal(_session);
      var result = _session.Status().Result;

      // Assert: The fresh start was never refused: the state was non-running when claimed.
      Assert.True(startedNew, "Start was refused.");

      // Assert: Whichever side won the race, the surviving run reports a stable state with a
      // visible world. A Clear that waited out run 2 and then wiped it would end in None with
      // a null world instead.
      Assert.Equal(EnGenResult.Finished, result);
      Assert.NotNull(_session.World());
    }

    [Fact]
    public async Task Cancel_DuringClaimWindowOfNextRun_CancelsTheNewRun()
    {
      // Arrange: A paused run, so the previous run's cancellation source is still installed when
      // the next run claims the state.
      Assert.True(_session.Start(EnRunKind.Step, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      using var cancelReachedCall = new ManualResetEventSlim(false);
      var startReturned = false;
      var cancelReturned = false;
      Exception? cancelFailure = null;

      try
      {
        // Act: Hold the claim window open until the racer reaches its Cancel call, then give it
        // time to execute Cancel inside that window.
        _session.AfterClaimTestHook = () =>
        {
          cancelReachedCall.Wait(TimeSpan.FromSeconds(5));
          Thread.Sleep(20);
        };
        var cancelTask = Task.Run(() =>
        {
          // Wait until the claim of the new run makes the store report Running.
          var deadline = Stopwatch.StartNew();
          while (_session.Status().Result != EnGenResult.Running && deadline.Elapsed < TimeSpan.FromSeconds(5))
            Thread.Sleep(1);
          cancelReachedCall.Set();
          try { cancelReturned = _session.Cancel(); }
          catch (Exception exception) { cancelFailure = exception; }
        });
        var startTask = Task.Run(() => startReturned = _session.Start(EnRunKind.All, Config(sleep: 2000), DebugThemeCatalog.Shared));

        // Act: Let both commands and the run they targeted settle.
        await Task.WhenAll(startTask, cancelTask);
        WaitForTerminal(_session);

        // Assert: Both calls reported success, and no command threw.
        Assert.Null(cancelFailure);
        Assert.True(startReturned, "Start was refused.");
        Assert.True(cancelReturned, "Cancel was refused.");

        // Assert: The cancellation reached the run that held the claim when Cancel ran. Canceling
        // the previous run's retired source instead would leave this run untouched, so it would
        // run its full budget and report Finished.
        Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
        Assert.Null(_session.World());
      }
      finally
      {
        _session.AfterClaimTestHook = null;

        // Cleanup: Never leave a running state behind, whatever the outcome above was.
        if (_session.Status().Result == EnGenResult.Running)
        {
          _session.Cancel();
          WaitForTerminal(_session);
        }
      }
    }

    [Fact]
    public async Task Cancel_DuringResumeClaimWindow_CancelsTheResumedRun()
    {
      // Arrange: A paused stepwise run with most of its test builder sleep still to come, so the
      // resumed segment is long enough to observe and the paused run's source is still installed.
      Assert.True(_session.Start(EnRunKind.Step, Config(sleep: 2000), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      using var cancelReachedCall = new ManualResetEventSlim(false);
      var resumeReturned = false;
      var cancelReturned = false;
      Exception? cancelFailure = null;

      try
      {
        // Act: Hold the claim window open until the racer reaches its Cancel call, then give it
        // time to execute Cancel inside that window.
        _session.AfterClaimTestHook = () =>
        {
          cancelReachedCall.Wait(TimeSpan.FromSeconds(5));
          Thread.Sleep(20);
        };
        var cancelTask = Task.Run(() =>
        {
          // Wait until the claim of the resumed run makes the store report Running.
          var deadline = Stopwatch.StartNew();
          while (_session.Status().Result != EnGenResult.Running && deadline.Elapsed < TimeSpan.FromSeconds(5))
            Thread.Sleep(1);
          cancelReachedCall.Set();
          try { cancelReturned = _session.Cancel(); }
          catch (Exception exception) { cancelFailure = exception; }
        });
        var resumeTask = Task.Run(() => resumeReturned = _session.Resume(EnRunKind.All));

        // Act: Let both commands and the run they targeted settle.
        await Task.WhenAll(resumeTask, cancelTask);
        WaitForTerminal(_session);

        // Assert: Both calls reported success, and no command threw.
        Assert.Null(cancelFailure);
        Assert.True(resumeReturned, "Resume was refused.");
        Assert.True(cancelReturned, "Cancel was refused.");

        // Assert: The cancellation reached the resumed run. Canceling the paused run's retired
        // source instead would leave the resumed segment untouched, so it would report Finished.
        Assert.Equal(EnGenResult.Cancelled, _session.Status().Result);
        Assert.Null(_session.World());
      }
      finally
      {
        _session.AfterClaimTestHook = null;

        // Cleanup: Never leave a running state behind, whatever the outcome above was.
        if (_session.Status().Result == EnGenResult.Running)
        {
          _session.Cancel();
          WaitForTerminal(_session);
        }
      }
    }

    [Fact]
    public async Task Pause_DuringClaimWindowOfNextRun_PausesTheNewRun()
    {
      // Arrange: A paused run, so the previous run's generator is still installed when the next
      // run claims the state.
      Assert.True(_session.Start(EnRunKind.Step, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Paused, _session.Status().Result);

      using var pauseReachedCall = new ManualResetEventSlim(false);
      var startReturned = false;
      var pauseReturned = false;
      Exception? pauseFailure = null;

      try
      {
        // Act: Hold the claim window open until the racer reaches its Pause call, then give it
        // time to execute Pause inside that window.
        _session.AfterClaimTestHook = () =>
        {
          pauseReachedCall.Wait(TimeSpan.FromSeconds(5));
          Thread.Sleep(20);
        };
        var pauseTask = Task.Run(() =>
        {
          // Wait until the claim of the new run makes the store report Running.
          var deadline = Stopwatch.StartNew();
          while (_session.Status().Result != EnGenResult.Running && deadline.Elapsed < TimeSpan.FromSeconds(5))
            Thread.Sleep(1);
          pauseReachedCall.Set();
          try { pauseReturned = _session.Pause(); }
          catch (Exception exception) { pauseFailure = exception; }
        });
        var startTask = Task.Run(() => startReturned = _session.Start(EnRunKind.All, Config(sleep: 2000), DebugThemeCatalog.Shared));

        // Act: Let both commands and the run they targeted settle.
        await Task.WhenAll(startTask, pauseTask);
        WaitForTerminal(_session);

        // Assert: Both calls reported success, and no command threw.
        Assert.Null(pauseFailure);
        Assert.True(startReturned, "Start was refused.");
        Assert.True(pauseReturned, "Pause was refused.");

        // Assert: The accepted request stopped the new run. Acknowledging the previous run's dead
        // generator instead would leave this run untouched, so it would report Finished.
        Assert.Equal(EnGenResult.Paused, _session.Status().Result);
        Assert.True(_session.World()!.Stats.Steps < 10,
          $"Expected a partially stepped run, got {_session.World()!.Stats.Steps} steps.");
      }
      finally
      {
        _session.AfterClaimTestHook = null;

        // Cleanup: Never leave a running state behind, whatever the outcome above was.
        if (_session.Status().Result == EnGenResult.Running)
        {
          _session.Cancel();
          WaitForTerminal(_session);
        }
      }
    }

    [Fact]
    public void Clear_ConcurrentWithSelfTerminatingRun_NeverPausesTheNextRun()
    {
      // Arrange: A run long enough that Clear observes it as Running and enters its pause path
      // (60 ms per step: still in flight when Clear checks, yet canceled from the hook fast).
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 600), DebugThemeCatalog.Shared), "Start was refused.");
      Assert.Equal(EnGenResult.Running, _session.Status().Result);

      var cleared = false;
      var nextRunStarted = false;

      try
      {
        // Act: Inside Clear's window between capturing the claim and requesting the pause, the
        // observed run terminates by itself and the next run claims the state - so Clear no
        // longer owns the run it is about to pause.
        _session.BeforeClearPauseTestHook = () =>
        {
          Assert.True(_session.Cancel(), "Cancel was refused.");
          WaitForTerminal(_session);
          nextRunStarted = _session.Start(EnRunKind.All, Config(sleep: 400), DebugThemeCatalog.Shared);
        };

        cleared = _session.Clear(TimeSpan.FromSeconds(10));

        // Act: Let the run that claimed during Clear settle.
        WaitForTerminal(_session);

        // Assert: Clear refused because a newer run claimed the state it captured.
        Assert.True(nextRunStarted, "Start was refused.");
        Assert.False(cleared, "Clear should be refused.");

        // Assert: The newer run was never disturbed by the refused Clear: it ran its full step
        // budget instead of stopping at a pause nobody requested for it.
        Assert.Equal(EnGenResult.Finished, _session.Status().Result);
        Assert.Equal(10L, _session.World()!.Stats.Steps);
      }
      finally
      {
        _session.BeforeClearPauseTestHook = null;

        // Cleanup: Never leave a running state behind, whatever the outcome above was.
        if (_session.Status().Result == EnGenResult.Running)
        {
          _session.Cancel();
          WaitForTerminal(_session);
        }
      }
    }

    [Fact]
    public void World_WhenNextRunClaimsDuringCall_ReturnsTheObservedRunsWorld()
    {
      // Arrange: A finished run whose world holds every completed step.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);

      try
      {
        // Act: Claim and install the next run between World()'s state sample and its return.
        // The next run sleeps long enough (100 ms per step) that its own world still shows zero
        // steps while the call is in flight, so the two worlds are distinguishable.
        _session.WorldSampleTestHook = () =>
          Assert.True(_session.Start(EnRunKind.All, Config(sleep: 1000), DebugThemeCatalog.Shared), "Start was refused.");

        var world = _session.World();

        // Assert: The returned world belongs to the run whose status the call observed (finished,
        // all steps), never to the run that claimed while the call was in flight (no steps yet).
        Assert.NotNull(world);
        Assert.Equal(10L, world!.Stats.Steps);
      }
      finally
      {
        _session.WorldSampleTestHook = null;

        // Cleanup: Stop the long-running claim the hook started so the session is never left running.
        if (_session.Status().Result == EnGenResult.Running)
        {
          _session.Cancel();
          WaitForTerminal(_session);
        }
      }
    }

    [Fact]
    public async Task ExternalTokenCancel_RacingDisposalOfItsRunSource_NeverThrows()
    {
      // Repeat so both orderings (external cancel first, disposal first) are exercised: the run's
      // linked cancellation source is disposed by the next claim or by Clear, racing the caller
      // who cancels through its own token.
      for (var iteration = 0; iteration < 30; iteration++)
      {
        // Arrange: A finished run whose source is linked to a caller-owned token.
        using var cancellationTokenSource = new CancellationTokenSource();
        Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared, cancellationTokenSource.Token), "Start was refused.");
        WaitForTerminal(_session);

        using var barrier = new Barrier(2);
        Exception? cancelFailure = null;
        var nextRunStarted = false;
        var cleared = false;

        // Act: Race the external cancel against whatever disposes that run's linked source.
        var cancelTask = Task.Run(() =>
        {
          try
          {
            barrier.SignalAndWait();
            cancellationTokenSource.Cancel();
          }
          catch (Exception exception)
          {
            cancelFailure = exception;
          }
        });
        var disposalTask = Task.Run(() =>
        {
          barrier.SignalAndWait();
          if (iteration % 2 == 0)
          {
            nextRunStarted = _session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared);
          }
          else
          {
            cleared = _session.Clear();
          }
        });
        await Task.WhenAll(cancelTask, disposalTask);

        // Assert: The caller's Cancel never observes the disposal of the linked source.
        Assert.Null(cancelFailure);

        // Assert: The disposal side of the race went through: the state was terminal beforehand,
        // so both a fresh claim and a reset must always be accepted.
        if (iteration % 2 == 0) Assert.True(nextRunStarted, "Start was refused.");
        else Assert.True(cleared, "Clear was refused.");

        // Act: Settle back to pristine for the next iteration.
        WaitForTerminal(_session);
        if (_session.Status().Result != EnGenResult.None)
          Assert.True(_session.Clear(), "Clear was refused.");
      }

      // Assert: After the storm, a full run still starts and completes normally.
      Assert.True(_session.Start(EnRunKind.All, Config(sleep: 0), DebugThemeCatalog.Shared), "Start was refused.");
      WaitForTerminal(_session);
      Assert.Equal(EnGenResult.Finished, _session.Status().Result);
      Assert.NotNull(_session.World());
    }
  }
}
