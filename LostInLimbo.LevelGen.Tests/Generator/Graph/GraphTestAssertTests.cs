using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph;

/// <summary>
/// Tests the graph equality and determinism helpers of <see cref="GraphTestAssert"/>: they pass on equal graphs and on
/// stable or seed-driven outcomes, and fail otherwise.
/// </summary>
public sealed class GraphTestAssertTests
{
  /// <summary>Tests <see cref="GraphTestAssert.AssertEqualGraphs"/>.</summary>
  public sealed class AssertEqualGraphsTests
  {
    /// <summary>
    /// Two nodes joined by two passages with the same lock. Node 2 is built second and is reached from start 10, with
    /// solution 20 and also openly. Every call returns new instances with equal data.
    /// </summary>
    private static LilGraph Sample()
    {
      var condition = GraphTestCreate.Condition(20);
      return new LilGraph
      {
        Nodes =
        [
          GraphTestCreate.Node(1, GraphTestCreate.Poi(10, EnPoiType.Start), GraphTestCreate.Poi(20, EnPoiType.Solution)),
          GraphTestCreate.Node(2, GraphTestCreate.Poi(11, EnPoiType.Exit)) with
          {
            Reach = new Dictionary<Guid, List<Guid>> { [GraphTestCreate.Id(10)] = [GraphTestCreate.Id(20)] },
            OpenReach = [GraphTestCreate.Id(10)],
            BuildOrder = 1,
          },
        ],
        Edges = [GraphTestCreate.Edge(100, 1, 2, conditions: [condition]), GraphTestCreate.Edge(101, 1, 2, conditions: [condition])],
      };
    }

    [Fact]
    public void AssertEqualGraphs_SameData_Passes()
    {
      // Act/Assert: Separate instances with the same data are equal.
      GraphTestAssert.AssertEqualGraphs(Sample(), Sample());
    }

    [Theory]
    [InlineData("reach solutions")]
    [InlineData("reach start")]
    [InlineData("open reach")]
    [InlineData("build order")]
    [InlineData("style")]
    [InlineData("poi")]
    [InlineData("condition of the second passage")]
    [InlineData("node order")]
    public void AssertEqualGraphs_OneDifference_Fails(string what)
    {
      // Arrange: The sample with one thing changed.
      var actual = Sample();
      var node = actual.Nodes[1];
      switch (what)
      {
        case "reach solutions": node.Reach[GraphTestCreate.Id(10)].Clear(); break;
        case "reach start": node.Reach.Clear(); break;
        case "open reach": node.OpenReach.Clear(); break;
        case "build order": actual.Nodes[1] = node with { BuildOrder = 2 }; break;
        case "style": actual.Nodes[1] = node with { Style = node.Style with { Group = "other" } }; break;
        case "poi": node.Pois[0] = GraphTestCreate.Poi(12, EnPoiType.Exit); break;
        case "condition of the second passage": actual.Edges[1].Conditions[0] = GraphTestCreate.Condition(21); break;
        case "node order": actual.Nodes.Reverse(); break;
        default: throw new ArgumentOutOfRangeException(nameof(what), what, "No such change.");
      }

      // Act/Assert: The graphs count as different.
      Assert.ThrowsAny<XunitException>(() => GraphTestAssert.AssertEqualGraphs(Sample(), actual));
    }
  }

  /// <summary>Tests <see cref="GraphTestAssert.AssertDeterministic"/>.</summary>
  public sealed class AssertDeterministicTests
  {
    [Fact]
    public void AssertDeterministic_StableFactory_PassesAndReturnsFirstGraph()
    {
      // Arrange: A factory that records what it hands out.
      var produced = new List<LilGraph>();

      // Act: Assert over a fixed chain graph.
      var returned = GraphTestAssert.AssertDeterministic(() =>
      {
        var graph = GraphTestCreate.CreateStartExitChainGraph(4);
        produced.Add(graph);
        return graph;
      });

      // Assert: Called twice; the first graph is handed back.
      Assert.Equal(2, produced.Count);
      Assert.Same(produced[0], returned);
    }

    [Fact]
    public void AssertDeterministic_FactoryChangingBetweenCalls_Fails()
    {
      // Arrange: Each call builds a longer chain.
      var nodeCount = 3;

      // Act/Assert: The two graphs differ, so the assertion fails.
      Assert.ThrowsAny<XunitException>(() => GraphTestAssert.AssertDeterministic(() => GraphTestCreate.CreateStartExitChainGraph(nodeCount++)));
    }
  }

  /// <summary>Tests <see cref="GraphTestAssert.AssertSeedsVary"/>.</summary>
  public sealed class AssertSeedsVaryTests
  {
    [Fact]
    public void AssertSeedsVary_SeedDrivenSignature_PassesOverRequestedSeeds()
    {
      // Arrange: A signature that records the seeds it sees.
      var seeds = new List<int>();

      // Act: Three seeds from 5.
      GraphTestAssert.AssertSeedsVary(3, seed =>
      {
        seeds.Add(seed);
        return seed.ToString();
      }, firstSeed: 5);

      // Assert: Exactly the requested consecutive seeds were tried.
      Assert.Equal([5, 6, 7], seeds);
    }

    [Fact]
    public void AssertSeedsVary_ConstantSignature_Fails()
    {
      // Act/Assert: Every seed gives the same outcome.
      Assert.ThrowsAny<XunitException>(() => GraphTestAssert.AssertSeedsVary(10, _ => "same"));
    }

    [Fact]
    public void AssertSeedsVary_FewerThanTwoSeeds_Throws()
    {
      // Act/Assert: One seed cannot show variation.
      Assert.Throws<ArgumentOutOfRangeException>("seedCount", () => GraphTestAssert.AssertSeedsVary(1, seed => seed.ToString()));
    }
  }
}
