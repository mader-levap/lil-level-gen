using System.Diagnostics;
using System.Globalization;
using System.Runtime;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.SeedSweep.Runner;

/// <summary>
/// Generates levels through the public API, the way a consumer would, and analyzes them.
/// </summary>
/// <remarks>
/// Each run resolves props to a config, then runs a session through the whole pipeline, so a
/// successful run ends <see cref="EnGenResult.Finished"/>. With an end phase
/// (<see cref="SweepOptions.EndAtPhase"/>) the run stops after that phase and a successful run ends
/// <see cref="EnGenResult.Paused"/> instead (see <see cref="ExpectedResult"/>). With a step-by-step run kind
/// (<see cref="SweepOptions.RunKind"/>) the session is resumed after every pause until the run ends.
/// </remarks>
internal static class SweepRunner
{
  /// <summary>Poll interval of the session status loop once the spin phase is over, in milliseconds.</summary>
  private const int PollIntervalMs = 1;
  /// <summary>Bytes per kilobyte of <see cref="RunRecord.AllocatedKb"/>.</summary>
  private const double BytesPerKb = 1024;
  /// <summary>
  /// How long after a start or resume the status loop spins and yields instead of sleeping. Short executions, such as
  /// runs that stop after the graph, end within it and are picked up at once; a sleep would take longer than they do.
  /// A run with a map usually takes longer, so its wall time includes a sleep: 1-2 ms with the timer the harness sets
  /// (see <see cref="TimerResolution"/>), up to about 15 ms on Windows without it.
  /// </summary>
  internal static readonly TimeSpan SpinPhase = TimeSpan.FromMilliseconds(2);
  /// <summary>
  /// How long to wait for a run canceled after its timeout to stop. A running map step is never interrupted, so
  /// stopping can take a moment.
  /// </summary>
  internal static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(10);
  /// <summary>Text seed prefix of warm-up runs; differs from <see cref="SweepOptions.DefaultSeedPrefix"/>.</summary>
  public const string WarmupSeedPrefix = "warmup";

  /// <summary>Theme catalog of runs that name none; a catalog never changes, so runs on all threads share it.</summary>
  private static readonly ThmCatalog DebugCatalog = DebugThemeCatalog.Create();

  /// <summary><see cref="RunRecord.Status"/> of a run canceled for exceeding its timeout.</summary>
  private const string TimeoutStatus = "Timeout";
  /// <summary><see cref="RunRecord.Status"/> of a run that threw before its session reported a result.</summary>
  private const string ExceptionStatus = "Exception";

  /// <summary>Runs started on the current harness thread so far (warm-up included); see <see cref="RunRecord.ThreadRunOrdinal"/>.</summary>
  [ThreadStatic] private static int _threadRunCount;

  /// <summary>
  /// Runs all runs of a sweep in parallel, after <see cref="SweepOptions.WarmupRuns"/> untimed
  /// warm-up runs (see <see cref="WarmUp"/>).
  /// </summary>
  /// <param name="options">Sweep options.</param>
  /// <param name="progress">
  /// Called with the number of finished runs after each measured run; may be null. Called on the worker threads, so
  /// calls may overlap and arrive out of order.
  /// </param>
  /// <param name="catalog">Theme catalog to generate from; <see langword="null"/> for the debug catalog.</param>
  /// <param name="cancellationToken">Stops scheduling new runs.</param>
  /// <returns>Measured records sorted by run index, plus the warm-up records.</returns>
  /// <exception cref="OperationCanceledException">Canceled.</exception>
  public static SweepResult RunAll(
    SweepOptions options, Action<int>? progress = null, ThmCatalog? catalog = null, CancellationToken cancellationToken = default)
  {
    if (options is null) throw new ArgumentNullException(nameof(options));

    var warmup = WarmUp(options.WarmupRuns, options.EffectiveParallelism, options.Timeout, options.EndAtPhase, options.RunKind, catalog,
      options.StartBuilder, cancellationToken);
    var records = new RunRecord[options.Runs];
    var finished = 0;
    var parallel = new ParallelOptions
    {
      MaxDegreeOfParallelism = options.EffectiveParallelism,
      CancellationToken = cancellationToken,
    };

    Parallel.For(0, options.Runs, parallel, i =>
    {
      var spec = RunSpec.ForIndex(options.StartIndex + i, options);
      records[i] = Run(spec, ShouldCheckDeterminism(spec.Index, options), options.Timeout, options.EndAtPhase, options.RunKind, catalog,
        options.StartBuilder);
      progress?.Invoke(Interlocked.Increment(ref finished));
    });

    return new SweepResult(records, warmup);
  }

  /// <summary>
  /// Generates <paramref name="runs"/> untimed levels in parallel, so the JIT compiles the
  /// generator's code paths, and the worker threads start, before anything is measured.
  /// </summary>
  /// <remarks>
  /// The levels don't depend on the sweep's difficulty, themes or seed prefix: run <c>i</c> uses difficulty
  /// <c>i % 21</c>, many themes on for odd difficulty cycles and text seed <c>"warmup-i"</c>, covering both graph
  /// builders across all difficulties. They differ from the sweep's levels unless its prefix is
  /// <see cref="WarmupSeedPrefix"/> too. Use the sweep's degree of parallelism so the same worker threads get warmed up.
  /// </remarks>
  /// <param name="runs">Number of warm-up runs; 0 does nothing.</param>
  /// <param name="parallelism">Degree of parallelism; at least 1.</param>
  /// <param name="timeout">Per-run timeout.</param>
  /// <param name="endAtPhase">
  /// Phase after which each run stops, as in the sweep, so the same code gets compiled; <see langword="null"/> for the
  /// whole pipeline.
  /// </param>
  /// <param name="runKind">Run kind of each run, as in the sweep, so the same code gets compiled.</param>
  /// <param name="catalog">Theme catalog to generate from; <see langword="null"/> for the debug catalog.</param>
  /// <param name="startBuilder">Name of the map builder to start with; <see langword="null"/> for the one of the generated config.</param>
  /// <param name="cancellationToken">Stops scheduling new runs.</param>
  /// <returns>Records of the warm-up runs sorted by index; the report counts them and lists their errors.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="runs"/> is negative or <paramref name="parallelism"/> is below 1.</exception>
  /// <exception cref="OperationCanceledException">Canceled.</exception>
  public static IReadOnlyList<RunRecord> WarmUp(
    int runs, int parallelism, TimeSpan timeout, EnPhase? endAtPhase = null, EnRunKind runKind = EnRunKind.All,
    ThmCatalog? catalog = null, string? startBuilder = null, CancellationToken cancellationToken = default)
  {
    if (runs < 0) throw new ArgumentOutOfRangeException(nameof(runs), runs, "Warm-up run count must not be negative.");
    if (parallelism < 1) throw new ArgumentOutOfRangeException(nameof(parallelism), parallelism, "Parallelism must be at least 1.");

    var span = PropMain.MaxDifficulty + 1;
    var records = new RunRecord[runs];
    var parallel = new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = cancellationToken };
    Parallel.For(0, runs, parallel, i =>
    {
      var spec = new RunSpec(i, i % span, i / span % 2 == 1, $"{WarmupSeedPrefix}-{i}");
      records[i] = Run(spec, checkDeterminism: false, timeout, endAtPhase, runKind, catalog, startBuilder);
    });

    return records;
  }

  /// <summary>
  /// Generates and analyzes one run. Never throws for generation problems: they become errors
  /// of the returned record.
  /// </summary>
  /// <param name="spec">Run props.</param>
  /// <param name="checkDeterminism">Generate a second time and compare the serialized worlds.</param>
  /// <param name="timeout">Per-generation timeout.</param>
  /// <param name="endAtPhase">Phase after which generation stops; <see langword="null"/> for the whole pipeline.</param>
  /// <param name="runKind">How the session is driven (see <see cref="Generate"/>).</param>
  /// <param name="catalog">Theme catalog to generate from; <see langword="null"/> for the debug catalog.</param>
  /// <param name="startBuilder">Name of the map builder to start with; <see langword="null"/> for the one of the generated config.</param>
  /// <returns>Filled record.</returns>
  public static RunRecord Run(
    RunSpec spec, bool checkDeterminism, TimeSpan timeout, EnPhase? endAtPhase = null, EnRunKind runKind = EnRunKind.All, ThmCatalog? catalog = null,
    string? startBuilder = null)
  {
    return RunDetailed(spec, checkDeterminism, timeout, endAtPhase, runKind, catalog: catalog, startBuilder: startBuilder).Record;
  }

  /// <summary>
  /// Like <see cref="Run"/>, also returning the config and world (for dumps).
  /// </summary>
  /// <param name="spec">Run props.</param>
  /// <param name="checkDeterminism">
  /// Generate a second time and compare the serialized worlds. The rerun is always an <see cref="EnRunKind.All"/> run,
  /// so for a step-by-step run it also checks that stepping builds the same world.
  /// </param>
  /// <param name="timeout">Per-generation timeout.</param>
  /// <param name="endAtPhase">Phase after which generation stops; <see langword="null"/> for the whole pipeline.</param>
  /// <param name="runKind">How the session is driven (see <see cref="Generate"/>).</param>
  /// <param name="adjustConfig">Changes the resolved config before the run, e.g. to force a failure in a test; may be null.</param>
  /// <param name="catalog">Theme catalog to generate from; <see langword="null"/> for the debug catalog.</param>
  /// <param name="startBuilder">Name of the map builder to start with; <see langword="null"/> for the one of the generated config.</param>
  /// <returns>
  /// Record; the config, null when resolving it failed; the world, null when the session has none (error, timeout). A
  /// run rejected by validation returns its world too, not analyzed; <see cref="RunRecord.Generated"/> tells success.
  /// </returns>
  public static (RunRecord Record, CnfLevelGeneration? Config, LilWorld? World) RunDetailed(
    RunSpec spec, bool checkDeterminism, TimeSpan timeout, EnPhase? endAtPhase = null, EnRunKind runKind = EnRunKind.All,
    Func<CnfLevelGeneration, CnfLevelGeneration>? adjustConfig = null, ThmCatalog? catalog = null, string? startBuilder = null)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));

    CnfLevelGeneration? config = null;
    LilWorld? world = null;
    var record = new RunRecord
    {
      Index = spec.Index,
      Difficulty = spec.Difficulty,
      ManyThemes = spec.ManyThemes,
      Seed = spec.TextSeed,
      ThreadRunOrdinal = ++_threadRunCount,
    };

    try
    {
      config = LevelGenConfig.Execute(spec.ToProps(), catalog ?? DebugCatalog);
      if (startBuilder is not null) config = config with { Map = config.Map with { Start = config.Map.Start with { Builder = startBuilder } } };
      if (adjustConfig is not null) config = adjustConfig(config);
      RunAnalyzer.FillConfig(record, config);

      // Evidence for slow-run comments: JIT and GC activity within the timed window.
      var jitBefore = JitInfo.GetCompiledMethodCount();
      var gcBefore = GcCounts();
      var stopwatch = Stopwatch.StartNew();
      var outcome = Generate(config, timeout, endAtPhase, runKind, catalog);
      record.WallMs = stopwatch.Elapsed.TotalMilliseconds;
      record.JitMethods = JitInfo.GetCompiledMethodCount() - jitBefore;
      record.GcGeneration = HighestCollectedGeneration(gcBefore, GcCounts());
      record.AllocatedKb = outcome.AllocatedBytes / BytesPerKb;
      record.GenerationMs = outcome.Status.Elapsed.TotalMilliseconds;
      record.Executions = outcome.Executions;
      record.Status = outcome.TimedOut ? TimeoutStatus : outcome.Status.Result.ToString();
      world = outcome.World;
      if (outcome.Status.Result != ExpectedResult(endAtPhase) || world is null)
      {
        var reason = outcome.TimedOut ? $"canceled after {Seconds(timeout)} s" : StatusMessage(outcome.Status);
        record.Error($"status {record.Status}: {reason}");
        CheckStopped(record, outcome);
        return (record, config, world);
      }

      record.MarkGenerated();
      RunAnalyzer.Analyze(record, config, world);
      if (checkDeterminism) CheckDeterminism(record, config, world, timeout, endAtPhase, runKind, catalog);
    }
    catch (Exception exception)
    {
      // Harness boundary: any library exception is a finding of this run, not a harness crash.
      if (record.Status.Length == 0) record.Status = ExceptionStatus;
      record.Error($"exception {exception.GetType().Name}: {exception.Message}");
    }

    return (record, config, world);
  }

  /// <summary>
  /// Runs a session for <paramref name="config"/> through the whole pipeline, or up to the end of
  /// <paramref name="endAtPhase"/>.
  /// </summary>
  /// <remarks>
  /// <see cref="EnRunKind.All"/> starts the session once. <see cref="EnRunKind.Area"/> and <see cref="EnRunKind.Step"/>
  /// start it with that kind, then read the world at every pause (as the editor app does, so its copy cost is
  /// measured) and resume with the same kind until the run finishes, fails, or passes <paramref name="endAtPhase"/>
  /// (see <see cref="ReachedEnd"/>). The timeout covers all executions together. After it the session is canceled, and
  /// the method returns once it has stopped (or <see cref="StopTimeout"/> is over), so that it doesn't run beside, and
  /// distort, the next measurement.
  /// </remarks>
  /// <param name="config">Resolved config.</param>
  /// <param name="timeout">Cancel the session after this long.</param>
  /// <param name="endAtPhase">
  /// Phase after which the run stops (set as <see cref="CnfDebug.EndAtPhase"/>, other debug settings
  /// kept); <see langword="null"/> for the whole pipeline.
  /// </param>
  /// <param name="runKind">Run kind of the start and of every resume.</param>
  /// <param name="catalog">Theme catalog to generate from; <see langword="null"/> for the debug catalog.</param>
  /// <returns>Final status, world and measurements; see <see cref="GenerationOutcome"/> for a timeout.</returns>
  /// <exception cref="InvalidOperationException">The session refused to start.</exception>
  public static GenerationOutcome Generate(
    CnfLevelGeneration config, TimeSpan timeout, EnPhase? endAtPhase = null, EnRunKind runKind = EnRunKind.All, ThmCatalog? catalog = null)
  {
    if (config is null) throw new ArgumentNullException(nameof(config));

    if (endAtPhase is not null) config = config with { Debug = (config.Debug ?? new CnfDebug()) with { EndAtPhase = endAtPhase } };
    var session = new LevelGenSession();
    var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
    if (!session.Start(runKind, config, catalog ?? DebugCatalog)) throw new InvalidOperationException("Level generation session refused to start.");

    var executions = 1;
    var stopwatch = Stopwatch.StartNew();
    // Spin phase restarts with every execution, so each short step is picked up without sleeping.
    var execution = Stopwatch.StartNew();
    var spinner = new SpinWait();
    while (true)
    {
      var status = session.Status();
      if (status.Result is not (EnGenResult.Running or EnGenResult.None))
      {
        // Sampled before World(), so the consumer-side copy of the final world is not counted.
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        var world = session.World();
        if (runKind == EnRunKind.All || status.Result != EnGenResult.Paused || world is null || ReachedEnd(world.Phase, endAtPhase))
          return new GenerationOutcome(status, world, false, allocated, executions);

        if (!session.Resume(runKind))
          return new GenerationOutcome(RefusedResume(session.Status()), null, false, allocated, executions);

        executions++;
        execution.Restart();
        spinner = new SpinWait();
        continue;
      }

      if (stopwatch.Elapsed > timeout)
      {
        session.Cancel();
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        WaitForStop(session, StopTimeout);
        return new GenerationOutcome(session.Status(), null, true, allocated, executions);
      }

      // Spin/yield first (never Sleep(1)), so a fast run is picked up right after it finishes;
      // sleep afterwards, so slow runs and timeouts do not keep a core busy.
      if (ShouldSpin(execution.Elapsed)) spinner.SpinOnce(sleep1Threshold: -1);
      else Thread.Sleep(PollIntervalMs);
    }
  }

  /// <summary>Waits until a session has no run in flight. Requests nothing: cancel the run first.</summary>
  /// <remarks>
  /// Not <see cref="LevelGenSession.Clear"/>: that requests a pause, which overrides the cancellation and is only seen
  /// between steps, so the run could stop later.
  /// </remarks>
  /// <param name="session">Session to wait for.</param>
  /// <param name="timeout">Longest time to wait; zero only looks.</param>
  /// <returns><see langword="false"/> when the run is still in flight after <paramref name="timeout"/>.</returns>
  internal static bool WaitForStop(LevelGenSession session, TimeSpan timeout)
  {
    var stopwatch = Stopwatch.StartNew();
    while (session.Status().Result == EnGenResult.Running)
    {
      if (stopwatch.Elapsed >= timeout) return false;
      Thread.Sleep(PollIntervalMs);
    }

    return true;
  }

  /// <summary>Records an error when a run that timed out is still in flight, although it was canceled.</summary>
  /// <param name="record">Record receiving the error.</param>
  /// <param name="outcome">Outcome of the run or of its determinism rerun.</param>
  internal static void CheckStopped(RunRecord record, GenerationOutcome outcome)
  {
    if (outcome.TimedOut && outcome.Status.Result == EnGenResult.Running)
      record.Error($"timeout: still running {Seconds(StopTimeout)} s after it was canceled; it may distort later timings");
  }

  /// <summary>A time in seconds for a message, invariant culture.</summary>
  private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString(CultureInfo.InvariantCulture);

  /// <summary>
  /// Whether a paused step-by-step run has ended: its world is past <paramref name="endAtPhase"/>, so the pause is the
  /// debug stop of <see cref="CnfDebug.EndAtPhase"/> rather than the end of a step or area. Prepass and graph complete within
  /// the first execution, so a graph end phase ends the run at its first pause.
  /// </summary>
  /// <param name="worldPhase">Phase of the paused world.</param>
  /// <param name="endAtPhase">Phase after which the run stops; <see langword="null"/> for the whole pipeline (never ends paused).</param>
  /// <returns><see langword="true"/> when the run should not be resumed.</returns>
  internal static bool ReachedEnd(EnPhase worldPhase, EnPhase? endAtPhase) => endAtPhase is not null && worldPhase > endAtPhase;

  /// <summary>
  /// Status reported when the session refused a resume: the session's own status if it is an error, else an error
  /// explaining the refusal (a refused resume would otherwise still read as paused).
  /// </summary>
  /// <param name="status">Session status after the refused resume.</param>
  /// <returns>An <see cref="EnGenResult.Error"/> status.</returns>
  private static GenerationStatus RefusedResume(GenerationStatus status)
  {
    if (status.Result == EnGenResult.Error) return status;

    return new GenerationStatus
    {
      Result = EnGenResult.Error,
      Seed = status.Seed,
      Elapsed = status.Elapsed,
      Error = new InvalidOperationException(
        $"Level generation session refused to resume (status {status.Result}{(status.Error is null ? "" : $", {status.Error.Message}")})."),
    };
  }

  /// <summary>
  /// Status a successful run ends with: <see cref="EnGenResult.Finished"/> for the whole pipeline,
  /// <see cref="EnGenResult.Paused"/> when the run stops after <paramref name="endAtPhase"/>.
  /// </summary>
  /// <param name="endAtPhase">Phase after which the run stops; <see langword="null"/> for the whole pipeline.</param>
  /// <returns>Expected terminal status of a successful run.</returns>
  internal static EnGenResult ExpectedResult(EnPhase? endAtPhase) => endAtPhase is null ? EnGenResult.Finished : EnGenResult.Paused;

  /// <summary>
  /// Explains an unexpected status: its validation errors joined with "; ", else the message of its exception.
  /// </summary>
  /// <param name="status">Status of the run.</param>
  /// <returns>The explanation; empty when the status carries neither.</returns>
  internal static string StatusMessage(GenerationStatus status)
  {
    var errors = status.ValidationIssues.Where(issue => issue.IsError).Select(issue => $"{issue.Code}: {issue.Message}").ToList();
    if (errors.Count > 0) return string.Join("; ", errors);
    return status.Error?.Message ?? "";
  }

  /// <summary>
  /// Whether the status loop should still spin rather than sleep; see <see cref="SpinPhase"/>.
  /// </summary>
  /// <param name="elapsed">Time since the current execution was started or resumed.</param>
  /// <returns><see langword="true"/> while <paramref name="elapsed"/> is below <see cref="SpinPhase"/>.</returns>
  internal static bool ShouldSpin(TimeSpan elapsed) => elapsed < SpinPhase;

  /// <summary>Process-wide collection counts of GC generations 0 to <see cref="GC.MaxGeneration"/>.</summary>
  private static int[] GcCounts()
  {
    var counts = new int[GC.MaxGeneration + 1];
    for (var generation = 0; generation < counts.Length; generation++) counts[generation] = GC.CollectionCount(generation);
    return counts;
  }

  /// <summary>
  /// Highest GC generation whose collection count grew between the two samples; -1 when none.
  /// </summary>
  /// <param name="before">Counts sampled before the window.</param>
  /// <param name="after">Counts sampled after the window.</param>
  /// <returns>Generation, or -1.</returns>
  internal static int HighestCollectedGeneration(IReadOnlyList<int> before, IReadOnlyList<int> after)
  {
    for (var generation = Math.Min(before.Count, after.Count) - 1; generation >= 0; generation--)
      if (after[generation] > before[generation]) return generation;

    return -1;
  }

  /// <summary>True when the run with <paramref name="index"/> gets a determinism rerun.</summary>
  /// <param name="index">Absolute run index.</param>
  /// <param name="options">Options with the rerun interval.</param>
  /// <returns>Whether to rerun.</returns>
  public static bool ShouldCheckDeterminism(int index, SweepOptions options)
  {
    return options.DeterminismEvery > 0 && index % options.DeterminismEvery == 0;
  }

  /// <summary>
  /// Generates again as an <see cref="EnRunKind.All"/> run and records an error when the world differs
  /// (see <see cref="CompareWithRerun"/>).
  /// </summary>
  private static void CheckDeterminism(
    RunRecord record, CnfLevelGeneration config, LilWorld world, TimeSpan timeout, EnPhase? endAtPhase, EnRunKind runKind, ThmCatalog? catalog)
  {
    var rerun = Generate(config, timeout, endAtPhase, catalog: catalog);
    if (rerun.Status.Result != ExpectedResult(endAtPhase) || rerun.World is null)
    {
      record.Error("determinism rerun failed");
      CheckStopped(record, rerun);
      return;
    }

    CompareWithRerun(record, world, rerun.World, runKind);
  }

  /// <summary>
  /// Compares a run's world with the world of its <see cref="EnRunKind.All"/> rerun and records an error when they
  /// differ: a determinism error for an <see cref="EnRunKind.All"/> run, otherwise a run-kind error (stepping built a
  /// different world than one whole run).
  /// </summary>
  /// <remarks>
  /// An <see cref="EnRunKind.All"/> run must match byte for byte. A step-by-step run realizes at every pause, so two
  /// things legitimately depend on where it stopped and are left out (see <see cref="SameContent"/>): revision
  /// bookkeeping and the order of the realization pieces.
  /// </remarks>
  /// <param name="record">Record receiving the error.</param>
  /// <param name="world">World of the run.</param>
  /// <param name="rerunWorld">World of the <see cref="EnRunKind.All"/> rerun.</param>
  /// <param name="runKind">Run kind of the run.</param>
  internal static void CompareWithRerun(RunRecord record, LilWorld world, LilWorld rerunWorld, EnRunKind runKind)
  {
    if (runKind == EnRunKind.All)
    {
      if (!Serialize(world).AsSpan().SequenceEqual(Serialize(rerunWorld))) record.Error("determinism: rerun produced different world");
      return;
    }

    if (!SameContent(world, rerunWorld))
      record.Error($"run kind: {runKind.ToString().ToLowerInvariant()} world differs from all world");
  }

  /// <summary>
  /// Whether two worlds hold the same content regardless of where their runs paused: compared byte for byte with
  /// revisions reset (<see cref="WorldCopy.CopyWithRevisionsReset"/>) and without pieces, and their pieces compared as
  /// multisets (same pieces, any order). Neither world is changed.
  /// </summary>
  /// <param name="first">First world.</param>
  /// <param name="second">Second world.</param>
  /// <returns><see langword="true"/> when the content matches.</returns>
  internal static bool SameContent(LilWorld first, LilWorld second)
  {
    var a = WorldCopy.CopyWithRevisionsReset(first)!;
    var b = WorldCopy.CopyWithRevisionsReset(second)!;
    var piecesA = a.Map.Pieces;
    var piecesB = b.Map.Pieces;
    a.Map.Pieces = [];
    b.Map.Pieces = [];
    return SameMultiset(piecesA, piecesB) && Serialize(a).AsSpan().SequenceEqual(Serialize(b));
  }

  /// <summary>Whether two lists hold the same pieces, each as often, in any order (record value equality).</summary>
  private static bool SameMultiset(List<LilPiece> first, List<LilPiece> second)
  {
    if (first.Count != second.Count) return false;

    var counts = new Dictionary<LilPiece, int>(first.Count);
    foreach (var piece in first) counts[piece] = counts.GetValueOrDefault(piece) + 1;
    foreach (var piece in second)
    {
      if (!counts.TryGetValue(piece, out var count) || count == 0) return false;
      counts[piece] = count - 1;
    }

    return true;
  }

  /// <summary>Serializes a world for byte comparison.</summary>
  private static byte[] Serialize(LilWorld world)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }
}
