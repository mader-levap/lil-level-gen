using System.Globalization;
using System.Reflection;
using System.Text;
using LostInLimbo.LevelGen.SeedSweep.Cli;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.SeedSweep.Export;

/// <summary>
/// Turns sweep records into the Markdown reports (main, graph and map; the graph and map sections live in their own
/// partial files), the CSV table and the options file. Pure: returns strings only.
/// </summary>
internal static partial class SweepReport
{
  /// <summary>How many example runs a report line lists.</summary>
  private const int ExampleCount = 4;
  /// <summary>Error and warning kinds are cut to this length before grouping.</summary>
  private const int MaxErrorKindLength = 110;
  /// <summary>Runs whose generation time exceeds this (ms) are counted as slow in the graph report.</summary>
  private const double SlowRunMs = 50;
  /// <summary>How many of the slowest runs the timing section lists.</summary>
  private const int SlowestRunCount = 5;
  /// <summary>A slow run within this multiple of its peers' median counts as a heavy level, not an outlier.</summary>
  private const double HeavyLevelFactor = 3.0;
  /// <summary>Peer groups (same builder and Size) smaller than this are not used for comments.</summary>
  private const int MinPeerGroup = 5;
  /// <summary>Percentile reported besides the median.</summary>
  private const double HighPercentile = 0.99;

  /// <summary>Culture of every formatted number, so output doesn't depend on the system.</summary>
  private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

  /// <summary>
  /// Builds the Markdown reports: the main report (header, errors, warnings, timing), the graph report and, when
  /// any run's map was analyzed, the map report.
  /// </summary>
  /// <param name="result">Measured records (sorted by index) and warm-up records.</param>
  /// <param name="elapsed">Wall time of the whole sweep.</param>
  /// <param name="commandLine">Command line, printed in every header.</param>
  /// <returns>The reports as Markdown.</returns>
  public static SweepReports BuildReports(SweepResult result, TimeSpan elapsed, string commandLine)
  {
    if (result is null) throw new ArgumentNullException(nameof(result));

    var records = result.Records;
    var ok = records.Where(r => r.Generated).ToList();
    var map = BuildMapReport(records, ok, commandLine);
    var graph = BuildGraphReport(records, ok, commandLine);

    var text = new StringBuilder();
    AppendHeader(text, records, elapsed, commandLine, hasMap: map is not null);
    AppendErrors(text, records);
    AppendWarmupErrors(text, result.WarmupRecords);
    AppendWarnings(text, records);
    AppendTiming(text, ok, result.WarmupRecords);
    return new SweepReports(text.ToString(), graph, map);
  }

  /// <summary>
  /// Builds the CSV table: one row per run, one column per settable <see cref="RunRecord"/>
  /// property (quoted where needed, see <see cref="CsvField"/>), then the Issues and Warnings columns:
  /// always quoted, messages joined with " | ", double quotes inside them turned into single quotes.
  /// </summary>
  /// <param name="records">Records sorted by index.</param>
  /// <returns>CSV text with a header row.</returns>
  public static string BuildCsv(IReadOnlyList<RunRecord> records)
  {
    if (records is null) throw new ArgumentNullException(nameof(records));

    var columns = typeof(RunRecord)
      .GetProperties(BindingFlags.Public | BindingFlags.Instance)
      .Where(p => p.CanWrite)
      .OrderBy(p => p.MetadataToken)
      .ToList();

    var text = new StringBuilder();
    text.AppendLine(string.Join(",", columns.Select(p => p.Name)) + ",Issues,Warnings");
    foreach (var record in records)
    {
      text.Append(string.Join(",", columns.Select(p => CsvField(Convert.ToString(p.GetValue(record), Invariant) ?? ""))));
      text.Append(",\"").Append(string.Join(" | ", record.Issues).Replace("\"", "'")).Append('"');
      text.Append(",\"").Append(string.Join(" | ", record.Warnings).Replace("\"", "'")).AppendLine("\"");
    }

    return text.ToString();
  }

  /// <summary>A CSV field: quoted, with quotes doubled, only when it contains a comma, a quote or a line break.</summary>
  /// <param name="value">Value of the field.</param>
  /// <returns>Text to put between the commas.</returns>
  private static string CsvField(string value) =>
    value.AsSpan().IndexOfAny(",\"\r\n") < 0 ? value : $"\"{value.Replace("\"", "\"\"")}\"";

  /// <summary>
  /// Builds the Markdown options file: a full command that reproduces the result (every option
  /// explicit, defaults included, except <c>--out</c>: where results go does not affect them),
  /// the command line as typed, and the effective values of the options that the command uses.
  /// </summary>
  /// <param name="options">Effective options; pass a resolved <see cref="SweepOptions.OutputRoot"/> to have it listed in the table.</param>
  /// <param name="commandLine">Command line as typed.</param>
  /// <param name="assemblyLocation">Path of the library assembly that generated the levels.</param>
  /// <returns>Options as Markdown.</returns>
  public static string BuildOptions(SweepOptions options, string commandLine, string assemblyLocation)
  {
    if (options is null) throw new ArgumentNullException(nameof(options));

    var text = new StringBuilder();
    text.AppendLine("# Seed sweep options").AppendLine();
    text.AppendLine("Reproduce (from the repository root):").AppendLine();
    text.AppendLine("```bash");
    var reproduce = SweepOptionsParser.ToArguments(options with { OutputRoot = null });
    text.AppendLine($"{SweepOptionsParser.RunCommand} {SweepOptionsParser.JoinArguments(reproduce)}");
    text.AppendLine("```").AppendLine();
    text.AppendLine($"- Command line as typed: `{DisplayCommandLine(commandLine)}`");
    text.AppendLine($"- LevelGen assembly: `{assemblyLocation}`").AppendLine();
    TableHeader(text, "Option", "Value");
    TableRow(text, "Command", options.Command.ToString());
    var isDump = options.Command == EnSweepCommand.Dump;
    if (!isDump) TableRow(text, "Runs", options.Runs.ToString(Invariant));
    TableRow(text, "Difficulty", $"{options.DifficultyMin}-{options.DifficultyMax}");
    TableRow(text, "Many themes", options.ManyThemes.ToString());
    if (!isDump || options.DumpTextSeed is null) TableRow(text, "Seed prefix", $"`{options.SeedPrefix}`");
    if (!isDump)
    {
      TableRow(text, "Start index", options.StartIndex.ToString(Invariant));
      TableRow(text, "Determinism every", options.DeterminismEvery.ToString(Invariant));
    }

    TableRow(text, "Parallelism", options.EffectiveParallelism.ToString(Invariant));
    TableRow(text, "Timeout (s)", options.TimeoutSeconds.ToString(Invariant));
    TableRow(text, "Warm-up runs", options.WarmupRuns.ToString(Invariant));
    TableRow(text, "End at phase", options.EndAtPhase?.ToString() ?? "all");
    TableRow(text, "Run kind", options.RunKind.ToString());
    TableRow(text, "Start builder", options.StartBuilder is null ? "(default)" : $"`{options.StartBuilder}`");
    TableRow(text, "Catalog", options.CatalogFolder is null ? "(debug catalog)" : $"`{options.CatalogFolder}`");
    TableRow(text, "Output root", options.OutputRoot ?? "(default)");
    if (isDump)
    {
      TableRow(text, "Dump indices", options.DumpIndices.Count == 0 ? "-" : string.Join(" ", options.DumpIndices));
      TableRow(text, "Dump text seed", options.DumpTextSeed is null ? "-" : $"`{options.DumpTextSeed}`");
    }

    return text.ToString();
  }

  /// <summary>Command line as shown in the report and options file: <c>(defaults)</c> when nothing was typed.</summary>
  /// <param name="commandLine">Command line as typed; may be empty.</param>
  /// <returns>Text to display.</returns>
  internal static string DisplayCommandLine(string commandLine) => commandLine.Length == 0 ? "(defaults)" : commandLine;

  /// <summary>Kind of an error or warning, for grouping: digits become '#', long messages are cut.</summary>
  /// <param name="issue">Error or warning message.</param>
  /// <returns>Kind of the message.</returns>
  public static string ErrorKind(string issue)
  {
    var kind = new StringBuilder(issue.Length);
    foreach (var ch in issue) kind.Append(char.IsDigit(ch) ? '#' : ch);
    return kind.Length > MaxErrorKindLength ? kind.ToString(0, MaxErrorKindLength) : kind.ToString();
  }

  #region Main sections

  /// <summary>Title, command line, run count, status counts, and the other files of the sweep.</summary>
  private static void AppendHeader(StringBuilder text, IReadOnlyList<RunRecord> records, TimeSpan elapsed, string commandLine, bool hasMap)
  {
    text.AppendLine("# Seed sweep report").AppendLine();
    text.AppendLine($"- Command line: `{DisplayCommandLine(commandLine)}`");
    text.AppendLine(Format("- Runs: {0}, wall time {1:F1} s", records.Count, elapsed.TotalSeconds));
    text.AppendLine($"- Status: {Counts(records, r => r.Status)}");
    var mapLink = hasMap ? $"[maps]({SweepReports.MapFileName})" : "maps: none (no map analyzed)";
    text.AppendLine($"- Reports: [graphs]({SweepReports.GraphFileName}), {mapLink}");
    text.AppendLine($"- Tables: `{SweepReports.CsvFileName}` (one row per run), `{SweepReports.OptionsFileName}` (options, reproduce command)");
  }

  /// <summary>Title, command line, run counts and builder counts of a sub-report, so it reads on its own.</summary>
  /// <param name="text">Report being built.</param>
  /// <param name="title">Title after "Seed sweep report: ".</param>
  /// <param name="records">All measured records.</param>
  /// <param name="analyzed">Records the report is about.</param>
  /// <param name="builders">Builder counts ("name=count" list) of the report's kind.</param>
  /// <param name="commandLine">Command line as typed.</param>
  private static void AppendSubHeader(StringBuilder text, string title, IReadOnlyList<RunRecord> records, int analyzed, string builders, string commandLine)
  {
    text.AppendLine($"# Seed sweep report: {title}").AppendLine();
    text.AppendLine($"- Command line: `{DisplayCommandLine(commandLine)}`");
    text.AppendLine(Format("- Runs: {0}, analyzed here: {1}", records.Count, analyzed));
    text.AppendLine($"- Builders: {builders}");
    text.AppendLine($"- Main report: [{SweepReports.MainFileName}]({SweepReports.MainFileName})");
  }

  /// <summary>Errors grouped by kind, most frequent first.</summary>
  private static void AppendErrors(StringBuilder text, IReadOnlyList<RunRecord> records)
  {
    Heading(text, "Errors (by kind)");
    var errors = records.SelectMany(r => r.Issues.Select(i => (Run: r, Message: i))).ToList();
    if (errors.Count == 0)
    {
      text.AppendLine("None.");
      return;
    }

    var runs = records.Count(r => r.HasErrors);
    text.AppendLine($"{runs} run(s) with errors, {errors.Count} error(s).").AppendLine();
    AppendKindTable(text, errors, countDistinctRuns: false);
  }

  /// <summary>Warnings (e.g. validator warnings) grouped by kind, with the number of runs per kind.</summary>
  private static void AppendWarnings(StringBuilder text, IReadOnlyList<RunRecord> records)
  {
    Heading(text, "Warnings (count of runs)");
    var warnings = records.SelectMany(r => r.Warnings.Select(w => (Run: r, Message: w))).ToList();
    if (warnings.Count == 0)
    {
      text.AppendLine("None.");
      return;
    }

    AppendKindTable(text, warnings, countDistinctRuns: true);
  }

  /// <summary>
  /// Table of messages grouped by <see cref="ErrorKind"/>, most frequent first, ties by kind.
  /// </summary>
  /// <param name="text">Report being built.</param>
  /// <param name="items">Messages with the run that produced them, in run order.</param>
  /// <param name="countDistinctRuns">
  /// True: count and list each run once per kind (column "Runs"); false: count and list every
  /// occurrence, so a run with the same kind twice appears twice (column "Count").
  /// </param>
  private static void AppendKindTable(StringBuilder text, List<(RunRecord Run, string Message)> items, bool countDistinctRuns)
  {
    TableHeader(text, countDistinctRuns ? "Runs" : "Count", "Kind", "Examples");
    var groups = items
      .GroupBy(x => ErrorKind(x.Message))
      .Select(g => (Kind: g.Key, Runs: countDistinctRuns ? g.Select(x => x.Run).Distinct().ToList() : g.Select(x => x.Run).ToList()))
      .OrderByDescending(g => g.Runs.Count)
      .ThenBy(g => g.Kind, StringComparer.Ordinal);
    foreach (var (kind, runs) in groups)
    {
      var examples = runs.Take(ExampleCount).Select(r => $"{r.Label} {r.Seed}");
      TableRow(text, runs.Count.ToString(Invariant), $"`{kind}`", string.Join("; ", examples));
    }
  }

  /// <summary>Warm-up runs with errors: not counted with the sweep, but never silently dropped.</summary>
  private static void AppendWarmupErrors(StringBuilder text, IReadOnlyList<RunRecord> warmup)
  {
    var failed = warmup.Where(r => r.HasErrors).ToList();
    if (failed.Count == 0) return;

    text.AppendLine().AppendLine($"Warm-up runs with errors (not counted above): {failed.Count}.").AppendLine();
    foreach (var record in failed.Take(ExampleCount))
      text.AppendLine($"- {record.Label} `{record.Seed}`: {string.Join("; ", record.Issues)}");
  }

  /// <summary>
  /// Distribution of generation time, wall time, allocations and (for step-by-step runs) executions, and the slowest runs.
  /// </summary>
  private static void AppendTiming(StringBuilder text, List<RunRecord> ok, IReadOnlyList<RunRecord> warmup)
  {
    Heading(text, "Timing");
    if (ok.Count == 0)
    {
      text.AppendLine("No generated runs.");
      return;
    }

    var warmupNote = warmup.Count == 0
      ? "Measured without warm-up (first runs include JIT compilation)."
      : $"Measured after {warmup.Count} untimed warm-up runs (builders: {Counts(warmup, r => r.Builder)}); tiered JIT is off in the harness.";
    text.AppendLine(warmupNote)
      .AppendLine("Generation time is measured by the library (`GenerationStatus.Elapsed`). Wall time includes the harness'")
      .AppendLine("status polling (spins first, then sleeps, which usually adds 1-2 ms, more when the CPU is busy). " +
        "Parallel runs share the CPU; use `--parallel 1` for clean numbers.")
      .AppendLine();
    TableHeader(text, "Time (ms)", "Mean", "Median", "p99", "Max");
    TimingRow(text, "Generation", ok.Select(r => r.GenerationMs));
    TimingRow(text, "Wall", ok.Select(r => r.WallMs));

    text.AppendLine().AppendLine("Allocations per run, process-wide (`GC.GetTotalAllocatedBytes`): exact with `--parallel 1`, inexact with parallel runs.")
      .AppendLine();
    TableHeader(text, "Allocated (KB)", "Mean", "Median", "p99", "Max");
    TimingRow(text, "Generation run", ok.Select(r => r.AllocatedKb));

    if (ok.Any(r => r.Executions > 1))
    {
      text.AppendLine().AppendLine("Step-by-step runs (started, then resumed after every pause): generation time is cumulative over all executions and")
        .AppendLine("excludes the library's world publish copies; wall time and allocations include them and the `World()` copies at intermediate pauses.")
        .AppendLine();
      TableHeader(text, "Count", "Mean", "Median", "p99", "Max");
      TimingRow(text, "Executions per run", ok.Select(r => (double)r.Executions));
    }

    text.AppendLine().AppendLine("Slowest runs (generation time):").AppendLine();
    var peers = PeerMedians.From(ok);
    TableHeader(text, "Run", "Seed", "Generation (ms)", "Wall (ms)", "Comment");
    foreach (var record in ok.OrderByDescending(r => r.GenerationMs).ThenBy(r => r.Index).Take(SlowestRunCount))
    {
      TableRow(text, record.Label, $"`{record.Seed}`", record.GenerationMs.ToString("F2", Invariant),
        record.WallMs.ToString("F1", Invariant), SlowRunComment(record, peers));
    }
  }

  /// <summary>
  /// Likely reasons why <paramref name="run"/> was slow, in a fixed order, or <c>-</c> when none
  /// is known: first run on its harness thread, JIT or GC during the run, then a comparison with
  /// peers of the same builder and Size (heavy level vs. unexplained outlier).
  /// </summary>
  /// <remarks>JIT and GC counters are process-wide, so those reasons are likely, not proven.</remarks>
  /// <param name="run">Run to explain.</param>
  /// <param name="peers">Peer medians of the sweep.</param>
  /// <returns>Comment text, or <c>-</c>.</returns>
  internal static string SlowRunComment(RunRecord run, PeerMedians peers)
  {
    if (run is null) throw new ArgumentNullException(nameof(run));
    if (peers is null) throw new ArgumentNullException(nameof(peers));

    var reasons = new List<string>();
    if (run.ThreadRunOrdinal == 1) reasons.Add("Likely artifact of worker thread's first run.");
    if (run.JitMethods > 0) reasons.Add($"JIT compiled {run.JitMethods} method(s) during the run.");
    if (run.GcGeneration >= 0) reasons.Add($"Garbage collection (gen {run.GcGeneration}) during the run.");

    if (peers.TryGet(run, out var median, out var count) && count >= MinPeerGroup && median > 0)
    {
      var ratio = run.GenerationMs / median;
      var group = $"{run.Builder} S{run.Size}";
      if (ratio <= HeavyLevelFactor)
        reasons.Add(Format("Consistent with level size ({0:F1}x median of {1}).", ratio, group));
      else if (reasons.Count == 0)
        reasons.Add(Format("Outlier: {0:F0}x median of {1}; re-check with `dump {2}`.", ratio, group, run.Index));
    }

    return reasons.Count == 0 ? "-" : string.Join(" ", reasons);
  }

  /// <summary>One row of a timing or allocation table: mean, median, p99 and max, two decimals.</summary>
  private static void TimingRow(StringBuilder text, string name, IEnumerable<double> values)
  {
    var sorted = values.OrderBy(v => v).ToList();
    string Format(double value) => value.ToString("F2", Invariant);
    TableRow(text, name, Format(sorted.Average()), Format(Stats.Median(sorted)), Format(Stats.Percentile(sorted, HighPercentile)), Format(sorted[^1]));
  }

  #endregion

  #region Markdown

  /// <summary>Second-level heading preceded by a blank line.</summary>
  private static void Heading(StringBuilder text, string title) => text.AppendLine().AppendLine($"## {title}").AppendLine();

  /// <summary>Table header row and separator.</summary>
  private static void TableHeader(StringBuilder text, params string[] columns)
  {
    TableRow(text, columns);
    TableRow(text, columns.Select(_ => "---").ToArray());
  }

  /// <summary>Table row; pipes inside cells are escaped and line breaks become spaces.</summary>
  private static void TableRow(StringBuilder text, params string[] cells) =>
    text.Append("| ").Append(string.Join(" | ", cells.Select(c => c.ReplaceLineEndings(" ").Replace("|", "\\|")))).AppendLine(" |");

  #endregion

  /// <summary>"key=count" list, sorted by key.</summary>
  private static string Counts(IEnumerable<RunRecord> records, Func<RunRecord, string> key) =>
    string.Join(", ", records.GroupBy(key).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Key}={g.Count()}"));

  /// <summary>Invariant-culture format.</summary>
  private static string Format(string format, params object[] values) => string.Format(Invariant, format, values);
}
