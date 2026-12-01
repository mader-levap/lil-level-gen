using LostInLimbo.LevelGen.Data.Config.Graph;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Builders;

/// <summary>
/// Tests that hold for every finalizing graph builder: node count, connectivity consumption,
/// determinism, identifier uniqueness and beatability with secrets. Each test runs once per
/// builder; builder-specific behavior lives in the builder's own test class.
/// </summary>
public sealed class GraphBuilderCommonTests
{
  /// <summary>Every finalizing builder.</summary>
  private static readonly EnGraphBuilder[] AllBuilders = [EnGraphBuilder.Simple, EnGraphBuilder.Linear];

  /// <summary>Every finalizing builder, as theory data.</summary>
  public static TheoryData<EnGraphBuilder> Builders
  {
    get
    {
      var data = new TheoryData<EnGraphBuilder>();
      foreach (var builder in AllBuilders)
        data.Add(builder);

      return data;
    }
  }

  /// <summary>Every builder crossed with graph sizes from the smallest to a large one.</summary>
  public static TheoryData<EnGraphBuilder, int> BuildersBySize
  {
    get
    {
      var data = new TheoryData<EnGraphBuilder, int>();
      foreach (var builder in AllBuilders)
      {
        foreach (var size in new[] { 1, 2, 3, 5, 50, 100 })
          data.Add(builder, size);
      }

      return data;
    }
  }

  /// <summary>Every builder crossed with (size, connectivity) pairs whose extras fit well under the capacity.</summary>
  public static TheoryData<EnGraphBuilder, int, int> BuildersByConnectivity
  {
    get
    {
      var data = new TheoryData<EnGraphBuilder, int, int>();
      foreach (var builder in AllBuilders)
      {
        foreach (var (size, connectivity) in new[] { (10, 3), (5, 4), (20, 8), (100, 50) })
          data.Add(builder, size, connectivity);
      }

      return data;
    }
  }

  /// <summary>Tests the basic graph shape.</summary>
  public sealed class ShapeTests
  {
    [Theory]
    [MemberData(nameof(BuildersBySize), MemberType = typeof(GraphBuilderCommonTests))]
    public void Build_WithAnySize_ProducesConfiguredNodeCount(EnGraphBuilder builder, int size)
    {
      // Act: Build a graph of the given size, without the default secret node.
      var (result, graph) = GraphTestSupport.Build(builder, new CnfGraph
      {
        Size = size,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: The node count follows the size setting exactly.
      Assert.True(result.Success, $"Build failed for {builder}, size {size}.");
      Assert.Equal(size, graph.Nodes.Count);
    }

    [Theory]
    [MemberData(nameof(BuildersByConnectivity), MemberType = typeof(GraphBuilderCommonTests))]
    public void Build_WithConnectivityBelowCapacity_ConsumesAllConnectivity(EnGraphBuilder builder, int size, int connectivity)
    {
      for (var seed = 0; seed < 5; seed++)
      {
        // Act: Build a graph whose requested extras fit well under the capacity, without
        // the default secret node.
        var (result, graph) = GraphTestSupport.Build(builder, new CnfGraph
        {
          Size = size,
          Connectivity = connectivity,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed);

        // Assert: Every requested extra relationship exists on top of the spanning
        // structure and the graph stays connected.
        Assert.True(result.Success, $"Build failed for {builder}, size {size}, seed {seed}.");
        Assert.Equal(size - 1 + connectivity, graph.Edges.Count);
        GraphTestAssert.AssertBeatable(graph, $"Graph must stay connected ({builder}, size {size}, seed {seed}).");
      }
    }
  }

  /// <summary>Tests secret nodes added by the processors.</summary>
  public sealed class SecretTests
  {
    [Theory]
    [MemberData(nameof(Builders), MemberType = typeof(GraphBuilderCommonTests))]
    public void Build_WithSecrets_StillProducesBeatableGraph(EnGraphBuilder builder)
    {
      // Act: Build graphs with several seeds.
      for (var seed = 0; seed < 10; seed++)
      {
        var (_, graph) = GraphTestSupport.Build(builder, new CnfGraph { Size = 8, Connectivity = 3 }, seed);

        // Assert: The hidden node stays reachable - the secret passage is open - so the
        // beatability simulation still passes.
        GraphTestAssert.AssertBeatable(graph, $"Secret graph must stay connected ({builder}, seed {seed}).");
      }
    }
  }

  /// <summary>Tests seed dependence and identifier derivation.</summary>
  public sealed class DeterminismTests
  {
    [Theory]
    [MemberData(nameof(Builders), MemberType = typeof(GraphBuilderCommonTests))]
    public void Build_WithDifferentSeed_ProducesDifferentGraphs(EnGraphBuilder builder)
    {
      // Arrange: Same config, different seeds.
      var config = new CnfGraph { Size = 12, Connectivity = 6 };

      // Act: Build both graphs.
      var first = GraphTestSupport.Build(builder, config, seedGraph: 1);
      var second = GraphTestSupport.Build(builder, config, seedGraph: 2);

      // Assert: Node identity changes with the seed.
      Assert.NotEqual(first.Graph.Nodes[0].Id, second.Graph.Nodes[0].Id);
      Assert.NotEqual(first.Graph, second.Graph);
    }

    [Theory]
    [MemberData(nameof(Builders), MemberType = typeof(GraphBuilderCommonTests))]
    public void Build_ProducesDistinctIdentifiers(EnGraphBuilder builder)
    {
      // Act: Build a graph with many nodes and relationships.
      var (_, graph) = GraphTestSupport.Build(builder, new CnfGraph { Size = 50, Connectivity = 20 });

      // Assert: All identifiers are non-empty, unique per collection and POIs do not
      // collide with nodes - parallel passages, where a builder allows them, carry
      // distinct identifiers too.
      var nodeIds = graph.Nodes.Select(node => node.Id).ToList();
      Assert.All(nodeIds, id => Assert.NotEqual(Guid.Empty, id));
      Assert.Equal(nodeIds.Count, nodeIds.Distinct().Count());

      var edgeIds = graph.Edges.Select(edge => edge.Id).ToList();
      Assert.All(edgeIds, id => Assert.NotEqual(Guid.Empty, id));
      Assert.Equal(edgeIds.Count, edgeIds.Distinct().Count());

      var poiIds = graph.Nodes.SelectMany(node => node.Pois).Select(poi => poi.Id).ToList();
      Assert.All(poiIds, id => Assert.NotEqual(Guid.Empty, id));
      Assert.Equal(poiIds.Count, poiIds.Distinct().Count());
      Assert.DoesNotContain(poiIds[0], nodeIds);
      Assert.DoesNotContain(poiIds[1], nodeIds);
    }
  }
}
