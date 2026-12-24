using System.Text;
using LostInLimbo.LevelGen.SeedSweep.Data;

namespace LostInLimbo.LevelGen.SeedSweep.Export;

/// <summary>The graph report: per-difficulty means, shortfalls, builders and connectivity.</summary>
internal static partial class SweepReport
{
  /// <summary>Upper bounds (inclusive) of the Size bands of the connectivity table.</summary>
  private static readonly int[] SizeBandMax = [2, 5, 10, int.MaxValue];

  /// <summary>Builds the graph report over the generated runs.</summary>
  /// <param name="records">All measured records.</param>
  /// <param name="ok">Generated records.</param>
  /// <param name="commandLine">Command line as typed.</param>
  /// <returns>The report as Markdown.</returns>
  private static string BuildGraphReport(IReadOnlyList<RunRecord> records, List<RunRecord> ok, string commandLine)
  {
    var text = new StringBuilder();
    AppendSubHeader(text, "graphs", records, ok.Count, Counts(records, r => r.Builder), commandLine);
    AppendDifficultyTable(text, ok);
    AppendSuspicious(text, ok);
    AppendBuilders(text, ok);
    AppendConnectivityBands(text, ok);
    return text.ToString();
  }

  #region Graph sections

  /// <summary>Means per difficulty.</summary>
  private static void AppendDifficultyTable(StringBuilder text, List<RunRecord> ok)
  {
    Heading(text, "Per difficulty (means)");
    TableHeader(text,
      "D", "n", "Size", "Conn", "ExtraE", "Cx", "Sol", "zeroSol", "Sec", "SecN", "Goal/req", "Opt/req",
      "Shared", "GoalOnSE", "SolInStart", "Useless", "Stacked", "ExitOpen", "OpenReach", "gen ms");
    foreach (var group in ok.GroupBy(r => r.Difficulty).OrderBy(g => g.Key))
    {
      var runs = group.ToList();
      string Mean(Func<RunRecord, double> value, string format = "F1") => runs.Average(value).ToString(format, Invariant);
      TableRow(text,
        group.Key.ToString(Invariant), runs.Count.ToString(Invariant),
        Mean(r => r.Size), Mean(r => r.Connectivity), Mean(r => r.ExtraEdges),
        Mean(r => r.Complexity), Mean(r => r.Solutions), runs.Count(r => r.Complexity > 0 && r.Solutions == 0).ToString(Invariant),
        Mean(r => r.SecretAmount), Mean(r => r.SecretNodes),
        $"{Mean(r => r.Goals, "F2")}/{Mean(r => r.GoalAmount, "F2")}", $"{Mean(r => r.OptGoals, "F2")}/{Mean(r => r.OptGoalAmount, "F2")}",
        Mean(r => r.SharedStartExit ? 1 : 0, "P0"), Mean(r => r.GoalsOnStartExit, "F2"),
        Mean(r => r.SolutionsInStart, "F2"), Mean(r => r.UselessObstacles, "F2"), Mean(r => r.StackedEdges, "F2"),
        Mean(r => r.ExitOpen ? 1 : 0, "P0"), Mean(r => r.OpenReachShare, "P0"), Mean(r => r.GenerationMs, "F2"));
    }
  }

  /// <summary>Counts of runs matching suspicious patterns, with examples.</summary>
  private static void AppendSuspicious(StringBuilder text, List<RunRecord> ok)
  {
    Heading(text, "Shortfalls / suspicious (count of runs)");
    TableHeader(text, "Runs", "Check", "Examples");
    void Line(string name, Func<RunRecord, bool> predicate)
    {
      var hits = ok.Where(predicate).ToList();
      TableRow(text, hits.Count.ToString(Invariant), name, string.Join("; ", hits.Take(ExampleCount).Select(r => r.Label)));
    }

    Line("Complexity>0 but no obstacle", r => r.Complexity > 0 && r.Solutions == 0);
    Line("obstacles < Complexity", r => r.Solutions < r.Complexity);
    Line("… missing >= 2", r => r.Complexity - r.Solutions >= 2);
    Line("only secret passages are locked (d>=1, Cx>=1)", IsSecretOnly);
    Line("every obstacle is key-at-start-door", IsAllKeyAtStartDoor);
    Line("goals < GoalAmount", r => r.Goals < r.GoalAmount);
    Line("… while enough ordinary nodes", r => r.Goals < r.GoalAmount && r.Size >= r.GoalAmount);
    Line("opt goals < OptGoalAmount", r => r.OptGoals < r.OptGoalAmount);
    Line("… while free ordinary nodes remained", r => r.OptGoals < r.OptGoalAmount && r.FreeNodes > 0);
    Line("secret nodes < Amount", r => r.SecretNodes < r.SecretAmount);
    Line("secret nodes > Amount", r => r.SecretNodes > r.SecretAmount);
    Line("extra edges < Connectivity", r => r.ExtraEdges < r.Connectivity);
    Line("… missing >= 3", r => r.Connectivity - r.ExtraEdges >= 3);
    Line("extra edges > Connectivity", r => r.ExtraEdges > r.Connectivity);
    Line("distinct groups < GroupCount", r => r.DistinctGroups < r.GroupCount);
    Line("nodes without group", r => r.NullGroupNodes > 0);
    Line("exit reachable with no solution (Cx>0, start!=exit)", r => r.Complexity > 0 && !r.SharedStartExit && r.ExitOpen);
    Line("… exit open even without secret passages", r => r.Complexity > 0 && !r.SharedStartExit && r.ExitOpenNoSecret);
    Line("… exit open only via secret passage", r => r.Complexity > 0 && !r.SharedStartExit && r.ExitOpen && !r.ExitOpenNoSecret);
    Line("conditioned one-way NON-secret passage", r => r.ConditionedOneWayNonSecret > 0);
    Line("useless obstacle (bypassed lock)", r => r.UselessObstacles > 0);
    Line("all obstacles useless", r => r.Solutions > 0 && r.UselessObstacles == r.Solutions);
    Line("solution in start node", r => r.SolutionsInStart > 0);
    Line("goal on start/exit node", r => r.GoalsOnStartExit > 0);
    Line("goal node holds a solution", r => r.GoalsWithSolution > 0);
    Line("shared start/exit", r => r.SharedStartExit);
    Line("conditioned one-way passage", r => r.ConditionedOneWay > 0);
    Line("conditioned secret passage", r => r.ConditionedSecret > 0);
    Line("stacked conditions (>1 on a passage)", r => r.StackedEdges > 0);
    Line("3+ conditions on a passage", r => r.MaxConditionsPerEdge >= 3);
    // Configs with a single RelSize step are a deliberate profile; only count the rest.
    Line("one RelSize only (Size>=4, Steps>1)", r => r.Size >= 4 && r.RelSizeSteps > 1 && r.RelSizeMin == r.RelSizeMax);
    Line($"slow run > {SlowRunMs.ToString(Invariant)} ms", r => r.GenerationMs > SlowRunMs);

    AppendKeyAtStartDoorByDifficulty(text, ok);
  }

  /// <summary>Per difficulty: runs where every obstacle is key-at-start-door, count and share.</summary>
  private static void AppendKeyAtStartDoorByDifficulty(StringBuilder text, List<RunRecord> ok)
  {
    text.AppendLine().AppendLine("### Every obstacle key-at-start-door, by difficulty").AppendLine();
    TableHeader(text, "D", "Runs", "Hits", "Share");
    foreach (var group in ok.GroupBy(r => r.Difficulty).OrderBy(g => g.Key))
    {
      var runs = group.Count();
      var hits = group.Count(IsAllKeyAtStartDoor);
      TableRow(text,
        group.Key.ToString(Invariant), runs.ToString(Invariant), hits.ToString(Invariant),
        Stats.Ratio(hits, runs).ToString("P0", Invariant));
    }
  }

  /// <summary>Per-builder ratios.</summary>
  private static void AppendBuilders(StringBuilder text, List<RunRecord> ok)
  {
    Heading(text, "By builder");
    var first = true;
    foreach (var group in ok.GroupBy(r => r.Builder).OrderBy(g => g.Key, StringComparer.Ordinal))
    {
      var runs = group.ToList();
      var obstacles = runs.Sum(r => r.Solutions);
      if (!first) text.AppendLine();
      first = false;
      text.AppendLine($"### {group.Key} (n={runs.Count})").AppendLine();
      text.AppendLine(Format("- obstacles / Complexity: {0:P1}", Stats.Ratio(obstacles, runs.Sum(r => r.Complexity))));
      text.AppendLine(Format("- extra edges / Connectivity: {0:P1}", Stats.Ratio(runs.Sum(r => r.ExtraEdges), runs.Sum(r => r.Connectivity))));
      text.AppendLine(Format("- shared start/exit: {0:P1}", runs.Average(r => r.SharedStartExit ? 1.0 : 0.0)));
      text.AppendLine(Format("- useless / obstacle: {0:P1}", Stats.Ratio(runs.Sum(r => r.UselessObstacles), obstacles)));
      text.AppendLine(Format("- solution in start / obstacle: {0:P1}", Stats.Ratio(runs.Sum(r => r.SolutionsInStart), obstacles)));
      text.AppendLine(Format("- stacked / conditioned passage: {0:P1}", Stats.Ratio(runs.Sum(r => r.StackedEdges), runs.Sum(r => r.ConditionedEdges))));
      text.AppendLine(Format("- key next to its door: {0:P1} of obstacles; in start node next to its door: {1:P1}",
        Stats.Ratio(runs.Sum(r => r.KeyNextToDoor), obstacles), Stats.Ratio(runs.Sum(r => r.KeyAtStartDoor), obstacles)));
      text.AppendLine($"- runs where every obstacle is key-at-start-door: {runs.Count(IsAllKeyAtStartDoor)}");
      text.AppendLine($"- secret-only runs: {runs.Count(IsSecretOnly)}");
    }
  }

  /// <summary>
  /// Delivered extra passages vs. Connectivity by builder and Size band. A run counts at most its Connectivity, so
  /// a surplus in one run doesn't hide a shortfall in another.
  /// </summary>
  private static void AppendConnectivityBands(StringBuilder text, List<RunRecord> ok)
  {
    Heading(text, "Connectivity fulfillment");
    text.AppendLine("Extra edges / Connectivity, runs with Connectivity > 0; run count in parentheses.").AppendLine();

    var bandNames = new List<string>();
    var low = 0;
    foreach (var high in SizeBandMax)
    {
      bandNames.Add(high == int.MaxValue ? $"S{low + 1}+" : low + 1 == high ? $"S{high}" : $"S{low + 1}-{high}");
      low = high;
    }

    TableHeader(text, ["Builder", .. bandNames]);
    foreach (var group in ok.Where(r => r.Connectivity > 0).GroupBy(r => r.Builder).OrderBy(g => g.Key, StringComparer.Ordinal))
    {
      var cells = new List<string> { group.Key };
      low = 0;
      foreach (var high in SizeBandMax)
      {
        var band = group.Where(r => r.Size > low && r.Size <= high).ToList();
        cells.Add(band.Count == 0
          ? "-"
          : Format("{0:P0} ({1})", Stats.Ratio(band.Sum(r => Math.Min(r.ExtraEdges, r.Connectivity)), band.Sum(r => r.Connectivity)), band.Count));
        low = high;
      }

      TableRow(text, [.. cells]);
    }
  }

  #endregion

  #region Predicates

  /// <summary>
  /// A run that should have obstacles, but every locked passage is secret, so the ordinary
  /// level is fully open.
  /// </summary>
  internal static bool IsSecretOnly(RunRecord r) =>
    r.Difficulty >= 1 && r.Complexity >= 1 && r.Solutions > 0 && r.ConditionedEdges == r.ConditionedSecret;

  /// <summary>A run whose every obstacle has its key in the start node, next to its door.</summary>
  internal static bool IsAllKeyAtStartDoor(RunRecord r) => r.Solutions > 0 && r.KeyAtStartDoor == r.Solutions;

  #endregion
}
