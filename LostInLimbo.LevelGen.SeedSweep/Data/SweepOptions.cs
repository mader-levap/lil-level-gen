using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.SeedSweep.Cli;
using LostInLimbo.LevelGen.SeedSweep.Export;

namespace LostInLimbo.LevelGen.SeedSweep.Data;

/// <summary>
/// Options of one harness invocation, as parsed by <see cref="SweepOptionsParser"/>.
/// </summary>
/// <remarks>
/// Run indices are absolute: run <c>i</c> of a sweep has index <c>StartIndex + i</c>, and
/// <see cref="RunSpec.ForIndex"/> turns an index into the same props every time, so any run can
/// be reproduced by <see cref="EnSweepCommand.Dump"/> with the same options.
/// </remarks>
internal sealed record SweepOptions
{
  /// <summary>Default number of runs of a sweep.</summary>
  public const int DefaultRuns = 10000;
  /// <summary>Default text seed prefix; run <c>i</c> uses <c>"sweep-i"</c>.</summary>
  public const string DefaultSeedPrefix = "sweep";
  /// <summary>Default interval of determinism reruns: every 25th run is generated twice.</summary>
  public const int DefaultDeterminismEvery = 25;
  /// <summary>Default per-run timeout in seconds.</summary>
  public const int DefaultTimeoutSeconds = 20;
  /// <summary>
  /// Default number of untimed warm-up runs: 20 difficulty cycles (420 runs), alternating many
  /// themes off and on. Fewer runs (e.g. 42) left rare code paths uncompiled, so the first level
  /// to hit them measured several ms of JIT; 420 removed that in measurements.
  /// </summary>
  public const int DefaultWarmupRuns = WarmupCycles * (PropMain.MaxDifficulty + 1);
  /// <summary>Difficulty cycles of the default warm-up.</summary>
  private const int WarmupCycles = 20;

  /// <summary>
  /// Untimed runs generated before measuring, so measured runs see JIT-compiled code; 0 disables.
  /// Warm-up runs use their own seeds and are not part of the results, but their errors are reported.
  /// </summary>
  public int WarmupRuns { get; init; } = DefaultWarmupRuns;

  /// <summary>Command to execute.</summary>
  public EnSweepCommand Command { get; init; } = EnSweepCommand.Sweep;

  /// <summary>Number of runs of a sweep; at least 1.</summary>
  public int Runs { get; init; } = DefaultRuns;

  /// <summary>Lowest difficulty, inclusive; within <c>[0, PropMain.MaxDifficulty]</c>.</summary>
  public int DifficultyMin { get; init; } = 0;

  /// <summary>Highest difficulty, inclusive; not below <see cref="DifficultyMin"/>.</summary>
  public int DifficultyMax { get; init; } = PropMain.MaxDifficulty;

  /// <summary>How the many-themes prop is set per run.</summary>
  public EnManyThemesMode ManyThemes { get; init; } = EnManyThemesMode.Both;

  /// <summary>Text seed prefix; run <c>i</c> uses <c>"{prefix}-{i}"</c>.</summary>
  public string SeedPrefix { get; init; } = DefaultSeedPrefix;

  /// <summary>Index of the first run; not negative.</summary>
  public int StartIndex { get; init; } = 0;

  /// <summary>Every run whose index is a multiple of this is generated twice and compared; 0 disables it.</summary>
  public int DeterminismEvery { get; init; } = DefaultDeterminismEvery;

  /// <summary>Degree of parallelism; 0 uses half of the logical processors (see <see cref="DefaultParallelism"/>).</summary>
  public int Parallelism { get; init; } = 0;

  /// <summary>
  /// Name of the map builder every run starts with (<c>CnfMapStart.Builder</c>), warm-up included; <see langword="null"/> for the
  /// one of the generated config.
  /// </summary>
  public string? StartBuilder { get; init; }

  /// <summary>Per-run timeout in seconds; at least 1. A determinism rerun gets the same time again.</summary>
  public int TimeoutSeconds { get; init; } = DefaultTimeoutSeconds;

  /// <summary>
  /// Phase after which each generation stops (passed to the library as <c>CnfDebug.EndAtPhase</c>);
  /// <see langword="null"/> runs the whole pipeline. Only <see cref="EnPhase.Graph"/> and
  /// <see cref="EnPhase.Map"/> are accepted by the parser. A stopped run ends paused instead of finished.
  /// </summary>
  public EnPhase? EndAtPhase { get; init; } = null;

  /// <summary>
  /// How each generation is driven: <see cref="EnRunKind.All"/> is one <c>Start</c>; <see cref="EnRunKind.Area"/> and
  /// <see cref="EnRunKind.Step"/> start with that kind and resume with it after every pause (reading the world at each
  /// pause, as the editor app does) until the run ends.
  /// </summary>
  public EnRunKind RunKind { get; init; } = EnRunKind.All;

  /// <summary>Folder of the theme catalog to generate from (see <see cref="Support.Catalogs.CatalogFolder"/>); <see langword="null"/> uses the debug catalog.</summary>
  public string? CatalogFolder { get; init; } = null;

  /// <summary>Output root; <see langword="null"/> uses <see cref="ResultPaths.DefaultRoot"/>.</summary>
  public string? OutputRoot { get; init; } = null;

  /// <summary>Run indices to dump (<see cref="EnSweepCommand.Dump"/> only).</summary>
  public IReadOnlyList<int> DumpIndices { get; init; } = [];

  /// <summary>
  /// Explicit text seed to dump (<see cref="EnSweepCommand.Dump"/> only), instead of run
  /// indices. Requires a single difficulty and <see cref="EnManyThemesMode.On"/> or
  /// <see cref="EnManyThemesMode.Off"/>.
  /// </summary>
  public string? DumpTextSeed { get; init; } = null;

  /// <summary>Number of difficulties in the range.</summary>
  public int DifficultySpan => DifficultyMax - DifficultyMin + 1;

  /// <summary>Effective degree of parallelism: <see cref="Parallelism"/>, or <see cref="DefaultParallelism"/> for 0.</summary>
  public int EffectiveParallelism => Parallelism > 0 ? Parallelism : DefaultParallelism(Environment.ProcessorCount);

  /// <summary>
  /// Degree of parallelism when none is given: half of the logical processors, rounded down, but at least 1. With all of
  /// them the runs mostly compete for the CPU.
  /// </summary>
  /// <param name="processorCount">Number of logical processors.</param>
  /// <returns>Degree of parallelism; at least 1.</returns>
  internal static int DefaultParallelism(int processorCount) => Math.Max(1, processorCount / 2);

  /// <summary>Per-run timeout: <see cref="TimeoutSeconds"/> as a <see cref="TimeSpan"/>.</summary>
  public TimeSpan Timeout => TimeSpan.FromSeconds(TimeoutSeconds);
}
