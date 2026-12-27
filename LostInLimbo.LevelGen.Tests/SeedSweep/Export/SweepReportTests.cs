using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Export;
using LostInLimbo.LevelGen.SeedSweep.Runner;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Export;

/// <summary>Tests <see cref="SweepReport"/>: Markdown reports (main, graph, map), CSV, options file and error grouping.</summary>
public sealed class SweepReportTests
{
  /// <summary>Tiny sweep: three runs at difficulty 5, no determinism reruns, two warm-up runs.</summary>
  private static readonly SweepOptions TinySweep = new()
  {
    Runs = 3,
    DifficultyMin = 5,
    DifficultyMax = 5,
    DeterminismEvery = 0,
    Parallelism = 1,
    WarmupRuns = 2,
  };

  [Fact]
  public void BuildReportsAndCsv_TinySweep_ContainSectionsAndRows()
  {
    // Arrange: Tiny sweep results.
    var result = SweepRunner.RunAll(TinySweep);

    // Act: Build all outputs.
    var reports = SweepReport.BuildReports(result, TimeSpan.FromSeconds(1), "--runs 3");
    var report = reports.Main;
    var csv = SweepReport.BuildCsv(result.Records);

    // Assert: Main report sections present, linking the graph and map reports.
    Assert.StartsWith("# Seed sweep report", report);
    Assert.Contains("## Errors (by kind)", report);
    Assert.Contains("## Warnings (count of runs)", report);
    Assert.Contains("- Status: Finished=3", report);
    Assert.Contains("- Reports: [graphs](report_graph.md), [maps](report_map.md)", report);

    // Assert: Graph sections in the graph report only; the map report exists.
    Assert.StartsWith("# Seed sweep report: graphs", reports.Graph);
    Assert.Contains("| D | n | Size |", reports.Graph);
    Assert.Contains("| D | Runs | Hits | Share |", reports.Graph);
    Assert.Matches(@"\| 5 \| 3 \| \d \| \d+ % \|", reports.Graph);
    Assert.DoesNotContain("| D | n | Size |", report);
    Assert.True(reports.Map is not null && reports.Map.Contains("## Map (means)"), "The full sweep should have a map report.");
    Assert.True(reports.Map!.Contains("- Builders: Placeholder=3"), "The map report should count the placeholder map builder.");

    // Assert: CSV has a header plus one row per run; timing in the main report.
    var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    Assert.Equal(4, lines.Length);
    Assert.StartsWith("Index,Difficulty,", lines[0]);
    Assert.EndsWith(",Issues,Warnings", lines[0]);
    Assert.Contains(",GenerationMs,WallMs,", lines[0]);
    Assert.Contains("## Timing", report);
    Assert.Contains("| Generation |", report);
    Assert.Contains("Slowest runs (generation time):", report);
    Assert.Contains("| Run | Seed | Generation (ms) | Wall (ms) | Comment |", report);
    Assert.Contains(",ThreadRunOrdinal,JitMethods,GcGeneration,AllocatedKb,Executions,", lines[0]);
    Assert.True(report.Contains("| Allocated (KB) | Mean | Median | p99 | Max |"), "The timing section should have the allocation table.");
    Assert.True(report.Contains("| Generation run |"), "The allocation table should have its row.");
    Assert.Contains("Measured after 2 untimed warm-up runs", report);
    Assert.False(report.Contains("| Executions per run |"), "All runs use one execution, so no executions table.");
  }

  [Fact]
  public void BuildReports_StepRuns_ListExecutionsPerRun()
  {
    // Arrange: Tiny sweep driven step by step, without warm-up.
    var result = SweepRunner.RunAll(TinySweep with { RunKind = EnRunKind.Step, WarmupRuns = 0 });

    // Act: Build the main report.
    var report = SweepReport.BuildReports(result, TimeSpan.FromSeconds(1), "--run-kind step").Main;

    // Assert: Timing has the executions table.
    Assert.True(report.Contains("| Executions per run |"), "Step runs should list executions per run.");
    Assert.True(report.Contains("Step-by-step runs"), "Step runs should explain what the timing covers.");
  }

  [Fact]
  public void BuildOptions_DumpOptions_ListsCommandLineAndDumpTargets()
  {
    // Arrange: Dump of two runs.
    var options = new SweepOptions { Command = EnSweepCommand.Dump, DumpIndices = [924, 967] };

    // Act: Build the options file.
    var text = SweepReport.BuildOptions(options, "dump 924 967", "lib.dll");

    // Assert: Markdown with command line and dump indices.
    Assert.StartsWith("# Seed sweep options", text);
    Assert.Contains("dotnet run --project LostInLimbo.LevelGen.SeedSweep -c Release -- dump 924 967 --difficulty 0-20", text);
    Assert.Contains("- Command line as typed: `dump 924 967`", text);
    Assert.Contains("| Dump indices | 924 967 |", text);
    Assert.Contains("| Warm-up runs | 420 |", text);
    Assert.Contains("| End at phase | all |", text);
  }

  [Fact]
  public void BuildOptions_Table_ListsOnlyOptionsOfTheCommand()
  {
    // Arrange: The rows a dump doesn't use, and one set of options per command.
    string[] sweepRows = ["| Runs |", "| Start index |", "| Determinism every |"];
    const string prefixRow = "| Seed prefix |";
    var dumpIndex = new SweepOptions { Command = EnSweepCommand.Dump, DumpIndices = [924] };
    var dumpSeed = new SweepOptions { Command = EnSweepCommand.Dump, DumpTextSeed = "148" };

    // Act: Build the options files.
    var sweep = SweepReport.BuildOptions(new SweepOptions(), "", "lib.dll");
    var ofIndex = SweepReport.BuildOptions(dumpIndex, "dump 924", "lib.dll");
    var ofSeed = SweepReport.BuildOptions(dumpSeed, "dump --text-seed 148", "lib.dll");

    // Assert: A sweep lists them all, a dump none; the prefix is left out only for a text seed.
    Assert.All(sweepRows, row => Assert.True(sweep.Contains(row), $"The sweep lacks {row}"));
    Assert.All(sweepRows, row => Assert.False(ofIndex.Contains(row) || ofSeed.Contains(row), $"A dump lists {row}"));
    Assert.True(sweep.Contains(prefixRow) && ofIndex.Contains(prefixRow), "The seed prefix is missing where it is used.");
    Assert.False(ofSeed.Contains(prefixRow), "The dump of a text seed lists a seed prefix.");
  }

  [Fact]
  public void BuildOptions_WithEndAtPhase_ListsPhase()
  {
    // Arrange: Sweep that stops after the graph phase.
    var options = new SweepOptions { EndAtPhase = EnPhase.Graph };

    // Act: Build the options file.
    var text = SweepReport.BuildOptions(options, "--end-at-phase graph", "lib.dll");

    // Assert: Phase in the table and in the reproduce command.
    Assert.Contains("| End at phase | Graph |", text);
    Assert.Contains("--end-at-phase graph", text);
  }

  [Fact]
  public void BuildOptions_ListsCatalog()
  {
    // Act: Build the options files without and with a catalog folder.
    var debug = SweepReport.BuildOptions(new SweepOptions(), "", "lib.dll");
    var own = SweepReport.BuildOptions(new SweepOptions { CatalogFolder = "themes" }, "--catalog themes", "lib.dll");

    // Assert: In the table, and in the reproduce command when there is a folder.
    Assert.Contains("| Catalog | (debug catalog) |", debug);
    Assert.DoesNotContain("--catalog", debug);
    Assert.Contains("| Catalog | `themes` |", own);
    Assert.Contains("--run-kind all --catalog themes", own);
  }

  [Fact]
  public void BuildOptions_ListsStartBuilder()
  {
    // Act: Build the options files without and with a start builder.
    var usual = SweepReport.BuildOptions(new SweepOptions(), "", "lib.dll");
    var own = SweepReport.BuildOptions(new SweepOptions { StartBuilder = "test" }, "--start test", "lib.dll");

    // Assert: In the table, and in the reproduce command when one is named.
    Assert.Contains("| Start builder | (default) |", usual);
    Assert.DoesNotContain("--start ", usual);
    Assert.Contains("| Start builder | `test` |", own);
    Assert.Contains("--run-kind all --start test", own);
  }

  [Fact]
  public void BuildOptions_WithRunKind_ListsRunKind()
  {
    // Arrange: Sweep driven step by step.
    var options = new SweepOptions { RunKind = EnRunKind.Step };

    // Act: Build the options file.
    var text = SweepReport.BuildOptions(options, "--run-kind step", "lib.dll");

    // Assert: Run kind in the table and in the reproduce command.
    Assert.Contains("| Run kind | Step |", text);
    Assert.Contains("--run-kind step", text);
  }

  [Fact]
  public void BuildOptions_CustomOutputRoot_OmittedFromReproduceCommandOnly()
  {
    // Arrange: Sweep typed with a custom output root.
    var options = new SweepOptions { Runs = 100, OutputRoot = "C:\\results" };

    // Act: Build the options file.
    var text = SweepReport.BuildOptions(options, "--runs 100 --out C:\\results", "lib.dll");

    // Assert: Reproduce command has no --out; typed command line and table still show it.
    var reproduce = text.Split('\n').Single(line => line.StartsWith("dotnet run ", StringComparison.Ordinal));
    Assert.DoesNotContain("--out", reproduce);
    Assert.Contains("- Command line as typed: `--runs 100 --out C:\\results`", text);
    Assert.Contains("| Output root | C:\\results |", text);
  }

  [Fact]
  public void BuildReportAndCsv_RunsWithWarnings_ListWarningsWithoutCountingErrors()
  {
    // Arrange: Two runs warning the same kind (one twice), one clean run.
    var first = Run(1, 0.2);
    first.Warn("validator: DebugWarning: Deliberate validation warning.");
    first.Warn("validator: DebugWarning: Deliberate validation warning.");
    var second = Run(2, 0.2);
    second.Warn("validator: DebugWarning: Deliberate validation warning.");
    var result = new SweepResult([first, second, Run(3, 0.2)], []);

    // Act: Build both outputs.
    var report = SweepReport.BuildReports(result, TimeSpan.FromSeconds(1), "--runs 3").Main;
    var csv = SweepReport.BuildCsv(result.Records);

    // Assert: The warning kind counts runs (2), not warnings (3); errors stay empty.
    Assert.Contains("| 2 | `validator: DebugWarning: Deliberate validation warning.` |", report);
    Assert.Contains("## Errors (by kind)" + Environment.NewLine + Environment.NewLine + "None.", report);
    var lines = csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
    Assert.EndsWith(",\"\",\"validator: DebugWarning: Deliberate validation warning.\"", lines[2]);
  }

  [Fact]
  public void BuildCsv_Header_OmitsGetOnlyHasErrors()
  {
    // Arrange: One run with an error.
    var record = Run(1, 0.2);
    record.Error("deliberate");

    // Act: Build the CSV.
    var header = SweepReport.BuildCsv([record]).Split(Environment.NewLine)[0];

    // Assert: The derived HasErrors flag is not a column; Issues still is.
    Assert.DoesNotContain("HasErrors", header);
    Assert.Contains("Issues", header);
  }

  /// <summary>Reads CSV text: rows of fields, with quoted fields, doubled quotes and line breaks inside quotes.</summary>
  private static List<List<string>> ReadCsv(string csv)
  {
    var rows = new List<List<string>> { new() };
    var field = new System.Text.StringBuilder();
    var quoted = false;
    for (var i = 0; i < csv.Length; i++)
    {
      var ch = csv[i];
      if (quoted)
      {
        if (ch != '"') field.Append(ch);
        else if (i + 1 < csv.Length && csv[i + 1] == '"') field.Append(csv[++i]);
        else quoted = false;
      }
      else if (ch == '"') quoted = true;
      else if (ch is ',' or '\n')
      {
        rows[^1].Add(field.ToString());
        field.Clear();
        if (ch == '\n') rows.Add([]);
      }
      else if (ch != '\r') field.Append(ch);
    }

    rows.RemoveAt(rows.Count - 1); // the text ends with a line break
    return rows;
  }

  [Theory]
  [InlineData("a,b-1")]
  [InlineData("say \"hi\"-1")]
  [InlineData("two\nlines-1")]
  [InlineData("two\rlines-1")]
  [InlineData("plain-1")]
  public void BuildCsv_SpecialCharactersInSeed_KeepColumnsAndSeed(string seed)
  {
    // Arrange: A run with the seed, then an ordinary one.
    var record = Run(1, 0.2);
    record.Seed = seed;

    // Act: Build the CSV and read it back.
    var rows = ReadCsv(SweepReport.BuildCsv([record, Run(2, 0.2)]));

    // Assert: Two data rows as wide as the header, with the seed unchanged.
    Assert.True(rows.Count == 3, $"Rows: {rows.Count}.");
    Assert.True(rows.All(row => row.Count == rows[0].Count), $"Columns: {string.Join(", ", rows.Select(row => row.Count))}.");
    var read = rows[1][rows[0].IndexOf("Seed")];
    Assert.True(read == seed, $"Seed read back: '{read}'.");
  }

  [Fact]
  public void BuildCsv_OrdinarySeed_IsNotQuoted()
  {
    // Arrange: A run with a plain seed.
    var record = Run(1, 0.2);
    record.Seed = "sweep-1";

    // Act: Build the CSV.
    var csv = SweepReport.BuildCsv([record]);

    // Assert: Quotes appear only where they are needed.
    Assert.True(csv.Contains(",sweep-1,"), $"CSV: {csv}");
  }

  [Theory]
  [InlineData("\r\n")]
  [InlineData("\n")]
  [InlineData("\r")]
  public void BuildReports_LineBreakInError_StaysInOneTableRow(string lineBreak)
  {
    // Arrange: .NET puts the actual value of a bad argument on a second line of the message.
    var record = Run(1, 0.2);
    record.Error($"exception: out of range{lineBreak}Actual value");

    // Act: Build the main report.
    var report = SweepReport.BuildReports(new SweepResult([record], []), TimeSpan.FromSeconds(1), "").Main;

    // Assert: One row holds the whole message.
    Assert.True(report.Contains("| 1 | `exception: out of range Actual value` |"), report);
  }

  #region Report split

  [Fact]
  public void BuildReports_MainReport_HoldsNoGraphOrMapSection()
  {
    // Arrange: Two generated runs with a map.
    var (first, second) = MapRuns();

    // Act: Build the reports.
    var reports = SweepReport.BuildReports(new SweepResult([first, second], []), TimeSpan.FromSeconds(1), "--runs 2");

    // Assert: Main has its sections and none of the others.
    foreach (var section in new[] { "## Errors (by kind)", "## Warnings (count of runs)", "## Timing" })
      Assert.True(reports.Main.Contains(section), $"Main report lacks {section}.");
    foreach (var section in new[] { "## Per difficulty (means)", "## Shortfalls / suspicious", "## By builder", "## Connectivity fulfillment", "## Map (means)",
      "- Builders:" })
      Assert.False(reports.Main.Contains(section), $"Main report holds {section}.");
  }

  [Fact]
  public void BuildReports_GraphReport_HoldsGraphSectionsOnly()
  {
    // Arrange: Two generated runs with a map.
    var (first, second) = MapRuns();

    // Act: Build the reports.
    var graph = SweepReport.BuildReports(new SweepResult([first, second], []), TimeSpan.FromSeconds(1), "--runs 2").Graph;

    // Assert: Own header and graph sections; no main or map section.
    Assert.StartsWith("# Seed sweep report: graphs", graph);
    Assert.Contains("- Command line: `--runs 2`", graph);
    Assert.Contains("- Builders: Simple=2", graph);
    foreach (var section in new[] { "## Per difficulty (means)", "## Shortfalls / suspicious", "## By builder", "## Connectivity fulfillment" })
      Assert.True(graph.Contains(section), $"Graph report lacks {section}.");
    foreach (var section in new[] { "## Errors (by kind)", "## Timing", "## Map (means)", "| SizeX |" })
      Assert.False(graph.Contains(section), $"Graph report holds {section}.");
  }

  [Fact]
  public void BuildReports_MapReport_HoldsMeansPerDifficultyAndShortfalls()
  {
    // Arrange: Two runs at difficulty 0 with 3 and 5 areas, one at difficulty 1 with 3.
    var (first, second) = MapRuns();
    var third = Run(3, 0.2);
    third.Difficulty = 1;
    SetMap(third, sizes: (4, 4, 2), spaces: 1, areas: 3, chunks: 1, cells: 32, use: (40, 9, 9), entities: 2, pieces: 50);
    third.MarkGenerated();

    // Act: Build the reports.
    var map = SweepReport.BuildReports(new SweepResult([first, second, third], []), TimeSpan.FromSeconds(1), "").Map;

    // Assert: Own header; map means; per-difficulty means; the areas check counting the two 3-area maps, not the 5-area one.
    Assert.True(map is not null, "Runs with a map should give a map report.");
    Assert.StartsWith("# Seed sweep report: maps", map);
    Assert.Contains("- Builders: Placeholder=3", map);
    Assert.Contains("| 3 | 3.7 | 6.7 | 90.0 | 50-120 |", map);
    Assert.Contains("| D | n | SizeX | SizeY | SizeZ | Spaces | Areas | Chunks | Cells (owned) | Cells (in use) | Surface (all) | Surface (walkable) |", map);
    Assert.Contains("| 0 | 2 | 10.0 | 9.0 | 6.0 | 1.0 | 4.0 | 1.5 | 450.0 | 150.0 | 47.0 | 35.0 |", map);
    Assert.Contains("| 1 | 1 | 4.0 | 4.0 | 2.0 | 1.0 | 3.0 | 1.0 | 32.0 | 40.0 | 9.0 | 9.0 |", map);
    Assert.Contains($"| 2 | areas < {SweepReport.MinExpectedMapAreas} | {first.Label}; {third.Label} |", map);
  }

  [Fact]
  public void BuildReports_MapReport_CountsWhatBuildersGaveUp()
  {
    // Arrange: One run with three fixtures left out and a portal, one with a single fixture.
    var (first, second) = MapRuns();
    (first.FixturesLeftOut, first.PortalFallbacks, second.FixturesLeftOut) = (1, 1, 3);

    // Act: Build the reports.
    var map = SweepReport.BuildReports(new SweepResult([first, second], []), TimeSpan.FromSeconds(1), "").Map;

    // Assert: Runs, total and maximum, the worst run first; a line of zeros where nothing was given up.
    Assert.Contains("## Given up by builders", map);
    Assert.Contains($"| fixtures left out | 2 | 4 | 3 | {second.Label}; {first.Label} |", map);
    Assert.Contains("| graph fallbacks | 0 | 0 | 0 |", map);
    Assert.Contains($"| portal fallbacks | 1 | 1 | 1 | {first.Label} |", map);
  }

  [Fact]
  public void BuildReports_NoMapAnalyzed_NoMapReport()
  {
    // Arrange: One generated run without a map (stopped after the graph).
    var record = Run(1, 0.2);
    record.MarkGenerated();

    // Act: Build the reports.
    var reports = SweepReport.BuildReports(new SweepResult([record], []), TimeSpan.FromSeconds(1), "");

    // Assert: No map report; the main report says so.
    Assert.True(reports.Map is null, "A sweep without maps should have no map report.");
    Assert.Contains("- Reports: [graphs](report_graph.md), maps: none (no map analyzed)", reports.Main);
  }

  [Fact]
  public void BuildCsv_MapMetrics_AreColumnsInOrder()
  {
    // Arrange: Two runs with a map.
    var (first, second) = MapRuns();

    // Act: Build the CSV.
    var header = SweepReport.BuildCsv([first, second]).Split(Environment.NewLine)[0];

    // Assert: The map columns, sizes first.
    Assert.Contains(",Builder,MapBuilder,", header);
    Assert.Contains("MapSizeX,MapSizeY,MapSizeZ,MapSpaces,MapAreas,MapChunks,MapCellsOwned,MapCellsInUse,MapSurface,MapSurfaceWalkable,MapEntities,MapPieces,"
      + "FixturesLeftOut,GraphFallbacks,PortalFallbacks", header);
  }

  /// <summary>Two generated runs at difficulty 0 with a map: 3 areas (suspicious) and 5 areas (exactly the threshold, not suspicious).</summary>
  private static (RunRecord First, RunRecord Second) MapRuns()
  {
    var first = Run(1, 0.2);
    var second = Run(2, 0.2);
    SetMap(first, sizes: (10, 10, 6), spaces: 1, areas: 3, chunks: 1, cells: 600, use: (200, 64, 50), entities: 8, pieces: 100);
    SetMap(second, sizes: (10, 8, 6), spaces: 1, areas: 5, chunks: 2, cells: 300, use: (100, 30, 20), entities: 10, pieces: 120);
    first.MarkGenerated();
    second.MarkGenerated();
    return (first, second);
  }

  /// <summary>Sets the map metrics of a record.</summary>
  private static void SetMap(RunRecord record, (int X, int Y, int Z) sizes, int spaces, int areas, int chunks, int cells,
    (int InUse, int Surface, int Walkable) use, int entities, int pieces)
  {
    (record.MapSizeX, record.MapSizeY, record.MapSizeZ) = sizes;
    (record.MapSpaces, record.MapAreas, record.MapChunks, record.MapCellsOwned) = (spaces, areas, chunks, cells);
    (record.MapCellsInUse, record.MapSurface, record.MapSurfaceWalkable) = use;
    (record.MapEntities, record.MapPieces) = (entities, pieces);
    record.MapBuilder = "Placeholder";
  }

  #endregion

  #region Slow-run comments

  /// <summary>Clean, analyzed run: not first on its thread, no JIT, no GC.</summary>
  private static RunRecord Run(int index, double generationMs, string builder = "Simple", int size = 10)
  {
    var record = new RunRecord
    {
      Index = index,
      Builder = builder,
      Size = size,
      Status = "Finished",
      GenerationMs = generationMs,
      ThreadRunOrdinal = 2,
      JitMethods = 0,
      GcGeneration = -1,
    };
    record.MarkGenerated();
    return record;
  }

  /// <summary>Peer group of <paramref name="count"/> runs, each 0.2 ms, plus <paramref name="extra"/>.</summary>
  private static PeerMedians Peers(int count, params RunRecord[] extra) =>
    PeerMedians.From(Enumerable.Range(100, count).Select(i => Run(i, 0.2)).Concat(extra));

  [Fact]
  public void SlowRunComment_FirstRunOnThread_ReportsWorkerThreadArtifact()
  {
    // Arrange: First run on its thread, no peers.
    var run = Run(1, 3.0);
    run.ThreadRunOrdinal = 1;

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(0));

    // Assert: Thread reason.
    Assert.Equal("Likely artifact of worker thread's first run.", comment);
  }

  [Fact]
  public void SlowRunComment_JitDuringRun_ReportsMethodCount()
  {
    // Arrange: JIT activity, no peers.
    var run = Run(1, 3.0);
    run.JitMethods = 12;

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(0));

    // Assert: JIT reason with count.
    Assert.Equal("JIT compiled 12 method(s) during the run.", comment);
  }

  [Fact]
  public void SlowRunComment_GcDuringRun_ReportsGeneration()
  {
    // Arrange: Gen 2 collection, no peers.
    var run = Run(1, 3.0);
    run.GcGeneration = 2;

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(0));

    // Assert: GC reason.
    Assert.Equal("Garbage collection (gen 2) during the run.", comment);
  }

  [Fact]
  public void SlowRunComment_SeveralReasons_JoinsInFixedOrder()
  {
    // Arrange: All three artifacts, no peers.
    var run = Run(1, 3.0);
    run.ThreadRunOrdinal = 1;
    run.JitMethods = 3;
    run.GcGeneration = 0;

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(0));

    // Assert: Thread, JIT, GC.
    Assert.Equal(
      "Likely artifact of worker thread's first run. JIT compiled 3 method(s) during the run. Garbage collection (gen 0) during the run.",
      comment);
  }

  [Fact]
  public void SlowRunComment_WithinFactorOfPeers_ReportsHeavyLevel()
  {
    // Arrange: 0.5 ms against a 0.2 ms median of 10 peers.
    var run = Run(1, 0.5);

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(10, run));

    // Assert: Explained by level size.
    Assert.Equal("Consistent with level size (2.5x median of Simple S10).", comment);
  }

  [Fact]
  public void SlowRunComment_FarAboveUnexplained_ReportsOutlierWithDump()
  {
    // Arrange: 2 ms against a 0.2 ms median, no artifact.
    var run = Run(1250, 2.0);

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(10, run));

    // Assert: Outlier hint with the dump command.
    Assert.Equal("Outlier: 10x median of Simple S10; re-check with `dump 1250`.", comment);
  }

  [Fact]
  public void SlowRunComment_FarAboveWithArtifact_ReportsArtifactOnly()
  {
    // Arrange: Outlier that also had JIT activity.
    var run = Run(1, 2.0);
    run.JitMethods = 4;

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(10, run));

    // Assert: The artifact explains it; no outlier hint.
    Assert.Equal("JIT compiled 4 method(s) during the run.", comment);
  }

  [Fact]
  public void SlowRunComment_SmallPeerGroupAndNoArtifact_ReturnsDash()
  {
    // Arrange: Only 2 peers besides the run itself.
    var run = Run(1, 2.0);

    // Act: Comment.
    var comment = SweepReport.SlowRunComment(run, Peers(2, run));

    // Assert: Nothing to say.
    Assert.Equal("-", comment);
  }

  [Fact]
  public void SlowRunComment_CleanRunWithoutPeers_ReturnsDash()
  {
    // Act: Comment on a clean run with no peer data.
    var comment = SweepReport.SlowRunComment(Run(1, 2.0), Peers(0));

    // Assert: Nothing to say.
    Assert.Equal("-", comment);
  }

  #endregion

  [Fact]
  public void ErrorKind_ReplacesDigits()
  {
    // Act: Group a numbered message.
    var kind = SweepReport.ErrorKind("node degree 4 > MaxEdges 3");

    // Assert: Digits masked.
    Assert.Equal("node degree # > MaxEdges #", kind);
  }

  [Theory]
  [InlineData("", "(defaults)")]
  [InlineData("--runs 3", "--runs 3")]
  public void DisplayCommandLine_EmptyShowsDefaults(string commandLine, string expected)
  {
    // Act/Assert: Nothing typed reads as "(defaults)"; anything else is shown as typed.
    Assert.Equal(expected, SweepReport.DisplayCommandLine(commandLine));
  }

  [Fact]
  public void BuildReport_RepeatedErrorKindInOneRun_CountsEveryOccurrence()
  {
    // Arrange: One run with the same error kind twice, another with it once.
    var first = Run(1, 0.2);
    first.Error("broken node 1");
    first.Error("broken node 2");
    var second = Run(2, 0.2);
    second.Error("broken node 3");
    var result = new SweepResult([first, second], []);

    // Act: Build the report.
    var report = SweepReport.BuildReports(result, TimeSpan.FromSeconds(1), "").Main;

    // Assert: Errors count occurrences (3, the first run listed twice), unlike warnings, which count runs.
    Assert.Contains("2 run(s) with errors, 3 error(s).", report);
    Assert.Contains("| 3 | `broken node #` | #1 d0 Simple S10 ; #1 d0 Simple S10 ; #2 d0 Simple S10  |", report);
  }
}
