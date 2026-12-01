using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Config.Graph.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Prepass;
using LostInLimbo.LevelGen.Tests.Data.Status;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph;

/// <summary>
/// Tests graph generation dispatch: builder contract and the built graph shapes per builder.
/// </summary>
public sealed class GraphGeneratorTests
{
  [Fact]
  public void Execute_WithLinearBuilder_ReturnsTrueAndProducesChainGraph()
  {
    // Arrange: Generator for the Linear builder with a small configured graph.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.Linear, CnfLinear = CnfGraphBuilderLinear.Default }, Size = 4, Connectivity = 2 },
    };
    var prepass = new PrepData { SeedGraph = 42 };
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The graph holds the configured number of nodes plus the one secret node of
    // the processor pass, the chain skeleton on top of which every requested extra
    // relationship was placed plus the secret relationship, and start/exit POIs.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.Empty(result.Result.Issues);
    Assert.Equal(4 + 1, world.Graph.Nodes.Count);
    Assert.Equal(3 + 2 + 1, world.Graph.Edges.Count);
    Assert.Contains(world.Graph.Nodes, node => node.Pois.Any(poi => poi.Type == EnPoiType.Start));
    Assert.Contains(world.Graph.Nodes, node => node.Pois.Any(poi => poi.Type == EnPoiType.Exit));
  }

  [Fact]
  public void Execute_WithSimpleBuilder_ReturnsTrueAndProducesConfiguredGraph()
  {
    // Arrange: Generator for the Simple builder with a small configured graph.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.Simple, CnfSimple = CnfGraphBuilderSimple.Default }, Size = 5, Connectivity = 3 },
    };
    var prepass = new PrepData { SeedGraph = 42 };
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The graph holds the configured number of nodes plus the one secret node of
    // the processor pass, a start and an exit POI.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.Empty(result.Result.Issues);
    Assert.Equal(5 + 1, world.Graph.Nodes.Count);
    Assert.Contains(world.Graph.Nodes, node => node.Pois.Any(poi => poi.Type == EnPoiType.Start));
    Assert.Contains(world.Graph.Nodes, node => node.Pois.Any(poi => poi.Type == EnPoiType.Exit));
  }

  [Fact]
  public void Execute_WithOneNodeBuilder_ReturnsTrueAndProducesSingleNodeGraph()
  {
    // Arrange: Generator for the OneNode builder over a fresh world.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.OneNode } },
    };
    var prepass = new PrepData();
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The graph holds one node with start and exit POI and no edges.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.Empty(result.Result.Issues);
    var node = Assert.Single(world.Graph.Nodes);
    Assert.Equal(2, node.Pois.Count);
    Assert.Contains(node.Pois, poi => poi.Type == EnPoiType.Start);
    Assert.Contains(node.Pois, poi => poi.Type == EnPoiType.Exit);
    Assert.Empty(world.Graph.Edges);
  }

  [Fact]
  public void Execute_WithFailGraphBuildDebug_ReturnsBuildFailedWithReason()
  {
    // Arrange: Generator whose debug hook fails the build before anything is written.
    var config = CnfLevelGeneration.Default with
    {
      Debug = new CnfDebug { FailGraphBuild = true },
    };
    var prepass = new PrepData { SeedGraph = 42 };
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The build failure is reported as such, carrying the builder's reason, so the
    // caller can tell it apart from a validation failure.
    Assert.Equal(EnGenerationOutcome.BuildFailed, result.Outcome);
    IssueAssert.SingleError(result.Result, EnIssueCode.DebugFailure, "Deliberate failure at the very start.");
  }

  [Fact]
  public void Execute_WithFailGraphValidationDebug_ReturnsValidationFailedWithReason()
  {
    // Arrange: Generator whose debug hook fails validation after a successful build.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.OneNode } },
      Debug = new CnfDebug { FailGraphValidation = true },
    };
    var prepass = new PrepData();
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The build succeeded and the deliberate validation failure is reported as such.
    Assert.Equal(EnGenerationOutcome.ValidationFailed, result.Outcome);
    IssueAssert.SingleError(result.Result, EnIssueCode.DebugFailure, "Deliberate validation failure.");
    Assert.Single(world.Graph.Nodes);
  }

  [Fact]
  public void Execute_WithWarnGraphValidationDebug_ReturnsSuccessWithWarning()
  {
    // Arrange: Generator whose debug hook adds a warning to a successful validation.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.OneNode }, ValidatorOpts = CnfValidGraphOpt.DefEnabled },
      Debug = new CnfDebug { WarnGraphValidation = true },
    };
    var generator = new GraphGenerator(config, new PrepData(), new LilWorld());

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The warning does not fail the run and is carried by the result.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.True(result.Result.Success);
    var issue = Assert.Single(result.Result.Issues);
    Assert.Equal(EnIssueSeverity.Warning, issue.Severity);
    Assert.Equal(EnIssueCode.DebugWarning, issue.Code);
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Execute_WithBrokenGraph_ValidatesOnlyWhenEnabled(bool enabled)
  {
    // Arrange: OneNode generator whose test hook breaks the built graph (removes its start and exit POIs).
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph
      {
        GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.OneNode },
        ValidatorOpts = CnfValidGraphOpt.Default with { Enabled = enabled },
      },
    };
    var world = new LilWorld();
    var generator = new GraphGenerator(config, new PrepData(), world)
    {
      AfterBuildHook = () => world.Graph.Nodes[0].Pois.Clear(),
    };

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: Enabled is the generator's switch: off skips validation, on reports the broken graph.
    var expected = enabled ? EnGenerationOutcome.ValidationFailed : EnGenerationOutcome.Success;
    Assert.Equal(expected, result.Outcome);
    Assert.Equal(!enabled, result.Result.Success);
  }

  [Fact]
  public void Execute_WithValidationEnabled_ReturnsSuccessForValidGraph()
  {
    // Arrange: Generator running the real validator over a graph the builder produces.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.OneNode }, ValidatorOpts = CnfValidGraphOpt.DefEnabled },
    };
    var prepass = new PrepData();
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The built graph passes validation, so the run succeeds without a reason.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    Assert.Empty(result.Result.Issues);
  }

  [Fact]
  public void Execute_WithOneNodeBuilder_PopulatesReachWithEmptyRequirement()
  {
    // Arrange: Generator for the OneNode builder over a fresh world.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.OneNode } },
    };
    var prepass = new PrepData();
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The single node reaches itself from its start without meeting any condition,
    // so the metadata pass ran before validation with an empty requirement list.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    var node = Assert.Single(world.Graph.Nodes);
    var startPoi = Assert.Single(node.Pois.Where(poi => poi.Type == EnPoiType.Start));
    Assert.True(node.Reach.ContainsKey(startPoi.Id));
    Assert.Empty(node.Reach[startPoi.Id]);
  }

  [Fact]
  public void Execute_WithLinearBuilderAndComplexity_PopulatesReachOnEveryNode()
  {
    // Arrange: Linear builder with complexity, so the graph gains guarded passages.
    var config = CnfLevelGeneration.Default with
    {
      Graph = new CnfGraph { GraphBuilder = CnfGraphBuilder.Default with { Builder = EnGraphBuilder.Linear, CnfLinear = CnfGraphBuilderLinear.Default }, Size = 5, Connectivity = 1, Complexity = 3 },
    };
    var prepass = new PrepData { SeedGraph = 42 };
    var world = new LilWorld();
    var generator = new GraphGenerator(config, prepass, world);

    // Act: Run graph generation.
    var result = generator.Execute();

    // Assert: The run succeeded and every node carries reach metadata keyed by the start
    // POI - all Linear nodes are reachable from the start, secrets included.
    Assert.Equal(EnGenerationOutcome.Success, result.Outcome);
    var startPoi = Assert.Single(
      world.Graph.Nodes.SelectMany(node => node.Pois).Where(poi => poi.Type == EnPoiType.Start));
    Assert.All(
      world.Graph.Nodes,
      node => Assert.True(node.Reach.ContainsKey(startPoi.Id), $"Node {node.Id} has no reach entry."));

    // Assert: The complexity obstacles guard at least one node behind a condition, so at
    // least one required list is non-empty.
    Assert.Contains(world.Graph.Nodes, node => node.Reach[startPoi.Id].Count > 0);
  }
}
