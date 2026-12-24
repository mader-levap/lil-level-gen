using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.SeedSweep.Data;
using LostInLimbo.LevelGen.SeedSweep.Export;
using LostInLimbo.LevelGen.SeedSweep.Runner;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.SeedSweep.Export;

/// <summary>Tests <see cref="GraphDumper"/>: graphs of failed runs, missing graphs and names in broken graphs.</summary>
public sealed class GraphDumperTests
{
  /// <summary>Props of every dumped run.</summary>
  private static readonly RunSpec Spec = new(0, 5, false, "sweep-0");

  [Fact]
  public void Dump_RunRejectedByValidation_ShowsGraphAndError()
  {
    // Arrange: A run whose graph is built and then rejected by validation.
    var (record, resolved, world) = SweepRunner.RunDetailed(Spec, checkDeterminism: false,
      TimeSpan.FromSeconds(SweepOptions.DefaultTimeoutSeconds), adjustConfig: config => config with { Debug = new CnfDebug { FailGraphValidation = true } });
    Assert.True(resolved is not null, "The run has no config.");

    // Act: Dump it as the harness does.
    var dump = GraphDumper.Dump(Spec, resolved, world?.Graph, record);

    // Assert: The graph is there, and so is the reason why it was rejected.
    Assert.True(!dump.Contains("No graph"), $"The graph is missing: {dump}");
    Assert.True(Lines(dump).Any(line => line.StartsWith("N0 deg ")), $"The nodes are missing: {dump}");
    Assert.True(dump.Contains("- status ValidationError: "), $"The error is missing: {dump}");
  }

  [Fact]
  public void Dump_WithoutGraph_NamesTheStatus()
  {
    // Arrange: Record of a run that ended without a world.
    var record = new RunRecord { Status = "Timeout" };

    // Act: Dump the run without a graph.
    var dump = GraphDumper.Dump(Spec, CnfLevelGeneration.Default, null, record);

    // Assert: A line names the status in place of the graph.
    Assert.True(Lines(dump).Contains("No graph: Timeout."), $"The status is missing: {dump}");
  }

  [Fact]
  public void Dump_DuplicateNodeId_NamesNodesByPosition()
  {
    // Arrange: The first and the last node share an id.
    var graph = new LilGraph { Nodes = [Node(1), Node(2), Node(1)], Edges = [Edge(1, 1, 2)] };

    // Act: Dump the graph.
    var dump = GraphDumper.Dump(Spec, CnfLevelGeneration.Default, graph, new RunRecord());

    // Assert: Three names for three nodes; the passage uses the first node with the id.
    Assert.Equal(["N0", "N1", "N2"], Lines(dump).Where(line => line.Contains(" deg ")).Select(line => line.Split(' ')[0]));
    Assert.True(Lines(dump).Contains("N0 -- N1"), $"The passage has other names: {dump}");
  }

  [Fact]
  public void Dump_DuplicateSolutionId_KeepsOtherNamesUnique()
  {
    // Arrange: The keys 20, 21, 20 and 22, so one id is used twice.
    LilNode[] nodes =
    [
      Node(1, Poi(20, EnPoiType.Solution), Poi(21, EnPoiType.Solution)),
      Node(2, Poi(20, EnPoiType.Solution), Poi(22, EnPoiType.Solution)),
    ];
    var graph = new LilGraph { Nodes = [.. nodes], Edges = [] };

    // Act: Dump the graph.
    var dump = GraphDumper.Dump(Spec, CnfLevelGeneration.Default, graph, new RunRecord());

    // Assert: The shared id keeps its first name, and no other key takes it.
    Assert.True(dump.Contains("[k0,k1]"), $"First node: {dump}");
    Assert.True(dump.Contains("[k0,k2]"), $"Second node: {dump}");
  }

  /// <summary>Lines of a dump.</summary>
  private static string[] Lines(string dump) => dump.ReplaceLineEndings("\n").Split('\n');
}
