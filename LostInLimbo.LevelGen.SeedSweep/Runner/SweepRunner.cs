using System.Diagnostics;
using System.Runtime;
using LostInLimbo.LevelGen.Api;
using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.SeedSweep.Runner;

/// <summary>
/// Generates levels through the public API, the way a consumer would, and analyzes them.
/// </summary>
/// <remarks>
/// Each run resolves props to a config, then runs a session through the whole pipeline, so a
/// successful run ends <see cref="EnGenResult.Finished"/>. With an end phase
/// (<see cref="SweepOptions.EndAtPhase"/>) the run stops after that phase and a successful run ends
/// <see cref="EnGenResult.Paused"/> instead (see <see cref="ExpectedResult"/>).
/// </remarks>
internal static class SweepRunner
{
  /// <summary>Poll interval of the session status loop once the spin phase is over, in milliseconds.</summary>
  private const int PollIntervalMs = 1;
  /// <summary>Bytes per kilobyte of <see cref="RunRecord.AllocatedKb"/>.</summary>
  private const double BytesPerKb = 1024;
  /// <summary>
  /// How long after the start the status loop spins and yields instead of sleeping. Most runs
  /// finish well within it (generation takes well under a millisecond); a sleep would last at
  /// least <see cref="PollIntervalMs"/>, often a whole OS timer tick, and dominate the run.
  /// </summary>
  internal static readonly TimeSpan SpinPhase = TimeSpan.FromMilliseconds(2);
  /// <summary>Text seed prefix of warm-up runs; distinct from any sweep prefix default.</summary>
  public const string WarmupSeedPrefix = "warmup";

  /// <summary>Runs started on the current harness thread so far (warm-up included); see <see cref="RunRecord.ThreadRunOrdinal"/>.</summary>
  [ThreadStatic] private static int _threadRunCount;

  /// <summary>
  /// Runs all runs of a sweep in parallel, after <see cref="SweepOptions.WarmupRuns"/> untimed
  /// warm-up runs (see <see cref="WarmUp"/>).
  /// </summary>
  /// <param name="options">Sweep options.</param>
  /// <param name="progress">Called with the number of finished runs after each run; may be null.</param>
  /// <param name="cancellationToken">Stops scheduling new runs.</param>
  /// <returns>Measured records sorted by run index, plus the warm-up records.</returns>
  /// <exception cref="OperationCanceledException">Cancelled.</exception>
  public static SweepResult RunAll(
    SweepOptions options, Action<int>? progress = null, CancellationToken cancellationToken = default)
  {
    if (options is null) throw new ArgumentNullException(nameof(options));

    var warmup = WarmUp(options.WarmupRuns, options.EffectiveParallelism, options.Timeout, options.EndAtPhase, cancellationToken);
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
      records[i] = Run(spec, ShouldCheckDeterminism(spec.Index, options), options.Timeout, options.EndAtPhase);
      progress?.Invoke(Interlocked.Increment(ref finished));
    });

    return new SweepResult(records, warmup);
  }

  /// <summary>
  /// Generates <paramref name="runs"/> untimed levels in parallel, so the JIT compiles the
  /// generator's code paths, and the worker threads start, before anything is measured.
  /// </summary>
  /// <remarks>
  /// Independent of sweep options: run <c>i</c> uses difficulty <c>i % 21</c>, many themes on
  /// for odd difficulty cycles and text seed <c>"warmup-i"</c>, covering both graph builders
  /// across all difficulties. Never the same levels as sweep runs. Use the sweep's degree of
  /// parallelism so the same worker threads get warmed up.
  /// </remarks>
  /// <param name="runs">Number of warm-up runs; 0 does nothing.</param>
  /// <param name="parallelism">Degree of parallelism; at least 1.</param>
  /// <param name="timeout">Per-run timeout.</param>
  /// <param name="endAtPhase">Phase after which each run stops, as in the sweep, so the same code gets compiled; <see langword="null"/> for the whole pipeline.</param>
  /// <param name="cancellationToken">Stops scheduling new runs.</param>
  /// <returns>Records of the warm-up runs sorted by index, for the report summary.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="runs"/> is negative or <paramref name="parallelism"/> is below 1.</exception>
  /// <exception cref="OperationCanceledException">Cancelled.</exception>
  public static IReadOnlyList<RunRecord> WarmUp(
    int runs, int parallelism, TimeSpan timeout, EnPhase? endAtPhase = null, CancellationToken cancellationToken = default)
  {
    if (runs < 0) throw new ArgumentOutOfRangeException(nameof(runs), runs, "Warm-up run count must not be negative.");
    if (parallelism < 1) throw new ArgumentOutOfRangeException(nameof(parallelism), parallelism, "Parallelism must be at least 1.");

    var span = PropMain.MaxDifficulty + 1;
    var records = new RunRecord[runs];
    var parallel = new ParallelOptions { MaxDegreeOfParallelism = parallelism, CancellationToken = cancellationToken };
    Parallel.For(0, runs, parallel, i =>
    {
      var spec = new RunSpec(i, i % span, i / span % 2 == 1, $"{WarmupSeedPrefix}-{i}");
      records[i] = Run(spec, checkDeterminism: false, timeout, endAtPhase);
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
  /// <returns>Filled record.</returns>
  public static RunRecord Run(RunSpec spec, bool checkDeterminism, TimeSpan timeout, EnPhase? endAtPhase = null)
  {
    return RunDetailed(spec, checkDeterminism, timeout, endAtPhase).Record;
  }

  /// <summary>
  /// Like <see cref="Run"/>, also returning the config and world (for dumps).
  /// </summary>
  /// <param name="spec">Run props.</param>
  /// <param name="checkDeterminism">Generate a second time and compare the serialized worlds.</param>
  /// <param name="timeout">Per-generation timeout.</param>
  /// <param name="endAtPhase">Phase after which generation stops; <see langword="null"/> for the whole pipeline.</param>
  /// <returns>Record, plus config and world where they were produced.</returns>
  public static (RunRecord Record, CnfLevelGeneration? Config, LilWorld? World) RunDetailed(
    RunSpec spec, bool checkDeterminism, TimeSpan timeout, EnPhase? endAtPhase = null)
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
      config = LevelGenConfig.Execute(spec.ToProps());
      RunAnalyzer.FillConfig(record, config);

      // Evidence for slow-run comments: JIT and GC activity within the timed window.
      var jitBefore = JitInfo.GetCompiledMethodCount();
      var gcBefore = GcCounts();
      var stopwatch = Stopwatch.StartNew();
      var outcome = Generate(config, timeout, endAtPhase);
      record.WallMs = stopwatch.Elapsed.TotalMilliseconds;
      record.JitMethods = JitInfo.GetCompiledMethodCount() - jitBefore;
      record.GcGeneration = HighestCollectedGeneration(gcBefore, GcCounts());
      record.AllocatedKb = outcome.AllocatedBytes / BytesPerKb;
      record.GenerationMs = outcome.Status.Elapsed.TotalMilliseconds;
      record.Status = outcome.TimedOut ? "Timeout" : outcome.Status.Result.ToString();
      if (outcome.Status.Result != ExpectedResult(endAtPhase) || outcome.World is null)
      {
        record.Error($"status {record.Status}: {StatusMessage(outcome.Status)}");
        return (record, config, null);
      }

      world = outcome.World;
      record.MarkGenerated();
      RunAnalyzer.Analyze(record, config, world);
      if (checkDeterminism) CheckDeterminism(record, config, world, timeout, endAtPhase);
    }
    catch (Exception exception)
    {
      // Harness boundary: any library exception is a finding of this run, not a harness crash.
      record.Error($"exception {exception.GetType().Name}: {exception.Message}");
    }

    return (record, config, world);
  }

  /// <summary>
  /// Runs a session for <paramref name="config"/> through the whole pipeline, or up to the end of
  /// <paramref name="endAtPhase"/>.
  /// </summary>
  /// <param name="config">Resolved config.</param>
  /// <param name="timeout">Cancel the session after this long.</param>
  /// <param name="endAtPhase">
  /// Phase after which the run stops (set as <see cref="CnfDebug.EndAtPhase"/>, other debug settings
  /// kept); <see langword="null"/> for the whole pipeline.
  /// </param>
  /// <returns>Final status and world.</returns>
  /// <exception cref="InvalidOperationException">The session refused to start.</exception>
  public static GenerationOutcome Generate(CnfLevelGeneration config, TimeSpan timeout, EnPhase? endAtPhase = null)
  {
    if (config is null) throw new ArgumentNullException(nameof(config));

    if (endAtPhase is not null) config = config with { Debug = (config.Debug ?? new CnfDebug()) with { EndAtPhase = endAtPhase } };
    var session = new LevelGenSession();
    var allocatedBefore = GC.GetTotalAllocatedBytes(precise: true);
    if (!session.Start(EnRunKind.All, config)) throw new InvalidOperationException("Level generation session refused to start.");

    var stopwatch = Stopwatch.StartNew();
    var spinner = new SpinWait();
    while (true)
    {
      var status = session.Status();
      if (status.Result is not (EnGenResult.Running or EnGenResult.None))
      {
        // Sampled before World(), so the consumer-side copy is not counted.
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore;
        return new GenerationOutcome(status, session.World(), false, allocated);
      }

      var elapsed = stopwatch.Elapsed;
      if (elapsed > timeout)
      {
        session.Cancel();
        return new GenerationOutcome(status, null, true, GC.GetTotalAllocatedBytes(precise: true) - allocatedBefore);
      }

      // Spin/yield first (never Sleep(1)), so a fast run is picked up right after it finishes;
      // sleep afterwards, so slow runs and timeouts do not keep a core busy.
      if (ShouldSpin(elapsed)) spinner.SpinOnce(sleep1Threshold: -1);
      else Thread.Sleep(PollIntervalMs);
    }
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
  /// <param name="elapsed">Time since the session was started.</param>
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

  /// <summary>Generates again and records an error when the world differs.</summary>
  private static void CheckDeterminism(RunRecord record, CnfLevelGeneration config, LilWorld world, TimeSpan timeout, EnPhase? endAtPhase)
  {
    var rerun = Generate(config, timeout, endAtPhase);
    if (rerun.Status.Result != ExpectedResult(endAtPhase) || rerun.World is null)
      record.Error("determinism rerun failed");
    else if (!Serialize(world).AsSpan().SequenceEqual(Serialize(rerun.World)))
      record.Error("determinism: rerun produced different world");
  }

  /// <summary>Serializes a world for byte comparison.</summary>
  private static byte[] Serialize(LilWorld world)
  {
    using var stream = new MemoryStream();
    LevelGenWorldSerializer.Write(world, stream);
    return stream.ToArray();
  }
}
