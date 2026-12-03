namespace LostInLimbo.LevelGen.SeedSweep.Export;

/// <summary>The Markdown reports of one sweep, and the names of the files a sweep writes.</summary>
/// <param name="Main">Main report: header, errors, warnings, timing.</param>
/// <param name="Graph">Graph report.</param>
/// <param name="Map">Map report; null when no run's map was analyzed (e.g. <c>--end-at-phase graph</c>).</param>
internal sealed record SweepReports(string Main, string Graph, string? Map)
{
  /// <summary>File of <see cref="Main"/>.</summary>
  public const string MainFileName = "report_main.md";
  /// <summary>File of <see cref="Graph"/>.</summary>
  public const string GraphFileName = "report_graph.md";
  /// <summary>File of <see cref="Map"/>; written only when there is one.</summary>
  public const string MapFileName = "report_map.md";
  /// <summary>CSV table, one row per run.</summary>
  public const string CsvFileName = "runs.csv";
  /// <summary>Options and reproduce command.</summary>
  public const string OptionsFileName = "options.md";
}
