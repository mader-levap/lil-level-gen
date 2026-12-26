using LostInLimbo.LevelGen.Data.Config.Graph;
using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Processors;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestSupport;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Processors;

/// <summary>
/// Tests <see cref="ProcNodeRelSize"/>: option validation, step assignment rules,
/// relationship/POI bias behavior and determinism of the assignment.
/// </summary>
/// <remarks>
/// The pass works on a finished <see cref="LilGraph"/>, so most tests construct
/// graphs directly instead of going through a builder - that keeps degrees and POI counts
/// exactly controlled per test.
/// </remarks>
public sealed class ProcNodeRelSizeTests
{
  /// <summary>Graph sub-seed used by all tests unless a test varies the seed itself.</summary>
  private const long Seed = GraphTestSupport.DefaultSeedGraph;

  /// <summary>Tests for the hard constraints: out-of-range values and contradictions.</summary>
  public sealed class ValidationTests
  {
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Execute_WithStepsBelowOne_ThrowsArgumentOutOfRangeException(int steps)
    {
      // Arrange: Options demanding a forbidden step count.
      var options = CnfProcNodeRelSizeOpt.Default with { Steps = steps };

      // Act/Assert: The pass rejects the options before touching the graph.
      Assert.Throws<ArgumentOutOfRangeException>("Steps",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(1.1f)]
    [InlineData(float.NaN)]
    public void Execute_WithSkewOutOfRange_ThrowsArgumentOutOfRangeException(float skew)
    {
      // Arrange: Options with a skew outside [0, 1] (NaN included).
      var options = CnfProcNodeRelSizeOpt.Default with { Skew = skew };

      // Act/Assert: Skew is rejected as out of range.
      Assert.Throws<ArgumentOutOfRangeException>("Skew",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Execute_WithMinSizeBelowOne_ThrowsArgumentOutOfRangeException(int minSize)
    {
      // Arrange: Options asking for an impossible smallest size.
      var options = CnfProcNodeRelSizeOpt.Default with { MinSize = minSize };

      // Act/Assert: MinSize is rejected as out of range.
      Assert.Throws<ArgumentOutOfRangeException>("MinSize",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void Execute_WithMinSizeAboveMaximum_ThrowsArgumentOutOfRangeException(int steps)
    {
      // Arrange: A smallest size that would leave the Int32 range when rounded, even with a single step.
      var options = CnfProcNodeRelSizeOpt.Default with { Steps = steps, MinSize = int.MaxValue };

      // Act/Assert: MinSize is rejected as out of range.
      Assert.Throws<ArgumentOutOfRangeException>("MinSize",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Fact]
    public void Execute_WithSingleStepOfLargestMinSize_AssignsIt()
    {
      // Arrange: One step with the largest allowed size.
      const int largest = 2147483520;
      var graph = CreateChainGraph(4);

      // Act: Assign sizes.
      new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default with { Steps = 1, MinSize = largest }, Seed).Execute();

      // Assert: Every node has exactly that size.
      Assert.All(graph.Nodes, node => Assert.Equal(largest, node.RelSize));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Execute_WithInvalidRelationshipBias_ThrowsArgumentOutOfRangeException(float bias)
    {
      // Arrange: Options with a negative or non-finite relationship bias.
      var options = CnfProcNodeRelSizeOpt.Default with { BiasRelationships = bias };

      // Act/Assert: The relationship bias is rejected as out of range.
      Assert.Throws<ArgumentOutOfRangeException>("BiasRelationships",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void Execute_WithInvalidPoiBias_ThrowsArgumentOutOfRangeException(float bias)
    {
      // Arrange: Options with a negative or non-finite POI bias.
      var options = CnfProcNodeRelSizeOpt.Default with { BiasPois = bias };

      // Act/Assert: The POI bias is rejected as out of range.
      Assert.Throws<ArgumentOutOfRangeException>("BiasPois",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(0f)]
    public void Execute_WithLinearCurveAndNonIncreasingGrowth_ThrowsArgumentException(float growth)
    {
      // Arrange: Linear options whose growth cannot separate the steps (zero keeps them
      // equal); negative growth is out of range and rejected separately.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Curve = EnRelSizeCurve.Linear,
        Growth = growth,
      };

      // Act/Assert: The collapsed step values are rejected as a contradiction.
      Assert.Throws<ArgumentException>("Growth",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(1f)]
    [InlineData(0.5f)]
    public void Execute_WithGeometricCurveAndNonIncreasingGrowth_ThrowsArgumentException(float growth)
    {
      // Arrange: Geometric options whose growth cannot separate the steps (1 keeps them
      // equal, below 1 shrinks them).
      var options = CnfProcNodeRelSizeOpt.Default with { Growth = growth };

      // Act/Assert: The collapsed step values are rejected as a contradiction.
      Assert.Throws<ArgumentException>("Growth",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(EnRelSizeCurve.Linear, -1f)]
    [InlineData(EnRelSizeCurve.Geometric, -2f)]
    public void Execute_WithNegativeGrowth_ThrowsArgumentOutOfRangeException(EnRelSizeCurve curve, float growth)
    {
      // Arrange: Growth below zero violates the documented non-negative range, whichever
      // curve consumes it.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Curve = curve,
        Growth = growth,
      };

      // Act/Assert: The out-of-range growth is rejected before any step arithmetic.
      Assert.Throws<ArgumentOutOfRangeException>("Growth",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.MaxValue)]
    public void Execute_WithNonFiniteOrOverflowingGrowth_ThrowsArgumentOutOfRangeException(float growth)
    {
      // Arrange: Growth that either is not finite or pushes step values out of Int32 range.
      var options = CnfProcNodeRelSizeOpt.Default with { Growth = growth };

      // Act/Assert: Growth is rejected as out of range.
      Assert.Throws<ArgumentOutOfRangeException>("Growth",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Fact]
    public void Execute_WithTooManySteps_ThrowsArgumentOutOfRangeException()
    {
      // Arrange: Sixty geometric doublings reach 2^59, far beyond Int32.
      var options = CnfProcNodeRelSizeOpt.Default with { Steps = 60 };

      // Act/Assert: The overflowing step values are rejected.
      Assert.Throws<ArgumentOutOfRangeException>("Growth",
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed).Execute());
    }

    [Fact]
    public void Constructor_WithNullGraph_ThrowsArgumentNullException()
    {
      // Act/Assert: The pass refuses to be built around a missing graph.
      Assert.Throws<ArgumentNullException>("graph",
        () => new ProcNodeRelSize(null!, CnfProcNodeRelSizeOpt.Default, Seed));
    }

    [Fact]
    public void Constructor_WithNullOptions_ThrowsArgumentNullException()
    {
      // Act/Assert: The pass refuses missing options.
      Assert.Throws<ArgumentNullException>("options",
        () => new ProcNodeRelSize(CreateChainGraph(4), null!, Seed));
    }

    [Fact]
    public void Constructor_WithInvalidOptions_ThrowsBeforeExecute()
    {
      // Arrange: Options rejected by validation; the rules themselves are pinned by
      // CnfProcOptsTests.
      var options = CnfProcNodeRelSizeOpt.Default with { Steps = 0 };

      // Act/Assert: Construction alone rejects the options, before Execute can run.
      Assert.Throws<ArgumentOutOfRangeException>(
        () => new ProcNodeRelSize(CreateChainGraph(4), options, Seed));
    }
  }

  /// <summary>Tests for which values end up on the nodes.</summary>
  public sealed class DistributionTests
  {
    [Fact]
    public void Prepare_WithDefaults_ReturnsGeometricSteps()
    {
      // Act: Build the step values of the default options.
      var values = CnfProcNodeRelSizeOpt.Default.Prepare();

      // Assert: Three doublings from 1: 1, 2, 4.
      Assert.Equal(new[] { 1, 2, 4 }, values);
    }

    [Fact]
    public void Prepare_WithLinearCurve_GrowsAdditively()
    {
      // Arrange: Four linear steps from 2 with an increment of 3.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Steps = 4,
        Curve = EnRelSizeCurve.Linear,
        MinSize = 2,
        Growth = 3f,
      };

      // Act: Build the step values.
      var values = options.Prepare();

      // Assert: Each step adds the increment once.
      Assert.Equal(new[] { 2, 5, 8, 11 }, values);
    }

    [Fact]
    public void Execute_WithSingleStep_AssignsMinSizeToEveryNode()
    {
      // Arrange: One allowed step value - the only configuration without variation, so
      // bias has no effect and every node gets the single step regardless of bias.
      var options = new CnfProcNodeRelSizeOpt
      {
        Steps = 1,
        MinSize = 5,
        BiasRelationships = 0.6f,
        BiasPois = 0.6f,
      };
      var graph = CreateChainGraph(10);

      // Act: Run the pass; with a single step the bias has nothing to choose from.
      new ProcNodeRelSize(graph, options, Seed).Execute();

      // Assert: Every node uses the single step value, whatever the seed rolled.
      Assert.All(graph.Nodes, node => Assert.Equal(5, node.RelSize));
    }

    [Fact]
    public void Execute_WithFullSkewAndNoBias_AssignsOneSharedValue()
    {
      // Arrange: All probability mass sits on the dominant step and no bias tilts away.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 1f,
        BiasRelationships = 0f,
        BiasPois = 0f,
      };

      // Act/Assert: Whatever step each seed rolled, all of its nodes landed on it.
      for (var seed = 0; seed < 10; seed++)
      {
        var graph = CreateStarGraph(15);
        new ProcNodeRelSize(graph, options, seed).Execute();
        Assert.Single(graph.Nodes.Select(node => node.RelSize).Distinct());
      }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(10)]
    [InlineData(100)]
    public void Execute_WithDefaults_UsesOnlyStepValues(int nodeCount)
    {
      // Arrange: The default options define the set of allowed values.
      var expected = CnfProcNodeRelSizeOpt.Default.Prepare();

      // Act/Assert: Across many seeds only step values are ever assigned.
      for (var seed = 0; seed < 20; seed++)
      {
        var graph = CreateChainGraph(nodeCount);
        new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, seed).Execute();
        Assert.All(graph.Nodes, node => Assert.Contains(node.RelSize, expected));
      }
    }

    [Fact]
    public void Execute_WithZeroSkew_OverSeeds_ObservesEveryStepValue()
    {
      // Arrange: Flat base distribution without any bias to starve the extremes.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 0f,
        BiasRelationships = 0f,
        BiasPois = 0f,
      };
      var expected = options.Prepare();
      var seen = new HashSet<int>();

      // Act: Distribute many moderately sized graphs and collect every value used.
      for (var seed = 0; seed < 20; seed++)
      {
        var graph = CreateChainGraph(30);
        new ProcNodeRelSize(graph, options, seed).Execute();
        foreach (var node in graph.Nodes)
        {
          seen.Add(node.RelSize);
        }
      }

      // Assert: Every step value appeared at least once - none of them is starved out.
      Assert.All(expected, value => Assert.Contains(value, seen));
    }

    [Fact]
    public void Execute_WithDefaults_AcrossSeeds_ProducesVaryingSizes()
    {
      // Act: Distribute the default options over several seeds.
      var varyingGraphs = 0;
      for (var seed = 0; seed < 10; seed++)
      {
        var graph = CreateStarGraph(20);
        new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, seed).Execute();
        if (graph.Nodes.Select(node => node.RelSize).Distinct().Count() > 1) varyingGraphs++;
      }

      // Assert: The defaults vary sizes in almost every graph - a single dominant value
      // everywhere would defeat the purpose of the pass.
      Assert.True(varyingGraphs >= 8, $"Only {varyingGraphs} of 10 graphs used more than one size.");
    }

    [Fact]
    public void Execute_WithEmptyGraph_DoesNothing()
    {
      // Arrange: A graph without nodes or edges.
      var graph = new LilGraph();

      // Act: Distribute over the empty graph.
      new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, Seed).Execute();

      // Assert: Nothing appeared out of nowhere.
      Assert.Empty(graph.Nodes);
      Assert.Empty(graph.Edges);
    }
  }

  /// <summary>
  /// Tests that relationship and POI counts shift the likelihood toward larger sizes.
  /// </summary>
  public sealed class BiasTests
  {
    [Fact]
    public void Execute_WithRelationshipBias_MakesHubLargerThanLeavesOnAverage()
    {
      // Arrange: Star graph - one hub with the maximum degree, many leaves, no POIs, so
      // only the relationship bias can act.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 0f,
        BiasRelationships = 1f,
        BiasPois = 0f,
      };
      var hubTotal = 0;
      var leafTotal = 0;
      var leafSamples = 0;

      // Act: Average the assigned size of hub and leaves over many seeds.
      for (var seed = 0; seed < 100; seed++)
      {
        var graph = CreateStarGraph(12);
        new ProcNodeRelSize(graph, options, seed).Execute();
        hubTotal += graph.Nodes[0].RelSize;
        for (var i = 1; i < graph.Nodes.Count; i++)
        {
          leafTotal += graph.Nodes[i].RelSize;
          leafSamples++;
        }
      }

      // Assert: The hub averages clearly larger than the leaves.
      var hubAverage = hubTotal / 100.0;
      var leafAverage = leafTotal / (double)leafSamples;
      Assert.True(hubAverage > leafAverage, $"Hub average {hubAverage} is not above leaf average {leafAverage}.");
    }

    [Fact]
    public void Execute_WithPoiBias_MakesPoiNodeLargerThanOthersOnAverage()
    {
      // Arrange: Star graph with a single POI on the hub; relationship bias off, so
      // only the POI bias can act.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 0f,
        BiasRelationships = 0f,
        BiasPois = 1f,
      };
      var poiTotal = 0;
      var otherTotal = 0;
      var otherSamples = 0;

      // Act: Average the assigned size of the POI node and the rest over many seeds.
      for (var seed = 0; seed < 100; seed++)
      {
        var graph = CreateStarGraph(12, poiNodeIndex: 0, poiCount: 1);
        new ProcNodeRelSize(graph, options, seed).Execute();
        poiTotal += graph.Nodes[0].RelSize;
        for (var i = 1; i < graph.Nodes.Count; i++)
        {
          otherTotal += graph.Nodes[i].RelSize;
          otherSamples++;
        }
      }

      // Assert: The POI node averages clearly larger than the others.
      var poiAverage = poiTotal / 100.0;
      var otherAverage = otherTotal / (double)otherSamples;
      Assert.True(poiAverage > otherAverage, $"POI average {poiAverage} is not above other average {otherAverage}.");
    }

    [Fact]
    public void Execute_WithSeveralPois_PullsHarderThanSinglePoi()
    {
      // Arrange: Two POIs on the first node, one on the second, none elsewhere; only two
      // steps, so the comparison is a simple bigger/smaller likelihood.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Steps = 2,
        Skew = 0f,
        BiasRelationships = 0f,
        BiasPois = 1f,
      };
      var doublePoiTotal = 0;
      var singlePoiTotal = 0;

      // Act: Average the assigned size of both POI nodes over many seeds.
      for (var seed = 0; seed < 1000; seed++)
      {
        var graph = CreateChainGraph(10);
        graph.Nodes[0].Pois.Add(CreatePoi(0, 0));
        graph.Nodes[0].Pois.Add(CreatePoi(0, 1));
        graph.Nodes[1].Pois.Add(CreatePoi(1, 0));
        new ProcNodeRelSize(graph, options, seed).Execute();
        doublePoiTotal += graph.Nodes[0].RelSize;
        singlePoiTotal += graph.Nodes[1].RelSize;
      }

      // Assert: Two POIs (full normalization) pull harder than one (half normalization).
      var doubleAverage = doublePoiTotal / 1000.0;
      var singleAverage = singlePoiTotal / 1000.0;
      Assert.True(doubleAverage > singleAverage, $"Two-POI average {doubleAverage} is not above single-POI average {singleAverage}.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Execute_WithBias_PullsByThePlaceBetweenSmallestAndLargestCount(bool isOfRelationships)
    {
      // Arrange: Two sizes without skew. The first node's count lies in the middle, so neither end of the range is where the search
      // for it starts, and the smallest count is above 0. Nodes 0, 1 and 2 have 2, 1 and 3 relationships, or as many POIs.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Steps = 2, Skew = 0f, BiasRelationships = isOfRelationships ? 1f : 0f, BiasPois = isOfRelationships ? 0f : 1f,
      };
      var largest = options.Prepare()[1];
      const int seedCount = 4000;
      var largeCounts = new int[3];

      // Act: Count how often each node gets the larger size.
      for (var seed = 0; seed < seedCount; seed++)
      {
        var graph = new LilGraph { Nodes = [Node(0), Node(1), Node(2), Node(3), Node(4)] };
        if (isOfRelationships) graph.Edges.AddRange([CreateEdge(2, 0), CreateEdge(2, 1), CreateEdge(2, 3), CreateEdge(0, 4)]);
        else
        {
          int[] poiCounts = [2, 1, 3, 1, 1];
          for (var node = 0; node < poiCounts.Length; node++)
            for (var slot = 0; slot < poiCounts[node]; slot++) graph.Nodes[node].Pois.Add(CreatePoi(node, slot));
        }
        new ProcNodeRelSize(graph, options, seed).Execute();
        for (var node = 0; node < largeCounts.Length; node++)
          if (graph.Nodes[node].RelSize == largest) largeCounts[node]++;
      }

      // Assert: Each size weighs 0.5, and the larger one gains the bias times the place in the range: 0.5, 0 and 1.
      double[] expected = [1.0 / 1.5, 0.5, 1.5 / 2.0];
      for (var node = 0; node < expected.Length; node++)
      {
        var share = largeCounts[node] / (double)seedCount;
        Assert.True(Math.Abs(share - expected[node]) < 0.03, $"Node {node} was large in {share:P1} of the runs, expected {expected[node]:P1}.");
      }
    }

    [Fact]
    public void Execute_WithBias_StillAllowsAnyNodeAnySize()
    {
      // Arrange: Strong POI bias on one node of the graph.
      var options = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 0f,
        BiasRelationships = 0f,
        BiasPois = 1f,
      };
      var stepValues = options.Prepare();
      var sawSmallPoiNode = false;
      var sawLargePlainNode = false;

      // Act: Watch the extremes across many seeds.
      for (var seed = 0; seed < 50; seed++)
      {
        var graph = CreateStarGraph(10, poiNodeIndex: 0, poiCount: 1);
        new ProcNodeRelSize(graph, options, seed).Execute();
        if (graph.Nodes[0].RelSize == stepValues[0]) sawSmallPoiNode = true;
        for (var i = 1; i < graph.Nodes.Count; i++)
        {
          if (graph.Nodes[i].RelSize == stepValues[stepValues.Length - 1]) sawLargePlainNode = true;
        }
      }

      // Assert: Bias only shifts likelihood - both extremes stay reachable.
      Assert.True(sawSmallPoiNode, "The POI node never landed on the smallest step.");
      Assert.True(sawLargePlainNode, "No plain node ever landed on the largest step.");
    }

    [Fact]
    public void Execute_WithEqualPoiCounts_BiasChangesNothing()
    {
      // Arrange: No POIs anywhere, so the POI normalization has nothing to distinguish.
      var biased = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 0.4f,
        BiasRelationships = 0f,
        BiasPois = 1f,
      };
      var plain = biased with { BiasPois = 0f };

      // Act/Assert: The biased run matches the unbiased run for the same seed.
      for (var seed = 0; seed < 5; seed++)
      {
        var biasedGraph = CreateChainGraph(10);
        var plainGraph = CreateChainGraph(10);
        new ProcNodeRelSize(biasedGraph, biased, seed).Execute();
        new ProcNodeRelSize(plainGraph, plain, seed).Execute();
        Assert.Equal(GetAssignments(biasedGraph), GetAssignments(plainGraph));
      }
    }

    [Fact]
    public void Execute_WithEqualDegrees_BiasChangesNothing()
    {
      // Arrange: Cycle graph - every node has the same degree, so relationship
      // normalization has nothing to distinguish.
      var biased = CnfProcNodeRelSizeOpt.Default with
      {
        Skew = 0.4f,
        BiasRelationships = 1f,
        BiasPois = 0f,
      };
      var plain = biased with { BiasRelationships = 0f };

      // Act/Assert: The biased run matches the unbiased run for the same seed.
      for (var seed = 0; seed < 5; seed++)
      {
        var biasedGraph = CreateCycleGraph(10);
        var plainGraph = CreateCycleGraph(10);
        new ProcNodeRelSize(biasedGraph, biased, seed).Execute();
        new ProcNodeRelSize(plainGraph, plain, seed).Execute();
        Assert.Equal(GetAssignments(biasedGraph), GetAssignments(plainGraph));
      }
    }
  }

  /// <summary>Tests for reproducibility and isolation of the assignment.</summary>
  public sealed class DeterminismTests
  {
    [Fact]
    public void Execute_WithSameSeed_ProducesIdenticalAssignments()
    {
      // Act/Assert: The same graph distributed twice with the same seed - same identifiers with the same
      // sizes (the graph comparison covers each node's size).
      GraphTestAssert.AssertDeterministic(() =>
      {
        var graph = CreateStarGraph(12, poiNodeIndex: 3, poiCount: 2);
        new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, Seed).Execute();
        return graph;
      });
    }

    [Fact]
    public void Execute_WithFixedSeed_MatchesPinnedSizes()
    {
      // Arrange: A star graph with POIs on one node.
      var graph = CreateStarGraph(12, poiNodeIndex: 3, poiCount: 2);

      // Act: Distribute the sizes.
      new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, Seed).Execute();

      // Assert: The sizes in node order match the pinned draws, so the pass salt and draw order cannot
      // silently change.
      Assert.Equal("1,1,2,1,4,1,1,2,1,1,1,2", string.Join(",", graph.Nodes.Select(node => node.RelSize)));
    }

    [Fact]
    public void Execute_WithDifferentSeed_ProducesDifferentAssignments()
    {
      // Act/Assert: Same structure under seeds 1 and 2 - the dominant step and draws are seed-driven,
      // so the size sequences differ.
      GraphTestAssert.AssertSeedsVary(2, seed =>
      {
        var graph = CreateStarGraph(30);
        new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, seedGraph: seed).Execute();
        return string.Join(",", graph.Nodes.Select(node => node.RelSize));
      }, firstSeed: 1);
    }

    [Fact]
    public void Execute_IsIndependentOfNodeInsertionOrder()
    {
      // Arrange: Same graph twice, but the node and edge lists of the second one reversed.
      var original = CreateStarGraph(12, poiNodeIndex: 5, poiCount: 1);
      var reversed = CreateStarGraph(12, poiNodeIndex: 5, poiCount: 1);
      reversed.Nodes.Reverse();
      reversed.Edges.Reverse();

      // Act: Distribute both with the same seed.
      new ProcNodeRelSize(original, CnfProcNodeRelSizeOpt.Default, Seed).Execute();
      new ProcNodeRelSize(reversed, CnfProcNodeRelSizeOpt.Default, Seed).Execute();

      // Assert: Every identifier keeps the size it got regardless of list order.
      Assert.Equal(GetAssignments(original), GetAssignments(reversed));
    }

    [Fact]
    public void Execute_ModifiesOnlyRelSize()
    {
      // Arrange: Graph with known identifiers, edges and POIs, and a snapshot of them.
      var graph = CreateStarGraph(8, poiNodeIndex: 2, poiCount: 2);
      var nodeIdsBefore = graph.Nodes.Select(node => node.Id).ToList();
      var edgesBefore = graph.Edges.Select(edge => (edge.Id, edge.From, edge.To)).ToList();
      var poisBefore = graph.Nodes
        .SelectMany(node => node.Pois)
        .Select(poi => (poi.Id, poi.Type))
        .ToList();

      // Act: Distribute.
      new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, Seed).Execute();

      // Assert: Node order, edges and POIs are untouched; only sizes were rewritten.
      Assert.Equal(nodeIdsBefore, graph.Nodes.Select(node => node.Id).ToList());
      Assert.Equal(edgesBefore, graph.Edges.Select(edge => (edge.Id, edge.From, edge.To)).ToList());
      Assert.Equal(poisBefore, graph.Nodes.SelectMany(node => node.Pois).Select(poi => (poi.Id, poi.Type)).ToList());
    }

    [Fact]
    public void Execute_Twice_ProducesTheSameAssignment()
    {
      // Arrange: One graph distributed once.
      var graph = CreateStarGraph(12, poiNodeIndex: 4, poiCount: 1);
      new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, Seed).Execute();
      var firstRun = GetAssignments(graph);

      // Act: Distribute the very same graph again with the same inputs.
      new ProcNodeRelSize(graph, CnfProcNodeRelSizeOpt.Default, Seed).Execute();

      // Assert: Sizes do not feed back into the draws, so the second run produces the identical assignment again.
      Assert.Equal(firstRun, GetAssignments(graph));
    }
  }
}
