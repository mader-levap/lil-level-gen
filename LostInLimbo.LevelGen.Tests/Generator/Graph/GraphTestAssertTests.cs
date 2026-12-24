using LostInLimbo.LevelGen.Data.Result.Graph;
using Xunit.Sdk;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph;

/// <summary>
/// Tests the determinism helpers of <see cref="GraphTestAssert"/>: they pass on stable or seed-driven
/// outcomes and fail otherwise.
/// </summary>
public sealed class GraphTestAssertTests
{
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
