using LostInLimbo.LevelGen.Data.Config.Graph.Proc;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Processors.Obstacler;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.Processors.Obstacler.ObstaclerTestSupport;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Processors.Obstacler;

/// <summary>
/// Tests <see cref="ObstaclePassMain"/> on its own: which cut it chooses, the stack limit and bypasses.
/// </summary>
/// <remarks>
/// Test graphs number their nodes from 1; the work index of a node is its number minus one,
/// the work index of a passage is its position in the passage list.
/// </remarks>
public sealed class ObstaclePassMainTests
{
  /// <summary>Number of seeds used by tests that depend on rolls.</summary>
  private const int Seeds = 40;

  /// <summary>Options without bypasses, so every passage of a chosen cut stays locked.</summary>
  private static readonly CnfProcObstaclePlacerOpt NoBypass =
    CnfProcObstaclePlacerOpt.Default with { ChanceSecretBypass = 0f, ChanceBypass = 0f };

  /// <summary>Lets the pass place one obstacle.</summary>
  /// <param name="graph">Graph to change in place.</param>
  /// <param name="options">Obstacle placer options.</param>
  /// <param name="seed">Graph sub-seed.</param>
  /// <param name="protectedNodes">Nodes that must not receive the solution; null protects nothing.</param>
  /// <returns>Work indices of the passages that got a new condition, ascending.</returns>
  private static List<int> PlaceOne(
    LilGraph graph, CnfProcObstaclePlacerOpt options, long seed = 42, bool[]? protectedNodes = null)
  {
    var before = graph.Edges.Select(edge => edge.Conditions.Count).ToList();
    new ObstaclePassMain(new ObstacleState(graph, options, seed), protectedNodes).Execute(1);

    var locked = new List<int>();
    for (var edge = 0; edge < before.Count; edge++)
    {
      if (graph.Edges[edge].Conditions.Count > before[edge]) locked.Add(edge);
    }

    return locked;
  }

  /// <summary>Tests arguments and cancellation.</summary>
  public sealed class ContractTests
  {
    [Fact]
    public void Constructor_WithBadArguments_Throws()
    {
      // Arrange: Graph of three nodes.
      var state = new ObstacleState(CreateLevel(3, 1, 3, Chain(3)), NoBypass, 42);

      // Act/Assert: Missing state and a flag list of the wrong length are rejected.
      Assert.Throws<ArgumentNullException>("state", () => new ObstaclePassMain(null!));
      Assert.Throws<ArgumentException>("protectedNodes", () => new ObstaclePassMain(state, [false, false]));
    }

    [Fact]
    public void Execute_WhenCanceled_ThrowsAndPlacesNothing()
    {
      // Arrange: Lockable chain, token canceled beforehand.
      var graph = CreateLevel(3, 1, 3, Chain(3));
      var pass = new ObstaclePassMain(new ObstacleState(graph, NoBypass, 42));

      // Act/Assert: Canceled before the first obstacle.
      Assert.Throws<OperationCanceledException>(() => pass.Execute(1, new CancellationToken(canceled: true)));
      Assert.All(graph.Edges, edge => Assert.Empty(edge.Conditions));
    }
  }

  /// <summary>Tests which cut is chosen.</summary>
  public sealed class ChoiceTests
  {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Execute_PrefersCutsWithANodeForTheSolution(bool secret)
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Chain 1 - 2 - 3 - 4; node 2 may not hold a solution, as it is secret or protected.
        var graph = CreateLevel(4, 1, 4, Chain(4));
        if (secret) MarkSecret(graph, 2);

        // Act: One obstacle.
        var locked = PlaceOne(graph, NoBypass, seed, secret ? null : [false, true, false, false]);

        // Assert: Only the last passage leaves a node besides the start.
        Assert.Equal([2], locked);
      }
    }

    [Fact]
    public void Execute_HalvesTheOddsPerCutCostHalving()
    {
      // Arrange: The dearer of two usable cuts costs exactly one halving more.
      const int seeds = 600;
      var options = NoBypass with
      {
        CutCostHalving = ObstacleWorkGraph.CostOpen - ObstacleWorkGraph.CostChokepoint,
      };
      var cheap = 0;
      for (var seed = 0; seed < seeds; seed++)
      {
        var graph = CreateLevel(4, 1, 4, new Passage(1, 2), new Passage(2, 3, Chokepoint: true), new Passage(3, 4));

        // Act: One obstacle.
        var locked = Assert.Single(PlaceOne(graph, options, seed));
        if (locked == 1) cheap++;
      }

      // Assert: Twice as likely as the other: two thirds of the seeds.
      Assert.InRange(cheap, 350, 450);
    }

    [Fact]
    public void Execute_WithHalvingZero_SharesTheOddsAmongTheCheapest()
    {
      // Arrange: Two equally cheap cuts and a dearer one.
      const int seeds = 400;
      var options = NoBypass with { CutCostHalving = 0f };
      var picks = new int[4];
      for (var seed = 0; seed < seeds; seed++)
      {
        var graph = CreateLevel(
          5, 1, 5,
          new Passage(1, 2), new Passage(2, 3, Chokepoint: true), new Passage(3, 4, Chokepoint: true), new Passage(4, 5));

        // Act: One obstacle.
        picks[Assert.Single(PlaceOne(graph, options, seed))]++;
      }

      // Assert: Half of the seeds each, the dearer cuts never.
      Assert.Equal(0, picks[0]);
      Assert.InRange(picks[1], 160, 240);
      Assert.Equal(seeds, picks[1] + picks[2]);
    }

    [Fact]
    public void Execute_WhenStackingIsForced_StacksOnTheFewestConditions()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Start and exit share node 1; two goal leaves behind passages with two and one conditions.
        var graph = CreateLevel(3, 1, 1, new Passage(1, 2, Conditions: 2), new Passage(1, 3, Conditions: 1));
        AddGoal(graph, 2);
        AddGoal(graph, 3);
        var options = NoBypass with { ChanceStack = 0f, FreeStackedConditions = 10 };

        // Act: One obstacle; no fresh cut exists.
        var locked = PlaceOne(graph, options, seed);

        // Assert: Whichever goal is tried first, the less loaded passage is taken.
        Assert.Equal([1], locked);
      }
    }

    [Fact]
    public void Execute_WhenNothingBetterIsLeft_PrefersStackingToACrampedCut()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Chain 1 - 2 - 3 with goals in 2 and 3. Locking the first passage leaves only the
        // start for the solution; the second one carries a condition already.
        var graph = CreateLevel(3, 1, 1, new Passage(1, 2), new Passage(2, 3, Conditions: 1));
        AddGoal(graph, 2);
        AddGoal(graph, 3);
        var options = NoBypass with { ChanceStack = 0f, FreeStackedConditions = 10 };

        // Act: One obstacle.
        var locked = PlaceOne(graph, options, seed);

        // Assert: Stacked, whichever goal is tried first.
        Assert.Equal([1], locked);
      }
    }
  }

  /// <summary>Tests which required node a later obstacle guards first.</summary>
  public sealed class NestingTests
  {
    [Theory]
    [InlineData(1f, true)]
    [InlineData(0f, false)]
    public void Execute_SecondObstacle_GuardsTheFirstOnesSolutionByItsChance(float chance, bool isNested)
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Leaves 2 and 3 at the start, and the way 1 - 4 - 5 to the exit. No solution may go into 1 or 4, so every one
        // goes into a leaf, and two obstacles fit on the way to the exit.
        var graph = CreateLevel(5, 1, 5, new Passage(1, 2), new Passage(1, 3), new Passage(1, 4), new Passage(4, 5));
        var options = NoBypass with { ChanceNestSolution = chance, ChanceStack = 0f };

        // Act: Two obstacles.
        var placed = new ObstaclePassMain(new ObstacleState(graph, options, seed), [true, false, false, true, false]).Execute(2);

        // Assert: One on the way to the exit; the other at the leaf with its solution, or also on the way.
        var locked = Enumerable.Range(0, 4).Where(edge => graph.Edges[edge].Conditions.Count > 0).ToList();
        Assert.True(placed == 2 && locked.Count == 2, $"Seed {seed}: placed {placed}, locked {string.Join(", ", locked)}.");
        if (!isNested)
        {
          Assert.Equal([2, 3], locked);
          continue;
        }
        var solution = graph.Edges[locked[1]].Conditions[0].RequiresPoi;
        var leaf = graph.Nodes.FindIndex(node => node.Pois.Any(poi => poi.Id == solution));
        Assert.True(locked[1] >= 2 && leaf == locked[0] + 1, $"Seed {seed}: locked {string.Join(", ", locked)}, the exit's solution in node {leaf + 1}.");
      }
    }
  }

  /// <summary>Tests the stack limit: stacked conditions against locked passages, with the new cut in place.</summary>
  public sealed class StackLimitTests
  {
    [Theory]
    [InlineData(1, 0, 0, 0.5f, true)] // Stacks 1 on 2 locked passages, one of them locked just now.
    [InlineData(1, 0, 0, 0.49f, false)]
    [InlineData(1, 1, 0, 1f, true)] // Stacks 2 on 2.
    [InlineData(1, 1, 0, 0.99f, false)]
    [InlineData(2, 0, 0, 1f, true)] // One stacked before, one now, on 2.
    [InlineData(2, 0, 0, 0.99f, false)]
    [InlineData(2, 0, 1, 0.5f, true)] // Same, one of them free.
    [InlineData(2, 0, 1, 0.49f, false)]
    [InlineData(2, 0, 2, 0f, true)] // Same, both free.
    [InlineData(2, 0, 1, 0f, false)]
    public void Execute_LocksWithinTheLimitOnly(int first, int second, int freeStacked, float maxStackLoad, bool expected)
    {
      // Arrange: Start and exit joined by two parallel passages with some conditions; both must be locked at once.
      var graph = CreateLevel(2, 1, 2, new Passage(1, 2, Conditions: first), new Passage(1, 2, Conditions: second));
      var options = NoBypass with { MaxStackLoad = maxStackLoad, FreeStackedConditions = freeStacked };

      // Act: One obstacle.
      var locked = PlaceOne(graph, options);

      // Assert: Locked together, or not at all.
      Assert.Equal(expected ? [0, 1] : [], locked);
    }
  }

  /// <summary>Tests which passages of a cut may be left open.</summary>
  public sealed class BypassTests
  {
    /// <summary>Options that leave a passage open whenever one may be.</summary>
    private static readonly CnfProcObstaclePlacerOpt AlwaysBypass = NoBypass with { ChanceBypass = 1f };

    [Theory]
    [InlineData(2, 3)]
    [InlineData(3, 2)]
    public void Execute_WithParallelPassages_LeavesNoneOpen(int secondFrom, int secondTo)
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: 2 - 3 joined by two passages, stored the same or opposite way round.
        var graph = CreateLevel(3, 1, 3, new Passage(1, 2), new Passage(2, 3), new Passage(secondFrom, secondTo));

        // Act: One obstacle.
        var locked = PlaceOne(graph, AlwaysBypass, seed);

        // Assert: An open door next to a locked one would make the obstacle meaningless.
        Assert.Equal([1, 2], locked);
      }
    }

    [Theory]
    [InlineData(2, 4, 3, 4)] // Both lead to the exit.
    [InlineData(4, 2, 4, 3)] // Both come from the exit.
    [InlineData(2, 4, 4, 3)] // One leads to the exit, one comes from it.
    public void Execute_WithPassagesSharingOneNode_LeavesOneOpen(int firstFrom, int firstTo, int secondFrom, int secondTo)
    {
      var open = new HashSet<int>();
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Ring 1 - 2 - 4 - 3 - 1 whose passages at the start are full, so the two at the exit form the only cut.
        var graph = CreateLevel(
          4, 1, 4,
          new Passage(1, 2, Conditions: 3), new Passage(1, 3, Conditions: 3),
          new Passage(firstFrom, firstTo), new Passage(secondFrom, secondTo));

        // Act: One obstacle.
        var locked = Assert.Single(PlaceOne(graph, AlwaysBypass, seed));

        // Assert: One of the two stays locked.
        Assert.InRange(locked, 2, 3);
        open.Add(locked);
      }

      // Assert: Either one may be the open one.
      Assert.Equal(2, open.Count);
    }
  }
}
