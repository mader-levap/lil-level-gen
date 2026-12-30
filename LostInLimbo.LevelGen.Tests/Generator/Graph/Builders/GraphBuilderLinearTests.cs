using LostInLimbo.LevelGen.Tests.Helpers;
using LostInLimbo.LevelGen.Api.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Builder;
using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Builders;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Builders;

/// <summary>
/// Tests <see cref="GraphBuilderLinear"/>: chain shape, start/exit placement, the
/// extra-relationships pass (caps, skip window, weighting), the obstacle pass (conditions,
/// solution placement, saturation), soft-constraint behavior, determinism and beatability.
/// </summary>
/// <remarks>
/// The builder must succeed for any validated config: size, connectivity and complexity are
/// soft constraints, so most tests assert shape outcomes rather than failure modes. Parallel
/// passages (skeleton plus one extra between an adjacent pair) are legal here, so edge
/// assertions pass <c>allowDuplicates: true</c> and apply pair-count rules of their own.
/// </remarks>
public sealed class GraphBuilderLinearTests
{
  /// <summary>Cap of the extra-relationships phase per direction.</summary>
  private static readonly int MaxExtraDegree = CnfGraphBuilderLinear.Default.MaxExtraDegree;

  /// <summary>Hard cap of relationships per node, set on every node by the builder.</summary>
  private static readonly int MaxEdges = CnfGraphBuilderLinear.Default.MaxEdges;

  /// <summary>Nodes an extra relationship may skip.</summary>
  private static readonly int MaxSkipDistance = CnfGraphBuilderLinear.Default.MaxSkipDistance;

  /// <summary>Conditions one relationship can carry.</summary>
  private static readonly int MaxConditionPerRel = CnfGraphBuilderLinear.Default.MaxConditionPerRel;

  /// <summary>Nodes a solution may sit away from its guarded passage.</summary>
  private static readonly int MaxConditionDistance = CnfGraphBuilderLinear.Default.MaxConditionDistance;

  /// <summary>Tests for the skeleton shape: node count, minimality and exact chain form.</summary>
  public sealed class ShapeTests
  {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(10)]
    [InlineData(100)]
    public void Build_WithZeroConnectivity_ProducesExactChain(int size)
    {
      // Act: Build a graph without any extra relationships, without the default secret
      // node.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = size,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: The skeleton is exactly the chain over all nodes and it is connected.
      GraphAssertions.AssertExactChainBuild(result, graph, size);
    }
  }

  /// <summary>Tests for start and exit placement at the chain ends.</summary>
  public sealed class PoiTests
  {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public void Build_AlwaysPlacesStartAndExitAtChainEnds(int size)
    {
      // Act: Build a graph of the given size.
      var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph { Size = size });

      // Assert: Exactly one POI of each type exists across the graph - Start, Exit and
      // the two objectives placed by the processor pass.
      var pois = graph.Nodes.SelectMany(node => node.Pois).ToList();
      Assert.Equal(4, pois.Count);
      Assert.Single(pois, poi => poi.Type == EnPoiType.Start);
      Assert.Single(pois, poi => poi.Type == EnPoiType.Exit);
      Assert.Single(pois, poi => poi.Type == EnPoiType.Goal);
      Assert.Single(pois, poi => poi.Type == EnPoiType.OptionalGoal);

      // Assert: The start lives in the first chain node, the exit in the last one; the
      // secret node appended by the processor pass never carries Start, Exit or a mandatory
      // goal - only an optional goal may land there.
      var chain = graph.Nodes.Where(node => !node.Secret).ToList();
      Assert.Single(chain[0].Pois, poi => poi.Type == EnPoiType.Start);
      Assert.Single(chain[^1].Pois, poi => poi.Type == EnPoiType.Exit);
      var secret = Assert.Single(graph.Nodes, node => node.Secret);
      Assert.DoesNotContain(secret.Pois, poi => poi.Type is EnPoiType.Start or EnPoiType.Exit or EnPoiType.Goal);

      if (size > 1)
      {
        // Assert: The end nodes hold no foreign POI (a single-node graph shares one node).
        Assert.DoesNotContain(chain[0].Pois, poi => poi.Type == EnPoiType.Exit);
        Assert.DoesNotContain(chain[^1].Pois, poi => poi.Type == EnPoiType.Start);
      }
    }
  }

  /// <summary>Tests for the extra-relationships pass: capacity, caps, skip window and weighting.</summary>
  public sealed class ExtraRelationshipTests
  {
    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Build_WithSizeOne_WithAnyConnectivity_ProducesSingleOrdinaryNodeWithBothPois(int connectivity)
    {
      // Act: Build the degenerate one-node graph with and without extra connectivity.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 1,
        Connectivity = connectivity,
      });

      // Assert: No relationship is possible, yet both POIs and the mandatory goal live on
      // the single ordinary node; the processor pass appends one secret node hanging
      // off it, which hosts the optional goal (allowed in secret nodes).
      IssueAssert.Success(result);
      var ordinary = Assert.Single(graph.Nodes, node => !node.Secret);
      var secret = Assert.Single(graph.Nodes, node => node.Secret);
      Assert.Single(ordinary.Pois, poi => poi.Type == EnPoiType.Start);
      Assert.Single(ordinary.Pois, poi => poi.Type == EnPoiType.Exit);
      Assert.Single(ordinary.Pois, poi => poi.Type == EnPoiType.Goal);
      Assert.Single(secret.Pois);
      Assert.Single(secret.Pois, poi => poi.Type == EnPoiType.OptionalGoal);

      // Assert: The only relationship is the secret passage into the secret node.
      var edge = Assert.Single(graph.Edges);
      Assert.True(edge.Secret, "The only passage should be secret.");
      Assert.Equal(ordinary.Id, edge.From);
      Assert.Equal(secret.Id, edge.To);
    }

    [Fact]
    public void Build_WithSizeTwo_WithConnectivity_AddsOneParallelPassage()
    {
      // Act: Two nodes can only link to each other; one extra relationship is the
      // capacity. Secrets are disabled so only builder passages remain.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 2,
        Connectivity = 1,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: The skeleton passage and its parallel extra passage both exist, between
      // the same two nodes but with distinct identifiers.
      IssueAssert.Success(result);
      Assert.Equal(2, graph.Edges.Count);
      Assert.Equal(graph.Edges[0].From, graph.Edges[1].From);
      Assert.Equal(graph.Edges[0].To, graph.Edges[1].To);
      Assert.NotEqual(graph.Edges[0].Id, graph.Edges[1].Id);
    }

    [Theory]
    [InlineData(3, 10000)]
    [InlineData(5, 10000)]
    [InlineData(10, 10000)]
    [InlineData(25, 100000)]
    public void Build_WithExcessiveConnectivity_ObeysExtraRelationshipCaps(int size, int connectivity)
    {
      for (var seed = 0; seed < 20; seed++)
      {
        // Act: Ask for far more extra relationships than the graph can hold, without the
        // default secret node.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = size,
          Connectivity = connectivity,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed);

        // Assert: The build succeeds, keeps at least the skeleton and every constraint of
        // the extra-relationships pass holds: chain order, skip window, per-direction
        // degree caps, the one-extra-per-pair rule and the node MaxEdges hard cap.
        Assert.True(result.Success, $"Build failed for size {size}, seed {seed}.");
        Assert.True(graph.Edges.Count >= size - 1, $"Skeleton missing (size {size}, seed {seed}).");
        GraphAssertions.AssertForwardAndSkipWindow(graph);
        GraphAssertions.AssertExtraDegreeCaps(graph);
        GraphAssertions.AssertPairPassageCounts(graph);
        GraphTestAssert.AssertMaxEdges(graph);
        Assert.All(graph.Nodes, node => Assert.Equal(MaxEdges, node.MaxEdges));
        GraphTestAssert.AssertValidEdges(graph, allowDuplicates: true);
        GraphTestAssert.AssertOpenPassages(graph);
        GraphTestAssert.AssertBeatable(graph, $"Graph must stay connected (size {size}, seed {seed}).");
      }
    }

    [Fact]
    public void Build_WithSizeThree_ExcessiveConnectivity_SaturatesEveryPair()
    {
      // Act: Three nodes offer exactly three extra-relationship slots under all caps.
      // Secrets are disabled so only builder passages remain.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 3,
        Connectivity = 10000,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: Every node pair carries its full complement of passages - two for the
      // adjacent pairs (skeleton plus extra), one for the skipping pair - five pair
      // passages in total - and the degree caps still hold.
      IssueAssert.Success(result);
      Assert.Equal(5, graph.Edges.Count);
      GraphAssertions.AssertPairPassageCounts(graph);
      GraphAssertions.AssertExtraDegreeCaps(graph);
    }

    [Fact]
    public void Build_WithExtraRelationships_FavorsAdjacentTargetsOverDistantOnes()
    {
      // Act: Collect every extra relationship by chain distance over many seeds, without
      // the default secret node; chain skeleton edges are excluded (an adjacent pair
      // contributes only its second passage).
      var extrasByDistance = new int[MaxSkipDistance + 2];
      for (var seed = 0; seed < 100; seed++)
      {
        var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 30,
          Connectivity = 15,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed);
        foreach (var (pair, passageCount) in GraphAssertions.GetPassagesByPair(graph))
          extrasByDistance[pair.Hi - pair.Lo] += passageCount - (pair.Hi - pair.Lo == 1 ? 1 : 0);
      }

      // Assert: Connectivity was spent in full, and the linear weighting (the adjacent
      // node counts MaxSkipDistance + 1, each node further back one less) makes every
      // distance strictly more likely than the next one behind it.
      Assert.Equal(15 * 100, extrasByDistance.Sum());
      for (var distance = 1; distance <= MaxSkipDistance; distance++)
      {
        Assert.True(extrasByDistance[distance] > extrasByDistance[distance + 1],
          $"Distance {distance} ({extrasByDistance[distance]}) must beat distance {distance + 1} ({extrasByDistance[distance + 1]}).");
      }
    }
  }

  /// <summary>Tests for the obstacle pass: conditions, solution placement and saturation.</summary>
  public sealed class ObstacleTests
  {
    [Fact]
    public void Build_WithZeroComplexity_KeepsPassagesOpen()
    {
      // Act: Build without requesting obstacles.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 12,
        Connectivity = 5,
        Complexity = 0,
      });

      // Assert: No solution POI exists and every passage stays open.
      IssueAssert.Success(result);
      Assert.Empty(GraphTestSupport.GetPois(graph, EnPoiType.Solution));
      GraphTestAssert.AssertOpenPassages(graph);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(8)]
    public void Build_WithComplexity_AddsOneSolutionPerObstacle(int complexity)
    {
      for (var seed = 0; seed < 5; seed++)
      {
        // Act: Plenty of nodes, so no relationship saturates and every requested
        // obstacle fits.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 20,
          Connectivity = 4,
          Complexity = complexity,
        }, seed);

        // Assert: One solution POI per obstacle, and every condition is a solution
        // requirement pointing at one of those POIs.
        Assert.True(result.Success, $"Build failed for complexity {complexity}, seed {seed}.");
        Assert.Equal(complexity, GraphTestSupport.GetPois(graph, EnPoiType.Solution).Count);

        var solutionIds = GraphTestSupport.GetPois(graph, EnPoiType.Solution).Select(poi => poi.Id).ToHashSet();
        foreach (var edge in graph.Edges)
        {
          foreach (var condition in edge.Conditions)
          {
            // Assert: The condition demands an existing solution POI.
            Assert.Equal(EnConditionType.ReqSolution, condition.Type);
            Assert.Contains(condition.RequiresPoi, solutionIds);
          }
        }
      }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Build_WithSizeOneAndAnyComplexity_ProducesNoObstacles(int complexity)
    {
      // Act: A single node has no incoming relationship to guard; secrets are disabled
      // so the node is the whole graph.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 1,
        Complexity = complexity,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: Build succeeds, the node holds both POIs and the mandatory goal, and no
      // solution or condition appears.
      IssueAssert.Success(result);
      var node = Assert.Single(graph.Nodes);
      Assert.Single(node.Pois, poi => poi.Type == EnPoiType.Start);
      Assert.Single(node.Pois, poi => poi.Type == EnPoiType.Exit);
      Assert.Single(node.Pois, poi => poi.Type == EnPoiType.Goal);
      Assert.DoesNotContain(node.Pois, poi => poi.Type == EnPoiType.Solution);
      GraphTestAssert.AssertOpenPassages(graph);
    }

    [Fact]
    public void Build_WithExcessiveComplexity_SaturatesEveryRelationship()
    {
      // Act: Four nodes without extras offer three guardable relationships with room for
      // MaxConditionPerRel conditions each - nine obstacles - yet far more is requested.
      // Secrets are disabled so only builder relationships remain.
      const int size = 4;
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = size,
        Connectivity = 0,
        Complexity = 10000,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: The pass ends silently once everything is saturated: nine solutions and
      // exactly MaxConditionPerRel conditions on every relationship, never more.
      IssueAssert.Success(result);
      Assert.Equal((size - 1) * MaxConditionPerRel, GraphTestSupport.GetPois(graph, EnPoiType.Solution).Count);
      foreach (var edge in graph.Edges)
      {
        // Assert: The per-relationship condition cap holds exactly at saturation.
        Assert.Equal(MaxConditionPerRel, edge.Conditions.Count);
      }
      GraphTestAssert.AssertBeatable(graph, "Saturated graph must stay beatable.");
    }

    [Fact]
    public void Build_WithObstacles_KeepsSolutionsWithinMaxConditionDistance()
    {
      // Act: Several graphs with enough complexity to guard every node multiple times.
      for (var seed = 0; seed < 10; seed++)
      {
        var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 15,
          Connectivity = 6,
          Complexity = 25,
        }, seed);
        var positions = GraphAssertions.GetPositions(graph);

        // Map every solution POI to the node its cut guards.
        var guardedNodeByPoi = GraphAssertions.GetGuardedNodes(graph, positions);
        foreach (var edge in graph.Edges)
        {
          foreach (var condition in edge.Conditions)
          {
            // Assert: One solution guards exactly one cut - every passage carrying it
            // crosses the cut in front of the guarded node.
            var cut = guardedNodeByPoi[condition.RequiresPoi];
            Assert.True(positions[edge.From] < cut && positions[edge.To] >= cut,
              $"Passage {positions[edge.From]}->{positions[edge.To]} does not cross cut {cut} (seed {seed}).");
          }
        }

        for (var position = 0; position < graph.Nodes.Count; position++)
        {
          foreach (var poi in graph.Nodes[position].Pois.Where(poi => poi.Type == EnPoiType.Solution))
          {
            // Assert: The solution guards some node and sits at or before that node's
            // chain predecessor, never further away than MaxConditionDistance.
            Assert.True(guardedNodeByPoi.ContainsKey(poi.Id), $"Solution {poi.Id} guards nothing (seed {seed}).");
            var distance = guardedNodeByPoi[poi.Id] - 1 - position;
            Assert.InRange(distance, 0, MaxConditionDistance);
          }
        }
      }
    }

    [Fact]
    public void Build_WithOtherTargetsLeft_NeverGuardsTheNodeAfterStart()
    {
      for (var seed = 0; seed < 100; seed++)
      {
        // Arrange/Act: Plain chain, a few obstacles; every other node still has room.
        var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 6,
          Connectivity = 0,
          Complexity = 3,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed);
        var positions = GraphAssertions.GetPositions(graph);

        // Assert: The cut right after the start would force the key into the start node next
        // to its door, so it is never guarded while another cut has room.
        foreach (var (solution, cut) in GraphAssertions.GetGuardedNodes(graph, positions))
          Assert.True(cut > 1, $"Solution {solution} guards the node after the start (seed {seed}).");
      }
    }

    [Fact]
    public void Build_WithOnlyTheNodeAfterStartLeft_StillGuardsIt()
    {
      // Arrange/Act: Two nodes: the cut after the start is the only one there is.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 2,
        Connectivity = 0,
        Complexity = 1,
        ProcOpts = GraphTestSupport.NoSecrets,
      });

      // Assert: Complexity is not wasted; the last resort is used.
      IssueAssert.Success(result);
      Assert.Single(GraphTestSupport.GetPois(graph, EnPoiType.Solution));
      GraphTestAssert.AssertBeatable(graph);
    }

    [Fact]
    public void Build_WithObstacles_FavorsSolutionPlacementNearGuardedPassage()
    {
      // Act: Collect every solution's distance to its guarded passage over many seeds.
      var distances = new int[MaxConditionDistance + 1];
      for (var seed = 0; seed < 100; seed++)
      {
        var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 30,
          Connectivity = 5,
          Complexity = 15,
        }, seed);
        var positions = GraphAssertions.GetPositions(graph);

        var guardedNodeByPoi = GraphAssertions.GetGuardedNodes(graph, positions);

        for (var position = 0; position < graph.Nodes.Count; position++)
        {
          foreach (var poi in graph.Nodes[position].Pois.Where(poi => poi.Type == EnPoiType.Solution))
            distances[guardedNodeByPoi[poi.Id] - 1 - position]++;
        }
      }

      // Assert: The linear weighting (the node facing the guarded passage counts
      // MaxConditionDistance + 1, each node further back one less) makes every distance
      // strictly more likely than the next one behind it.
      for (var distance = 0; distance < MaxConditionDistance; distance++)
      {
        Assert.True(distances[distance] > distances[distance + 1],
          $"Distance {distance} ({distances[distance]}) must beat distance {distance + 1} ({distances[distance + 1]}).");
      }
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(2, 1, 3)]
    [InlineData(5, 0, 10)]
    [InlineData(8, 6, 20)]
    [InlineData(15, 10, 60)]
    [InlineData(30, 20, 200)]
    [InlineData(50, 30, 500)]
    public void Build_WithObstacles_ProducesBeatableGraph(int size, int connectivity, int complexity)
    {
      for (var seed = 0; seed < 5; seed++)
      {
        // Act: Build across sizes, connectivity levels, complexity levels and seeds.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = size,
          Connectivity = connectivity,
          Complexity = complexity,
        }, seed);

        // Assert: The build succeeds and the beatability simulation passes with
        // conditions active - solutions are always reachable before they are demanded.
        Assert.True(result.Success, $"Build failed for size {size}, seed {seed}.");
        GraphTestAssert.AssertValidEdges(graph, allowDuplicates: true);
        GraphTestAssert.AssertBeatable(graph, $"Conditioned graph must stay beatable (size {size}, seed {seed}).");
      }
    }
  }

  /// <summary>
  /// Tests that an obstacle guards the whole cut between its guarded node and the chain
  /// predecessor, so passages can bypass it only through the configured rare chance.
  /// </summary>
  public sealed class ObstacleBypassTests
  {
    /// <summary>Number of seeds the tests iterate over.</summary>
    private const int SeedCount = 20;

    /// <summary>Upper bound of the bypass share with the default chance; far above the default.</summary>
    private const double MaxDefaultBypassShare = 0.15;

    /// <summary>Builds a Linear graph with many skips and obstacles and without secret nodes.</summary>
    /// <param name="size">Number of chain nodes; also the connectivity, and twice the complexity.</param>
    /// <param name="seed">Graph sub-seed.</param>
    /// <param name="linearConfig">Linear builder config; the default when omitted.</param>
    /// <returns>The built graph.</returns>
    private static LilGraph BuildObstacleGraph(int size, int seed, CnfGraphBuilderLinear? linearConfig = null)
    {
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = linearConfig ?? CnfGraphBuilderLinear.Default,
      };
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = size,
        Connectivity = size,
        Complexity = size / 2,
        ProcOpts = GraphTestSupport.NoSecrets,
      }, seed, builderConfig);
      IssueAssert.Success(result);
      return graph;
    }

    /// <summary>
    /// Finds the guarded cut of every solution (the chain position of its guarded node), in
    /// solution placement order; every solution must guard something.
    /// </summary>
    private static List<(Guid Solution, int Cut)> GetCuts(LilGraph graph, Dictionary<Guid, int> positions)
    {
      var guardedNodes = GraphAssertions.GetGuardedNodes(graph, positions);
      return GraphTestSupport.GetPois(graph, EnPoiType.Solution)
        .Select(solution => (solution.Id, guardedNodes[solution.Id]))
        .ToList();
    }

    /// <summary>Checks whether a passage crosses the cut in front of the given chain position.</summary>
    private static bool CrossesCut(LilEdge edge, int cut, Dictionary<Guid, int> positions)
    {
      return positions[edge.From] < cut && positions[edge.To] >= cut;
    }

    /// <summary>Checks whether a passage is a direct entry from the chain predecessor of the cut.</summary>
    private static bool IsAdjacentEntry(LilEdge edge, int cut, Dictionary<Guid, int> positions)
    {
      return positions[edge.From] == cut - 1 && positions[edge.To] == cut;
    }

    /// <summary>Checks whether a passage carries the condition of the given solution.</summary>
    private static bool IsGuardedBy(LilEdge edge, Guid solution)
    {
      return edge.Conditions.Any(condition => condition.RequiresPoi == solution);
    }

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    public void Build_WithBypassChanceZero_NoObstacleCanBeBypassed(int size)
    {
      for (var seed = 0; seed < SeedCount; seed++)
      {
        // Act: Build a graph full of skips and obstacles; bypasses are switched off.
        var graph = BuildObstacleGraph(size, seed, CnfGraphBuilderLinear.Default with { ChanceObstacleBypass = 0f });
        var positions = GraphAssertions.GetPositions(graph);
        var startId = Assert.Single(GraphTestSupport.GetPois(graph, EnPoiType.Start)).Id;
        var solutions = GraphTestSupport.GetPois(graph, EnPoiType.Solution).Select(poi => poi.Id).ToList();

        foreach (var (solution, cut) in GetCuts(graph, positions))
        {
          // Act: Walk from the start holding every solution but the one guarding this cut.
          var held = solutions.Where(id => id != solution).ToList();
          var reached = LevelGraphReach.GetReachableNodes(graph, startId, held);

          // Assert: Nothing at or behind the guarded node is reachable - no skip jumps over
          // the obstacle and no back door leads into the guarded node.
          Assert.All(reached, nodeId => Assert.True(
            positions[nodeId] < cut,
            $"Node {positions[nodeId]} reached without the solution of cut {cut} (seed {seed})."));
        }
      }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    public void Build_WithBypassChanceZero_GuardsEveryPassageCrossingTheCut(int size)
    {
      for (var seed = 0; seed < SeedCount; seed++)
      {
        // Act: Build a graph full of skips and obstacles; bypasses are switched off.
        var graph = BuildObstacleGraph(size, seed, CnfGraphBuilderLinear.Default with { ChanceObstacleBypass = 0f });
        var positions = GraphAssertions.GetPositions(graph);

        // Assert: A solution guards exactly the passages crossing its cut.
        foreach (var (solution, cut) in GetCuts(graph, positions))
        {
          foreach (var edge in graph.Edges)
            Assert.Equal(CrossesCut(edge, cut, positions), IsGuardedBy(edge, solution));
        }
      }
    }

    [Theory]
    [InlineData(8)]
    [InlineData(20)]
    public void Build_WithBypassChanceOne_GuardsOnlyAdjacentEntries(int size)
    {
      for (var seed = 0; seed < SeedCount; seed++)
      {
        // Act: Build a graph where every skip over an obstacle bypasses it.
        var graph = BuildObstacleGraph(size, seed, CnfGraphBuilderLinear.Default with { ChanceObstacleBypass = 1f });
        var positions = GraphAssertions.GetPositions(graph);

        // Assert: Only the direct entries from the chain predecessor carry the condition.
        foreach (var (solution, cut) in GetCuts(graph, positions))
        {
          foreach (var edge in graph.Edges)
            Assert.Equal(IsAdjacentEntry(edge, cut, positions), IsGuardedBy(edge, solution));
        }
      }
    }

    [Fact]
    public void Build_WithDefaultBypassChance_BypassesAreRare()
    {
      // Arrange: Count skip passages crossing a guarded cut, and those left unguarded.
      var crossings = 0;
      var bypasses = 0;
      for (var seed = 0; seed < SeedCount; seed++)
      {
        // Act: Build with the default config.
        var graph = BuildObstacleGraph(20, seed);
        var positions = GraphAssertions.GetPositions(graph);
        foreach (var (solution, cut) in GetCuts(graph, positions))
        {
          foreach (var edge in graph.Edges.Where(edge =>
            CrossesCut(edge, cut, positions) && !IsAdjacentEntry(edge, cut, positions)))
          {
            crossings++;
            if (!IsGuardedBy(edge, solution)) bypasses++;
          }
        }
      }

      // Assert: Plenty of skips cross guarded cuts, yet only a small share bypasses them.
      Assert.True(crossings > 100, $"Too few skip crossings to judge ({crossings}).");
      var share = (double)bypasses / crossings;
      Assert.True(share < MaxDefaultBypassShare, $"Bypass share {share:F3} ({bypasses}/{crossings}) is not rare.");
    }
  }

  /// <summary>Tests for the secret-node pass run first in the processor pass.</summary>
  public sealed class SecretTests
  {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(50)]
    public void Build_AlwaysAddsExactlyOneSecretHangingOffChainNode(int size)
    {
      // Act: Build a graph of the given size.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph { Size = size });

      // Assert: One secret node exists, reached only over its own secret chokepoint
      // whose source is an ordinary chain node.
      IssueAssert.Success(result);
      var secret = Assert.Single(graph.Nodes, node => node.Secret);
      var edge = Assert.Single(graph.Edges, edge => edge.Secret);
      Assert.True(edge.Chokepoint, $"Secret passage {edge.Id} should be a chokepoint.");
      Assert.Equal(EnPassageDirection.Bidirectional, edge.Direction);
      Assert.Empty(edge.Conditions);
      Assert.Equal(secret.Id, edge.To);
      Assert.Contains(edge.From, graph.Nodes.Where(node => !node.Secret).Select(node => node.Id));
    }
  }

  /// <summary>Tests for the debug <see cref="LilNode.BuildOrder"/> numbering.</summary>
  public sealed class BuildOrderTests
  {
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(8)]
    [InlineData(50)]
    public void Build_BuildOrder_MatchesChainOrder(int size)
    {
      // Act: Build a chain with extras, obstacles and the default secret node.
      var (result, graph) = GraphTestSupport.Build(
        EnGraphBuilder.Linear, new CnfGraph { Size = size, Connectivity = 3, Complexity = 3 });

      // Assert: Chain nodes are numbered in chain order, which is their position in the node
      // list; the appended secret continues the sequence.
      IssueAssert.Success(result);
      for (var index = 0; index < graph.Nodes.Count; index++)
        Assert.Equal(index, graph.Nodes[index].BuildOrder);
    }
  }

  /// <summary>Tests for reproducibility of the generated graph.</summary>
  public sealed class DeterminismTests
  {
    [Fact]
    public void Build_WithSameSeed_ProducesIdenticalGraphs()
    {
      // Arrange: Same graph config and same seed for two builds - once with the default
      // builder config, once with every builder knob set away from its default.
      var config = new CnfGraph { Size = 12, Connectivity = 6, Complexity = 5 };
      CnfGraphBuilder?[] builderConfigs =
      {
        null,
        CnfGraphBuilder.Default with
        {
          Builder = EnGraphBuilder.Linear,
          CnfLinear = CnfGraphBuilderLinear.Default with
          {
            MaxEdges = 3,
            MaxExtraDegree = 1,
            MaxConditionPerRel = 1,
            MaxConditionDistance = 0,
            MaxSkipDistance = 1,
          },
        },
      };

      foreach (var builderConfig in builderConfigs)
      {
        // Act/Assert: Two builds match node by node, edge by edge (conditions included) and POI by POI.
        GraphTestAssert.AssertDeterministic(() => GraphTestSupport.Build(EnGraphBuilder.Linear, config, builderConfig: builderConfig).Graph);
      }
    }

    [Fact]
    public void Build_WithDifferentComplexity_ProducesDifferentGraphs()
    {
      // Act: Build a reference without obstacles and a graph with the complexity knob
      // turned up.
      var reference = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph { Size = 8, Connectivity = 4 });
      var varied = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 8,
        Connectivity = 4,
        Complexity = 5,
      });

      // Assert: The obstacle pass reacts to complexity - the varied graph gains solution
      // POIs and conditions while the reference stays open.
      Assert.Empty(GraphTestSupport.GetPois(reference.Graph, EnPoiType.Solution));
      Assert.Equal(5, GraphTestSupport.GetPois(varied.Graph, EnPoiType.Solution).Count);
      GraphTestAssert.AssertOpenPassages(reference.Graph);
      Assert.Contains(varied.Graph.Edges, edge => edge.Conditions.Count > 0);
    }

    [Fact]
    public void Build_WithMaxSize_ProducesDistinctEdgeIdentifiers()
    {
      // Act: Build the largest allowed chain with plenty of extra relationships.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = CnfGraph.MaxSize,
        Connectivity = CnfGraph.MaxSize,
      });

      // Assert: The packed edge-id sub-channel stays collision-free at the size cap.
      IssueAssert.Success(result);
      Assert.Equal(graph.Edges.Count, graph.Edges.Select(edge => edge.Id).Distinct().Count());
    }

    [Fact]
    public void Build_WithSizeBeyondEdgeIdPacking_ThrowsInvalidOperationException()
    {
      // Arrange: A size past the 8-bit node-index packing of edge identifiers. Config
      // validation rejects it in production; the test helper skips validation on purpose.
      const int size = 257;

      // Act/Assert: The builder refuses to derive colliding edge identifiers.
      Assert.Throws<InvalidOperationException>(
        () => GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph { Size = size }));
    }

    [Fact]
    public void Build_WithFixedSeed_MatchesPinnedRelationships()
    {
      // Arrange: A 12-node chain with extra relationships only (no obstacles, no secrets).
      var config = new CnfGraph { Size = 12, Connectivity = 8, Complexity = 0, ProcOpts = GraphTestSupport.NoSecrets };

      // Act: Build with the default seed.
      var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, config);

      // Assert: Skeleton plus extras (chain indices, written from>to) match the pinned draws, so the
      // target eligibility, skip window, distance weighting and draw order cannot silently change.
      var pairs = string.Join(",", graph.Edges.Select(edge =>
        $"{graph.Nodes.FindIndex(node => node.Id == edge.From)}>{graph.Nodes.FindIndex(node => node.Id == edge.To)}"));
      Assert.Equal(
        "0>1,1>2,2>3,3>4,4>5,5>6,6>7,7>8,8>9,9>10,10>11,"   // Skeleton.
        + "2>5,8>10,9>11,6>7,4>5,8>9,4>6,5>6",            // Extras.
        pairs);
    }
  }

  /// <summary>Tests for beatability of the produced graphs.</summary>
  public sealed class ValidationTests
  {
    [Theory]
    [InlineData(1, 0)]
    [InlineData(1, 25)]
    [InlineData(2, 0)]
    [InlineData(2, 5)]
    [InlineData(3, 3)]
    [InlineData(7, 10)]
    [InlineData(15, 0)]
    [InlineData(15, 40)]
    [InlineData(50, 100)]
    public void Build_WithVariousConfigs_ProducesBeatableGraph(int size, int connectivity)
    {
      for (var seed = 0; seed < 5; seed++)
      {
        // Act: Build a graph across sizes, connectivity levels and seeds.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = size,
          Connectivity = connectivity,
        }, seed);

        // Assert: The build succeeds and the beatability simulation passes: structure is
        // valid, every passage is open (no complexity), and start reaches exit with all nodes
        // reachable.
        Assert.True(result.Success, $"Build failed for size {size}, seed {seed}.");
        GraphTestAssert.AssertValidEdges(graph, allowDuplicates: true);
        GraphTestAssert.AssertOpenPassages(graph);
        GraphTestAssert.AssertBeatable(graph, $"Graph must stay connected (size {size}, seed {seed}).");
      }
    }
  }

  #region Shared assertions specific to GraphBuilderLinear

  /// <summary>
  /// Builder-specific structural assertions of <see cref="GraphBuilderLinear"/>: kept out of
  /// the builder-neutral <see cref="GraphTestAssert"/> because they know the chain shape.
  /// </summary>
  private static class GraphAssertions
  {
    /// <summary>
    /// Maps node identifiers to chain positions; the builder appends nodes in chain order.
    /// </summary>
    /// <param name="graph">Graph to map.</param>
    /// <returns>Node identifier to chain position lookup.</returns>
    public static Dictionary<Guid, int> GetPositions(LilGraph graph)
    {
      return graph.Nodes
        .Select((node, index) => (node.Id, index))
        .ToDictionary(pair => pair.Id, pair => pair.index);
    }

    /// <summary>
    /// Maps every solution POI to the chain position of the node its obstacle guards: the
    /// earliest target among passages carrying its condition. Skips over the cut reach further.
    /// </summary>
    /// <param name="graph">Graph to inspect.</param>
    /// <param name="positions">Chain positions from <see cref="GetPositions"/>.</param>
    /// <returns>Guarded node position per solution POI identifier.</returns>
    public static Dictionary<Guid, int> GetGuardedNodes(LilGraph graph, Dictionary<Guid, int> positions)
    {
      var guardedNodeByPoi = new Dictionary<Guid, int>();
      foreach (var edge in graph.Edges)
      {
        foreach (var condition in edge.Conditions)
        {
          var target = positions[edge.To];
          guardedNodeByPoi[condition.RequiresPoi] = guardedNodeByPoi.TryGetValue(condition.RequiresPoi, out var known)
            ? Math.Min(known, target)
            : target;
        }
      }

      return guardedNodeByPoi;
    }

    /// <summary>
    /// Asserts that a chain-forming build succeeded and produced the plain chain: size
    /// minus one relationships, each consecutive pair exactly once, and a connected graph.
    /// </summary>
    /// <param name="result">Reported build result.</param>
    /// <param name="graph">Built graph.</param>
    /// <param name="size">Expected number of chain nodes.</param>
    public static void AssertExactChainBuild(LilResult result, LilGraph graph, int size)
    {
      // Assert: The build succeeded and the skeleton is exactly the chain over all nodes.
      IssueAssert.Success(result);
      Assert.Equal(Math.Max(0, size - 1), graph.Edges.Count);
      AssertExactChain(graph, size);
      GraphTestAssert.AssertBeatable(graph, "Chain graph must be connected.");
    }

    /// <summary>
    /// Asserts that the graph's passages are exactly the consecutive chain pairs, each
    /// present once, and in earlier-to-later orientation.
    /// </summary>
    /// <param name="graph">Graph to check.</param>
    /// <param name="size">Expected number of chain nodes.</param>
    public static void AssertExactChain(LilGraph graph, int size)
    {
      var positions = GetPositions(graph);
      var actual = graph.Edges
        .Select(edge => (
          Lo: Math.Min(positions[edge.From], positions[edge.To]),
          Hi: Math.Max(positions[edge.From], positions[edge.To])))
        .OrderBy(pair => pair.Lo)
        .ThenBy(pair => pair.Hi)
        .ToList();
      var expected = Enumerable.Range(0, Math.Max(0, size - 1)).Select(i => (Lo: i, Hi: i + 1)).ToList();

      // Assert: The edge set equals the chain pairs, no more and no less.
      Assert.Equal(expected, actual);
    }

    /// <summary>
    /// Asserts that every relationship runs from the earlier node to the later node of the
    /// chain and skips no more than <paramref name="maxSkipDistance"/> nodes.
    /// </summary>
    /// <param name="graph">Graph to check.</param>
    /// <param name="maxSkipDistance">
    /// Skip window to enforce; defaults to <see cref="MaxSkipDistance"/> (the default
    /// config value) when omitted.
    /// </param>
    public static void AssertForwardAndSkipWindow(LilGraph graph, int? maxSkipDistance = null)
    {
      var skipLimit = maxSkipDistance ?? MaxSkipDistance;
      var positions = GetPositions(graph);
      foreach (var edge in graph.Edges)
      {
        var from = positions[edge.From];
        var to = positions[edge.To];

        // Assert: The relationship runs forward along the chain.
        Assert.True(from < to, $"Edge runs backward: position {from} -> {to}.");

        // Assert: The relationship skips no more nodes than the skip window allows.
        Assert.True(
          to - from <= skipLimit + 1,
          $"Edge skips {to - from - 1} nodes, limit is {skipLimit}.");
      }
    }

    /// <summary>
    /// Asserts that no chain node gained more than <paramref name="maxExtraDegree"/> extra
    /// relationships as source and as target; the skeleton's own single in and single out
    /// relationships are subtracted from the raw counts.
    /// </summary>
    /// <param name="graph">Graph to check.</param>
    /// <param name="maxExtraDegree">
    /// Per-direction cap to enforce; defaults to <see cref="MaxExtraDegree"/> (the default
    /// config value) when omitted.
    /// </param>
    public static void AssertExtraDegreeCaps(LilGraph graph, int? maxExtraDegree = null)
    {
      var extraDegreeCap = maxExtraDegree ?? MaxExtraDegree;
      var positions = GetPositions(graph);
      var outCounts = new int[graph.Nodes.Count];
      var inCounts = new int[graph.Nodes.Count];
      foreach (var edge in graph.Edges)
      {
        outCounts[positions[edge.From]]++;
        inCounts[positions[edge.To]]++;
      }

      for (var i = 0; i < graph.Nodes.Count; i++)
      {
        // Assert: The skeleton contributes exactly one outgoing relationship to every chain
        // node but the last, and exactly one incoming relationship to every chain node but
        // the first; anything on top is an extra that must stay under the cap in both directions.
        var extraOut = outCounts[i] - (i < graph.Nodes.Count - 1 ? 1 : 0);
        var extraIn = inCounts[i] - (i > 0 ? 1 : 0);
        Assert.InRange(extraOut, 0, extraDegreeCap);
        Assert.InRange(extraIn, 0, extraDegreeCap);
      }
    }

    /// <summary>
    /// Asserts the one-extra-per-pair rule: an adjacent pair carries the skeleton plus at
    /// most one extra passage, a skipping pair at most its single extra passage.
    /// </summary>
    /// <param name="graph">Graph to check.</param>
    public static void AssertPairPassageCounts(LilGraph graph)
    {
      foreach (var (pair, passageCount) in GetPassagesByPair(graph))
      {
        var allowed = pair.Hi - pair.Lo == 1 ? 2 : 1;

        // Assert: The pair holds no more passages than the rule allows.
        Assert.True(
          passageCount <= allowed,
          $"Node pair {pair.Lo}-{pair.Hi} carries {passageCount} passages, allowed {allowed}.");
      }
    }

    /// <summary>
    /// Counts the passages per unordered node pair, keyed by chain positions.
    /// </summary>
    /// <param name="graph">Graph to inspect.</param>
    /// <returns>Passage count per earlier-to-later node pair.</returns>
    public static Dictionary<(int Lo, int Hi), int> GetPassagesByPair(LilGraph graph)
    {
      var positions = GetPositions(graph);
      var counts = new Dictionary<(int Lo, int Hi), int>();
      foreach (var edge in graph.Edges)
      {
        var lo = Math.Min(positions[edge.From], positions[edge.To]);
        var hi = Math.Max(positions[edge.From], positions[edge.To]);
        counts[(lo, hi)] = counts.GetValueOrDefault((lo, hi)) + 1;
      }

      return counts;
    }
  }

  #endregion

  /// <summary>Tests that non-default builder configs flow into generation.</summary>
  public sealed class CustomConfigTests
  {
    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(50)]
    public void Build_WithMaxExtraDegreeZero_ProducesExactChain(int size)
    {
      // Arrange: A per-direction extra cap of zero blocks the extras pass entirely.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxExtraDegree = 0 },
      };

      // Act: Request plenty of extras, without the default secret node.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = size,
        Connectivity = 100,
        ProcOpts = GraphTestSupport.NoSecrets,
      }, builderConfig: builderConfig);

      // Assert: The skeleton is exactly the chain over all nodes and stays connected.
      GraphAssertions.AssertExactChainBuild(result, graph, size);
    }

    [Fact]
    public void Build_WithLargestDistances_AddsRequestedExtrasAndObstacles()
    {
      // Arrange: Both distances at their largest allowed value, on the largest graph.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxSkipDistance = CnfGraph.MaxSize, MaxConditionDistance = CnfGraph.MaxSize },
      };
      builderConfig.Validate();

      const int seeds = 40;
      var withAllObstacles = 0;
      for (var seed = 0; seed < seeds; seed++)
      {
        // Act: Request ten extras and ten obstacles.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = CnfGraph.MaxSize,
          Connectivity = 10,
          Complexity = 10,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed, builderConfig);

        // Assert: All extras were placed, and no more obstacles than requested.
        IssueAssert.Success(result);
        Assert.True(graph.Edges.Count == CnfGraph.MaxSize - 1 + 10,
          $"Seed {seed}: chain plus ten extras expected, got {graph.Edges.Count} passages.");
        var solutions = graph.Nodes.Sum(node => node.Pois.Count(poi => poi.Type == EnPoiType.Solution));
        Assert.True(solutions <= 10, $"Seed {seed}: at most ten solutions expected, got {solutions}.");
        if (solutions == 10) withAllObstacles++;
      }

      // Assert: Now and then an obstacle finds no place, but most graphs got all.
      Assert.True(withAllObstacles > seeds / 2, $"{withAllObstacles} of {seeds} graphs have all ten obstacles.");
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    public void Build_WithLargestMaxEdges_BuildsSameExtrasAsAnyRoomyCap(int size)
    {
      // Arrange: Free slots kept for a secret whenever they run short, which a roomy cap never does.
      string BuildWith(int maxEdges)
      {
        var builderConfig = CnfGraphBuilder.Default with
        {
          Builder = EnGraphBuilder.Linear,
          CnfLinear = CnfGraphBuilderLinear.Default with { MaxEdges = maxEdges, ChanceReserveSecretSlots = 1f },
        };
        builderConfig.Validate();
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = size,
          Connectivity = 5,
          ProcOpts = CnfProcOpt.Default with { RelSecrets = new CnfProcRelSecretsOpt { Amount = 1 } },
        }, builderConfig: builderConfig);
        IssueAssert.Success(result);
        return OrdinaryEdgeSignature(graph);
      }

      // Act/Assert: The largest cap means "no limit", like a merely large one.
      Assert.Equal(BuildWith(1000), BuildWith(int.MaxValue));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public void Build_WithSmallestMaxEdges_KeepsTheCap(int size)
    {
      // Arrange: The smallest cap a chain can live with.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxEdges = 2 },
      };
      builderConfig.Validate();

      // Act: Request more passages than fit.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph { Size = size, Connectivity = 10 }, builderConfig: builderConfig);

      // Assert: No node is over its cap.
      IssueAssert.Success(result);
      GraphTestAssert.AssertMaxEdges(graph);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    public void Build_WithFullCapsAndSecrets_KeepsHostsForSecrets(int secretAmount)
    {
      // Arrange: A low hard cap that excessive Connectivity would fill on every node.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxEdges = 3, MaxExtraDegree = 4, ChanceReserveSecretSlots = 1f },
      };
      var procOpts = CnfProcOpt.Default with { RelSecrets = new CnfProcRelSecretsOpt { Amount = secretAmount } };

      for (var seed = 0; seed < 20; seed++)
      {
        // Act: Request far more extras than the cap allows, plus secrets.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 12,
          Connectivity = 100,
          ProcOpts = procOpts,
        }, seed, builderConfig);

        // Assert: The extras left a free slot for every requested secret.
        IssueAssert.Success(result);
        Assert.Equal(secretAmount, graph.Nodes.Count(node => node.Secret));
      }
    }

    [Fact]
    public void Build_WithReserveChanceZero_BuildsSameExtrasAsWithoutSecrets()
    {
      for (var seed = 0; seed < 20; seed++)
      {
        // Act: Saturating extras with and without requested secrets, reservation switched off.
        var withSecrets = BuildSaturated(seed, 0f, secretAmount: 2);
        var withoutSecrets = BuildSaturated(seed, 0f, secretAmount: 0);

        // Assert: Secrets do not hold back any ordinary relationship.
        Assert.Equal(OrdinaryEdgeSignature(withoutSecrets), OrdinaryEdgeSignature(withSecrets));
      }
    }

    [Fact]
    public void Build_WithoutSaturation_DrawsNoReserveRoll()
    {
      // Arrange: A roomy hard cap.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxEdges = 6 },
      };

      for (var seed = 0; seed < 20; seed++)
      {
        // Act: Few extras and roomy caps, so slots never run short; vary only the chance.
        var signatures = new[] { 0f, 0.5f, 1f }.Select(chance =>
        {
          var config = builderConfig with { CnfLinear = builderConfig.CnfLinear with { ChanceReserveSecretSlots = chance } };
          var (_, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
          {
            Size = 10,
            Connectivity = 3,
            ProcOpts = CnfProcOpt.Default with { RelSecrets = new CnfProcRelSecretsOpt { Amount = 2 } },
          }, seed, config);
          return string.Join(";", graph.Edges.Select(edge => $"{edge.From}-{edge.To}-{edge.Secret}"));
        }).ToList();

        // Assert: No roll happened, so all three graphs are identical.
        Assert.Equal(signatures[0], signatures[1]);
        Assert.Equal(signatures[0], signatures[2]);
      }
    }

    [Fact]
    public void Build_WithReserveChanceHalf_SometimesReserves()
    {
      // Act: Saturating extras with secrets over many seeds.
      var secretCounts = Enumerable.Range(0, 60)
        .Select(seed => BuildSaturated(seed, 0.5f, secretAmount: 2).Nodes.Count(node => node.Secret))
        .ToList();

      // Assert: Some runs reserved (all secrets placed), others did not (secrets short).
      Assert.Contains(2, secretCounts);
      Assert.Contains(secretCounts, count => count < 2);
    }

    [Fact]
    public void Build_WithReserveChanceOne_UsesEverySlotSecretsDoNotNeed()
    {
      // Arrange/Act: Saturating extras over many seeds, with two secrets to reserve for. An extra takes two of an even number of slots.
      var freeSlots = Enumerable.Range(0, 60).Select(seed => BuildSaturated(seed, 1f, secretAmount: 2))
        .Select(graph => graph.Nodes.Count(node => !node.Secret) * 3 - 2 * graph.Edges.Count(edge => !edge.Secret)).ToList();

      // Assert: Two are always left, and never more just to be safe: some runs go down to exactly two.
      Assert.Equal(2, freeSlots.Min());
    }

    [Fact]
    public void Build_WithReserveChanceHalf_RollsOncePerGraph()
    {
      // Arrange: Eight secrets, so slots run short with room for several more extras.
      const int seedCount = 300, moreExtras = 3;
      var reserved = Enumerable.Range(0, seedCount).Max(seed => CountOrdinary(BuildSaturated(seed, 1f, secretAmount: 8)));

      // Act: Count the graphs that go well past the point of the roll.
      var pastCount = Enumerable.Range(0, seedCount).Count(seed => CountOrdinary(BuildSaturated(seed, 0.5f, secretAmount: 8)) >= reserved + moreExtras);
      var freeCount = Enumerable.Range(0, seedCount).Count(seed => CountOrdinary(BuildSaturated(seed, 0f, secretAmount: 8)) >= reserved + moreExtras);

      // Assert: One roll decides for the whole graph, so half of those that can go on do. A roll per extra would leave one in eight.
      var share = pastCount / (double)freeCount;
      Assert.True(share is > 0.35 and < 0.65, $"{share:P0} of the graphs went on after the roll, expected about half.");

      static int CountOrdinary(LilGraph graph) => graph.Edges.Count(edge => !edge.Secret);
    }

    [Fact]
    public void Build_Always_MakesEveryRelationshipAChokepoint()
    {
      // Act: Build a graph with extras and a secret.
      var graph = BuildSaturated(1, 1f, secretAmount: 1);

      // Assert: One physical opening for each.
      Assert.True(graph.Edges.Count > 12, "The graph should have extras.");
      Assert.All(graph.Edges, edge => Assert.True(edge.Chokepoint, $"Passage {edge.Id} should be a chokepoint."));
    }

    /// <summary>Builds a Linear graph whose extras fill the low hard cap of 3.</summary>
    private static LilGraph BuildSaturated(int seed, float reserveChance, int secretAmount)
    {
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with
        {
          MaxEdges = 3,
          MaxExtraDegree = 4,
          ChanceReserveSecretSlots = reserveChance,
        },
      };
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 12,
        Connectivity = 100,
        ProcOpts = CnfProcOpt.Default with { RelSecrets = new CnfProcRelSecretsOpt { Amount = secretAmount } },
      }, seed, builderConfig);
      IssueAssert.Success(result);
      return graph;
    }

    /// <summary>Ordinary relationships as sorted node-index pairs, independent of identifiers.</summary>
    private static string OrdinaryEdgeSignature(LilGraph graph)
    {
      var index = graph.Nodes.Where(node => !node.Secret).Select((node, i) => (node.Id, i)).ToDictionary(p => p.Id, p => p.i);
      return string.Join(";", graph.Edges
        .Where(edge => !edge.Secret)
        .Select(edge => (Math.Min(index[edge.From], index[edge.To]), Math.Max(index[edge.From], index[edge.To])))
        .OrderBy(pair => pair.Item1).ThenBy(pair => pair.Item2));
    }

    [Fact]
    public void Build_WithMaxEdgesTwo_ProducesExactChainAndSetsNodeCap()
    {
      // Arrange: A hard cap of two matches the interior chain degree exactly, so no
      // node has room for an extra relationship.
      const int maxEdges = 2;
      const int size = 10;
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxEdges = maxEdges },
      };

      // Act: Request far more extras than the cap can ever allow.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = size,
        Connectivity = 100,
        ProcOpts = GraphTestSupport.NoSecrets,
      }, builderConfig: builderConfig);

      // Assert: The skeleton remains exactly the chain, every node carries the custom
      // hard cap and the graph stays connected.
      GraphAssertions.AssertExactChainBuild(result, graph, size);
      Assert.All(graph.Nodes, node => Assert.Equal(maxEdges, node.MaxEdges));
    }

    [Fact]
    public void Build_WithCustomMaxEdgesUnderExcessiveConnectivity_ObeysTotalDegreeCap()
    {
      // Arrange: A hard cap above the interior chain degree leaves room for extras;
      // MaxEdges two is covered by Build_WithMaxEdgesTwo_ProducesExactChainAndSetsNodeCap.
      const int maxEdges = 3;
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxEdges = maxEdges },
      };

      for (var seed = 0; seed < 5; seed++)
      {
        // Act: Request far more extras than the caps allow, without the default secret
        // node.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 10,
          Connectivity = 100,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed, builderConfig);

        // Assert: Every node respects its own hard cap and the graph stays connected.
        Assert.True(result.Success, $"Build failed for seed {seed}.");
        GraphTestAssert.AssertMaxEdges(graph);
        GraphTestAssert.AssertBeatable(graph, $"Graph must stay connected (seed {seed}).");
      }
    }

    [Fact]
    public void Build_WithMaxSkipDistanceZero_AddsOnlyParallelAdjacentPassages()
    {
      // Arrange: A skip window of zero restricts extras to parallel passages on
      // adjacent chain pairs; all other caps stay at their defaults.
      const int size = 8;
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxSkipDistance = 0 },
      };

      for (var seed = 0; seed < 10; seed++)
      {
        // Act: Request many extras, without the default secret node.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = size,
          Connectivity = 100,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed, builderConfig);

        // Assert: Extras were added, every relationship spans at most one chain step,
        // no pair carries more than the two-passage rule allows and caps still hold.
        Assert.True(result.Success, $"Build failed for seed {seed}.");
        Assert.True(graph.Edges.Count > size - 1, $"No extra added (seed {seed}).");
        GraphAssertions.AssertForwardAndSkipWindow(graph, 0);
        GraphAssertions.AssertPairPassageCounts(graph);
        GraphAssertions.AssertExtraDegreeCaps(graph);
        GraphTestAssert.AssertBeatable(graph, $"Graph must stay connected (seed {seed}).");
      }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    public void Build_WithMaxConditionPerRelOne_CarriesAtMostOneConditionPerRelationship(int complexity)
    {
      // Arrange: A condition cap of one saturates each guarded relationship after its
      // first obstacle, so excess complexity must truncate silently.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxConditionPerRel = 1 },
      };

      // Act: Request many obstacles on a plain chain, without the default secret node.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 8,
        Connectivity = 0,
        Complexity = complexity,
        ProcOpts = GraphTestSupport.NoSecrets,
      }, builderConfig: builderConfig);

      // Assert: No relationship carries more than one condition, solutions exist when
      // obstacles were requested and the graph stays beatable.
      IssueAssert.Success(result);
      Assert.All(graph.Edges, edge => Assert.True(
        edge.Conditions.Count <= 1,
        $"Edge {edge.Id} carries {edge.Conditions.Count} conditions, cap is 1."));
      if (complexity > 0)
      {
        Assert.NotEmpty(GraphTestSupport.GetPois(graph, EnPoiType.Solution));
      }

      GraphTestAssert.AssertBeatable(graph, "Obstacle graph must stay connected.");
    }

    [Fact]
    public void Build_WithMaxConditionDistanceZero_PlacesEverySolutionOnChainPredecessor()
    {
      // Arrange: A solution distance of zero forces every solution onto the chain
      // predecessor of its guarded node.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with { MaxConditionDistance = 0 },
      };

      // Act: Request obstacles on a plain chain, without the default secret node.
      var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
      {
        Size = 8,
        Connectivity = 0,
        Complexity = 10,
        ProcOpts = GraphTestSupport.NoSecrets,
      }, builderConfig: builderConfig);

      // Assert: Every solution requirement points at a POI held by the guarded node's
      // direct chain predecessor.
      IssueAssert.Success(result);
      var positions = GraphAssertions.GetPositions(graph);
      var guardedEdges = graph.Edges.Where(edge => edge.Conditions.Count > 0).ToList();
      Assert.NotEmpty(guardedEdges);
      foreach (var edge in guardedEdges)
      {
        foreach (var condition in edge.Conditions)
        {
          var holder = graph.Nodes.Single(node => node.Pois.Any(poi => poi.Id == condition.RequiresPoi));

          // Assert: The solution sits exactly one chain step before the guarded node.
          Assert.Equal(positions[edge.To] - 1, positions[holder.Id]);
        }
      }

      GraphTestAssert.AssertBeatable(graph, "Obstacle graph must stay connected.");
    }

    [Fact]
    public void Build_WithExcessiveConstraintsUnderCustomCaps_SucceedsWithValidStructure()
    {
      // Arrange: Every builder knob tightened away from its default value.
      var builderConfig = CnfGraphBuilder.Default with
      {
        Builder = EnGraphBuilder.Linear,
        CnfLinear = CnfGraphBuilderLinear.Default with
        {
          MaxEdges = 3,
          MaxExtraDegree = 1,
          MaxSkipDistance = 1,
          MaxConditionPerRel = 1,
          MaxConditionDistance = 1,
        },
      };

      for (var seed = 0; seed < 5; seed++)
      {
        // Act: Request far more extras and obstacles than the tight caps allow.
        var (result, graph) = GraphTestSupport.Build(EnGraphBuilder.Linear, new CnfGraph
        {
          Size = 8,
          Connectivity = 50,
          Complexity = 20,
          ProcOpts = GraphTestSupport.NoSecrets,
        }, seed, builderConfig);

        // Assert: The build succeeds, all custom caps hold and the graph stays valid
        // and beatable - excess constraints truncate silently.
        Assert.True(result.Success, $"Build failed for seed {seed}.");
        GraphTestAssert.AssertValidEdges(graph, allowDuplicates: true);
        GraphTestAssert.AssertMaxEdges(graph);
        GraphAssertions.AssertExtraDegreeCaps(graph, 1);
        GraphAssertions.AssertForwardAndSkipWindow(graph, 1);
        Assert.All(graph.Edges, edge => Assert.True(
          edge.Conditions.Count <= 1,
          $"Edge {edge.Id} carries {edge.Conditions.Count} conditions, cap is 1 (seed {seed})."));
        GraphTestAssert.AssertBeatable(graph, $"Graph must stay connected (seed {seed}).");
      }
    }
  }

  /// <summary>Tests for config validation.</summary>
  public sealed class ConfigValidationTests
  {
    [Fact]
    public void Validate_Default_DoesNotThrow()
    {
      // Arrange: The default instance should be valid.
      var config = CnfGraphBuilderLinear.Default;

      // Act/Assert: No exception is thrown.
      config.Validate();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_MaxEdgesBelowTwo_ThrowsArgumentOutOfRange(int maxEdges)
    {
      // Arrange: Every inner node of the chain needs two passages.
      var config = CnfGraphBuilderLinear.Default with { MaxEdges = maxEdges };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.MaxEdges), () => config.Validate());
    }

    [Theory]
    [InlineData(-1)]
    public void Validate_NegativeMaxExtraDegree_ThrowsArgumentOutOfRange(int maxExtraDegree)
    {
      // Arrange: A negative extra-degree cap is invalid.
      var config = CnfGraphBuilderLinear.Default with { MaxExtraDegree = maxExtraDegree };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.MaxExtraDegree), () => config.Validate());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_ZeroOrNegativeMaxConditionPerRel_ThrowsArgumentOutOfRange(int maxConditionPerRel)
    {
      // Arrange: MaxConditionPerRel must be at least 1.
      var config = CnfGraphBuilderLinear.Default with { MaxConditionPerRel = maxConditionPerRel };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.MaxConditionPerRel), () => config.Validate());
    }

    [Theory]
    [InlineData(-1)]
    public void Validate_NegativeMaxConditionDistance_ThrowsArgumentOutOfRange(int maxConditionDistance)
    {
      // Arrange: A negative condition distance is invalid.
      var config = CnfGraphBuilderLinear.Default with { MaxConditionDistance = maxConditionDistance };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.MaxConditionDistance), () => config.Validate());
    }

    [Theory]
    [InlineData(-1)]
    public void Validate_NegativeMaxSkipDistance_ThrowsArgumentOutOfRange(int maxSkipDistance)
    {
      // Arrange: A negative skip distance is invalid.
      var config = CnfGraphBuilderLinear.Default with { MaxSkipDistance = maxSkipDistance };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.MaxSkipDistance), () => config.Validate());
    }

    [Theory]
    [InlineData(nameof(CnfGraphBuilderLinear.MaxConditionDistance))]
    [InlineData(nameof(CnfGraphBuilderLinear.MaxSkipDistance))]
    public void Validate_DistanceAboveMaxGraphSize_ThrowsArgumentOutOfRange(string property)
    {
      // Arrange: Configs with one distance set to a value.
      CnfGraphBuilderLinear With(int value) => property == nameof(CnfGraphBuilderLinear.MaxSkipDistance)
        ? CnfGraphBuilderLinear.Default with { MaxSkipDistance = value }
        : CnfGraphBuilderLinear.Default with { MaxConditionDistance = value };

      // Act/Assert: The largest graph size is allowed, anything above is rejected by name.
      With(CnfGraph.MaxSize).Validate();
      Assert.Throws<ArgumentOutOfRangeException>(property, () => With(CnfGraph.MaxSize + 1).Validate());
      Assert.Throws<ArgumentOutOfRangeException>(property, () => With(int.MaxValue).Validate());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    public void Validate_ChanceObstacleBypassOutOfRange_ThrowsArgumentOutOfRange(float chance)
    {
      // Arrange: The bypass chance must be a probability.
      var config = CnfGraphBuilderLinear.Default with { ChanceObstacleBypass = chance };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.ChanceObstacleBypass), () => config.Validate());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    public void Validate_ChanceReserveSecretSlotsOutOfRange_ThrowsArgumentOutOfRange(float chance)
    {
      // Arrange: The reservation chance must be a probability.
      var config = CnfGraphBuilderLinear.Default with { ChanceReserveSecretSlots = chance };

      // Act/Assert: Validation rejects the value.
      Assert.Throws<ArgumentOutOfRangeException>(nameof(CnfGraphBuilderLinear.ChanceReserveSecretSlots), () => config.Validate());
    }

    [Fact]
    public void Default_ChanceReserveSecretSlots_IsHalf()
    {
      // Act/Assert: Reservation is a coin flip by default.
      Assert.Equal(0.5f, CnfGraphBuilderLinear.Default.ChanceReserveSecretSlots);
    }

    [Fact]
    public void Validate_MinimalBoundaryValues_DoesNotThrow()
    {
      // Arrange: The smallest valid values for every knob of the config.
      var config = CnfGraphBuilderLinear.Default with
      {
        MaxEdges = 2,
        MaxExtraDegree = 0,
        MaxConditionPerRel = 1,
        MaxConditionDistance = 0,
        MaxSkipDistance = 0,
        ChanceReserveSecretSlots = 0f,
      };

      // Act/Assert: The boundary values are inside the allowed ranges.
      config.Validate();
    }
  }
}
