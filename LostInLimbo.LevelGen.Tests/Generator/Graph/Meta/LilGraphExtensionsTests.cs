using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Meta;

/// <summary>
/// Tests <see cref="LilGraphExtensions.CollectRequiredPois"/>: every POI any passage condition requires, once.
/// </summary>
public sealed class LilGraphExtensionsTests
{
  [Fact]
  public void CollectRequiredPois_EmptyGraph_ReturnsEmptySet()
  {
    // Act/Assert: No passages, nothing required.
    Assert.Empty(new LilGraph().CollectRequiredPois());
  }

  [Fact]
  public void CollectRequiredPois_OnlyOpenPassages_ReturnsEmptySet()
  {
    // Arrange: A chain with open passages only.
    var graph = GraphTestCreate.CreateChainGraph(3);

    // Act/Assert: Open passages require nothing.
    Assert.Empty(graph.CollectRequiredPois());
  }

  [Fact]
  public void CollectRequiredPois_ConditionsOnSeveralEdges_CollectsEachPoiOnce()
  {
    // Arrange: Three passages; POI 10 is required twice, POI 11 once, one passage is open.
    var graph = new LilGraph();
    for (var id = 1; id <= 4; id++) graph.Nodes.Add(GraphTestCreate.Node(id));
    graph.Edges.Add(GraphTestCreate.Edge(101, 1, 2, conditions: [GraphTestCreate.Condition(10)]));
    graph.Edges.Add(GraphTestCreate.Edge(102, 2, 3));
    graph.Edges.Add(GraphTestCreate.Edge(103, 3, 4, conditions: [GraphTestCreate.Condition(10), GraphTestCreate.Condition(11)]));

    // Act: Collect the required POIs.
    var required = graph.CollectRequiredPois();

    // Assert: Both POIs, each once.
    Assert.Equal(2, required.Count);
    Assert.Contains(GraphTestCreate.Id(10), required);
    Assert.Contains(GraphTestCreate.Id(11), required);
  }

  [Fact]
  public void CollectRequiredPois_NullGraph_ThrowsArgumentNullException()
  {
    // Act/Assert: The graph is required and named.
    Assert.Throws<ArgumentNullException>("graph", () => LilGraphExtensions.CollectRequiredPois(null!));
  }
}
