using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests the graph index map builders read, <see cref="MapGraph"/>.</summary>
public sealed class MapGraphTests
{
  /// <summary>Numbers of ids made by <see cref="Id"/>.</summary>
  private static string Text(IEnumerable<Guid> ids) => string.Join(" ", ids.Select(id => int.Parse(id.ToString()[^12..])));

  /// <summary>The same graph with its nodes and edges listed the other way round.</summary>
  private static LilGraph Reversed(LilGraph graph) =>
    new() { Nodes = [.. graph.Nodes.AsEnumerable().Reverse()], Edges = [.. graph.Edges.AsEnumerable().Reverse()] };

  [Fact]
  public void Lists_AreSortedById_HoweverTheGraphListsThem()
  {
    var hub = GraphFixtures.Hub();
    foreach (var graph in new[] { hub, Reversed(hub) })
    {
      // Act: Index it.
      var index = new MapGraph(graph);

      // Assert: Nodes, edges, and the edges of each node, whichever end it is.
      Assert.Equal("1 2 3 4 5", Text(index.Nodes.Select(node => node.Id)));
      Assert.Equal("101 102 103 104", Text(index.Edges.Select(edge => edge.Id)));
      Assert.Equal("101 102 103 104", Text(index.EdgesOf(Id(1)).Select(edge => edge.Id)));
      Assert.Equal("103", Text(index.EdgesOf(Id(4)).Select(edge => edge.Id)));
      Assert.False(index.IsEmpty, "The graph has nodes.");
    }
  }

  [Fact]
  public void Lookups_FindEverythingById()
  {
    // Arrange: A graph with a POI in its last node.
    var graph = GraphFixtures.Locked();
    var index = new MapGraph(graph);

    // Act/Assert: The graph's own objects.
    Assert.Same(graph.Nodes[1], index.Node(Id(2)));
    Assert.Same(graph.Edges[1], index.Edge(Id(102)));
    Assert.Equal((graph.Nodes[2].Pois[0], graph.Nodes[2]), index.Poi(Id(GraphFixtures.Exit)));
  }

  [Fact]
  public void Lookups_OfUnknownIds_NameThem()
  {
    // Arrange: An id that is a node's, but no edge's or POI's, and one that is nobody's.
    var index = new MapGraph(GraphFixtures.Locked());

    // Act/Assert: Each says what is missing.
    Assert.Equal($"The graph has no node {Id(9)}.", Assert.Throws<InvalidOperationException>(() => index.Node(Id(9))).Message);
    Assert.Equal($"The graph has no node {Id(9)}.", Assert.Throws<InvalidOperationException>(() => index.EdgesOf(Id(9))).Message);
    Assert.Equal($"The graph has no edge {Id(1)}.", Assert.Throws<InvalidOperationException>(() => index.Edge(Id(1))).Message);
    Assert.Equal($"The graph has no POI {Id(1)}.", Assert.Throws<InvalidOperationException>(() => index.Poi(Id(1))).Message);
  }

  [Fact]
  public void EdgesOf_CountsParallelEdges_AndALoopOnce()
  {
    // Arrange: Two edges between the same nodes, and an edge from a node to itself.
    var graph = GraphFixtures.ParallelPlain();
    graph.Edges.Add(Edge(103, 2, 2));
    var index = new MapGraph(graph);

    // Act/Assert: Each edge once per node.
    Assert.Equal("101 102", Text(index.EdgesOf(Id(1)).Select(edge => edge.Id)));
    Assert.Equal("101 102 103", Text(index.EdgesOf(Id(2)).Select(edge => edge.Id)));
  }

  [Fact]
  public void RelScale_IsRelativeToTheSmallestNode()
  {
    // Arrange: Nodes of the sizes 4, 6 and 10.
    var index = new MapGraph(GraphFixtures.Graph([Node(1) with { RelSize = 6 }, Node(2) with { RelSize = 4 }, Node(3) with { RelSize = 10 }]));

    // Act/Assert: 1.5, 1 and 2.5 times the smallest.
    Assert.Equal(4, index.SmallestRelSize);
    Assert.Equal([1.5f, 1f, 2.5f], index.Nodes.Select(index.RelScale));
  }

  [Fact]
  public void Empty_HasNothing()
  {
    // Act/Assert: No nodes, no smallest size.
    Assert.True(MapGraph.Empty is { IsEmpty: true, Nodes.Count: 0, Edges.Count: 0, SmallestRelSize: 0 }, "The empty graph has something.");
  }

  [Fact]
  public void Constructor_OfABrokenGraph_Throws()
  {
    // Act/Assert: An edge to nowhere, two nodes with one id.
    Assert.Throws<InvalidOperationException>(() => new MapGraph(GraphFixtures.Graph([Node(1)], Edge(101, 1, 2))));
    Assert.Throws<ArgumentException>(() => new MapGraph(GraphFixtures.Graph([Node(1), Node(1)])));
  }
}
