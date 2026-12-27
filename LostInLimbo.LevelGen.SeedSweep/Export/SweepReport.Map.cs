using System.Text;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.SeedSweep.Export;

/// <summary>The map report: map means, per-difficulty means and shortfalls, over the runs whose map was analyzed.</summary>
internal static partial class SweepReport
{
  /// <summary>Maps with fewer live areas than this are listed as suspicious.</summary>
  internal const int MinExpectedMapAreas = 5;

  /// <summary>Builds the map report, or returns null when no run's map was analyzed (no live space).</summary>
  /// <param name="records">All measured records.</param>
  /// <param name="ok">Generated records.</param>
  /// <param name="commandLine">Command line as typed.</param>
  /// <returns>The report as Markdown, or null.</returns>
  private static string? BuildMapReport(IReadOnlyList<RunRecord> records, List<RunRecord> ok, string commandLine)
  {
    var runs = ok.Where(r => r.MapSpaces > 0).ToList();
    if (runs.Count == 0) return null;

    var text = new StringBuilder();
    AppendSubHeader(text, "maps", records, runs.Count, Counts(runs, r => r.MapBuilder), commandLine);
    AppendMapMeans(text, runs);
    AppendMapDifficultyTable(text, runs);
    AppendMapFallbacks(text, runs);
    AppendMapSuspicious(text, runs);
    return text.ToString();
  }

  #region Map sections

  /// <summary>Means of the map counts, and the piece range.</summary>
  private static void AppendMapMeans(StringBuilder text, List<RunRecord> runs)
  {
    Heading(text, "Map (means)");
    string Mean(Func<RunRecord, double> value) => runs.Average(value).ToString("F1", Invariant);
    TableHeader(text, "n", "Areas", "Entities", "Pieces", "Pieces min-max");
    TableRow(text, runs.Count.ToString(Invariant), Mean(r => r.MapAreas), Mean(r => r.MapEntities), Mean(r => r.MapPieces),
      $"{runs.Min(r => r.MapPieces).ToString(Invariant)}-{runs.Max(r => r.MapPieces).ToString(Invariant)}");
  }

  /// <summary>Map means per difficulty: size per axis (cells), spaces, areas, chunks, cell and surface counts.</summary>
  private static void AppendMapDifficultyTable(StringBuilder text, List<RunRecord> runs)
  {
    Heading(text, "Per difficulty (means)");
    TableHeader(text, "D", "n", "SizeX", "SizeY", "SizeZ", "Spaces", "Areas", "Chunks",
      "Cells (owned)", "Cells (in use)", "Surface (all)", "Surface (walkable)");
    foreach (var group in runs.GroupBy(r => r.Difficulty).OrderBy(g => g.Key))
    {
      var inGroup = group.ToList();
      string Mean(Func<RunRecord, double> value) => inGroup.Average(value).ToString("F1", Invariant);
      TableRow(text,
        group.Key.ToString(Invariant), inGroup.Count.ToString(Invariant),
        Mean(r => r.MapSizeX), Mean(r => r.MapSizeY), Mean(r => r.MapSizeZ),
        Mean(r => r.MapSpaces), Mean(r => r.MapAreas), Mean(r => r.MapChunks),
        Mean(r => r.MapCellsOwned), Mean(r => r.MapCellsInUse), Mean(r => r.MapSurface), Mean(r => r.MapSurfaceWalkable));
    }
  }

  /// <summary>What the map builders had to give up: how many runs, how often in all, at most in one run, with examples of the worst.</summary>
  private static void AppendMapFallbacks(StringBuilder text, List<RunRecord> runs)
  {
    Heading(text, "Given up by builders");
    TableHeader(text, "What", "Runs", "Total", "Most in a run", "Examples");
    void Line(string name, Func<RunRecord, long> count)
    {
      var hits = runs.Where(r => count(r) > 0).ToList();
      TableRow(text, name, hits.Count.ToString(Invariant), hits.Sum(count).ToString(Invariant), hits.Select(count).DefaultIfEmpty().Max().ToString(Invariant),
        string.Join("; ", hits.OrderByDescending(count).ThenBy(r => r.Index).Take(ExampleCount).Select(r => r.Label)));
    }

    Line("fixtures left out", r => r.FixturesLeftOut);
    Line("graph fallbacks", r => r.GraphFallbacks);
    Line("portal fallbacks", r => r.PortalFallbacks);
  }

  /// <summary>Counts of runs whose map matches a suspicious pattern, with examples.</summary>
  private static void AppendMapSuspicious(StringBuilder text, List<RunRecord> runs)
  {
    Heading(text, "Shortfalls / suspicious (count of runs)");
    TableHeader(text, "Runs", "Check", "Examples");
    void Line(string name, Func<RunRecord, bool> predicate)
    {
      var hits = runs.Where(predicate).ToList();
      TableRow(text, hits.Count.ToString(Invariant), name, string.Join("; ", hits.Take(ExampleCount).Select(r => r.Label)));
    }

    Line($"areas < {MinExpectedMapAreas.ToString(Invariant)}", r => r.MapAreas < MinExpectedMapAreas);
  }

  #endregion
}
