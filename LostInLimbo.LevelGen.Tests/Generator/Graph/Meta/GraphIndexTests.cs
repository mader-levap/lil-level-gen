using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Meta;

/// <summary>
/// Tests <see cref="GraphIndex"/>: identifier-sorted visit orders, node indexing and strict
/// endpoint resolution, and per-node relationship counts.
/// </summary>
public sealed class GraphIndexTests
{
  /// <summary>Identifiers in ascending order: <c>Low &lt; Mid &lt; High</c>.</summary>
  private static readonly Guid Low = new("00000000-0000-0000-0000-000000000001");
  private static readonly Guid Mid = new("00000000-0000-0000-0000-000000000002");
  private static readonly Guid High = new("00000000-0000-0000-0000-000000000003");

  /// <summary>Creates a node with the given identifier and neutral required values.</summary>
  private static LilNode Node(Guid id) => new() { Id = id, RelSize = 1, MaxEdges = -1 };

  /// <summary>Creates a graph whose nodes are stored out of identifier order: High, Low, Mid.</summary>
  private static LilGraph CreateUnsortedGraph()
  {
    return new LilGraph
    {
      Nodes = [Node(High), Node(Low), Node(Mid)],
      Edges =
      [
        new LilEdge { Id = Mid, From = High, To = Low },
        new LilEdge { Id = High, From = Low, To = Mid },
        new LilEdge { Id = Low, From = Mid, To = High },
      ],
    };
  }

  /// <summary>Tests of the identifier-sorted visit orders.</summary>
  public sealed class VisitOrderTests
  {
    [Fact]
    public void NodeVisitOrder_WithUnsortedNodes_ReturnsIndicesInIdOrder()
    {
      // Act: Order the nodes stored as High, Low, Mid.
      var order = GraphIndex.NodeVisitOrder(CreateUnsortedGraph());

      // Assert: Indices of Low, Mid, High - independent of storage order.
      Assert.Equal([1, 2, 0], order);
    }

    [Fact]
    public void EdgeVisitOrder_WithUnsortedEdges_ReturnsIndicesInIdOrder()
    {
      // Act: Order the edges stored with identifiers Mid, High, Low.
      var order = GraphIndex.EdgeVisitOrder(CreateUnsortedGraph());

      // Assert: Indices of the Low, Mid, High edges.
      Assert.Equal([2, 0, 1], order);
    }

    [Fact]
    public void VisitOrders_WithEmptyGraph_ReturnEmptyLists()
    {
      // Arrange: Graph without nodes and edges.
      var graph = new LilGraph();

      // Act/Assert: Both orders are empty, not null.
      Assert.Empty(GraphIndex.NodeVisitOrder(graph));
      Assert.Empty(GraphIndex.EdgeVisitOrder(graph));
    }
  }

  /// <summary>Tests of node indexing and endpoint resolution.</summary>
  public sealed class IndexTests
  {
    [Fact]
    public void IndexNodesById_MapsEveryIdToItsStorageIndex()
    {
      // Act: Index the nodes stored as High, Low, Mid.
      var indexById = GraphIndex.IndexNodesById(CreateUnsortedGraph());

      // Assert: Every identifier points at its position in the node list.
      Assert.Equal(3, indexById.Count);
      Assert.Equal(0, indexById[High]);
      Assert.Equal(1, indexById[Low]);
      Assert.Equal(2, indexById[Mid]);
    }

    [Fact]
    public void IndexNodesById_WithDuplicateId_ThrowsArgumentException()
    {
      // Arrange: Two nodes sharing an identifier.
      var graph = new LilGraph { Nodes = [Node(Low), Node(Low)] };

      // Act/Assert: The duplicate is rejected.
      Assert.Throws<ArgumentException>(() => GraphIndex.IndexNodesById(graph));
    }

    [Fact]
    public void ResolveEndpoints_WithKnownNodes_ReturnsFromAndToIndices()
    {
      // Arrange: Index of the unsorted graph; its first edge leads High -> Low.
      var graph = CreateUnsortedGraph();
      var indexById = GraphIndex.IndexNodesById(graph);

      // Act: Resolve the first edge.
      var (from, to) = GraphIndex.ResolveEndpoints(indexById, graph.Edges[0]);

      // Assert: Storage indices of High and Low.
      Assert.Equal(0, from);
      Assert.Equal(1, to);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ResolveEndpoints_WithUnknownEndpoint_ThrowsInvalidOperationException(bool unknownFrom)
    {
      // Arrange: An edge with one endpoint outside the graph.
      var indexById = GraphIndex.IndexNodesById(CreateUnsortedGraph());
      var unknown = new Guid("00000000-0000-0000-0000-0000000000ff");
      var edge = unknownFrom
        ? new LilEdge { Id = Low, From = unknown, To = Low }
        : new LilEdge { Id = Low, From = Low, To = unknown };

      // Act/Assert: The missing endpoint is reported by name.
      var exception = Assert.Throws<InvalidOperationException>(() => GraphIndex.ResolveEndpoints(indexById, edge));
      Assert.Contains(unknown.ToString(), exception.Message);
    }
  }

  /// <summary>Tests of the per-node relationship counts.</summary>
  public sealed class DegreeTests
  {
    /// <summary>Identifier of a node that is not in any test graph.</summary>
    private static readonly Guid Unknown = new("00000000-0000-0000-0000-0000000000ff");

    /// <summary>Creates an edge between two nodes; the identifier is irrelevant to counting.</summary>
    private static LilEdge Edge(Guid from, Guid to) => new() { Id = Guid.NewGuid(), From = from, To = to };

    [Fact]
    public void CountDegreesById_CountsBothEndsAndParallelEdges()
    {
      // Arrange: Low-Mid twice (parallel), Mid-High once, plus a node with no edges.
      var isolated = new Guid("00000000-0000-0000-0000-000000000004");
      var graph = new LilGraph
      {
        Nodes = [Node(High), Node(Low), Node(Mid), Node(isolated)],
        Edges = [Edge(Low, Mid), Edge(Mid, Low), Edge(Mid, High)],
      };

      // Act: Count.
      var degrees = GraphIndex.CountDegreesById(graph);

      // Assert: Each end counts, the parallel pair counts twice, the isolated node is present with 0.
      Assert.Equal(4, degrees.Count);
      Assert.Equal(2, degrees[Low]);
      Assert.Equal(3, degrees[Mid]);
      Assert.Equal(1, degrees[High]);
      Assert.Equal(0, degrees[isolated]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CountDegreesById_WithUnknownEndpoint_CountsOnlyKnownEnd(bool unknownFrom)
    {
      // Arrange: One edge between Low and a node outside the graph.
      var graph = new LilGraph
      {
        Nodes = [Node(Low)],
        Edges = [unknownFrom ? Edge(Unknown, Low) : Edge(Low, Unknown)],
      };

      // Act: Count.
      var degrees = GraphIndex.CountDegreesById(graph);

      // Assert: Low counts the edge; the unknown node gains no entry.
      Assert.Equal(1, degrees[Low]);
      Assert.False(degrees.ContainsKey(Unknown));
    }

    [Fact]
    public void CountDegrees_WithEmptyGraph_ReturnEmpty()
    {
      // Act/Assert: Both variants return empty results.
      Assert.Empty(GraphIndex.CountDegreesById(new LilGraph()));
      Assert.Empty(GraphIndex.CountDegreesByIndex(new LilGraph()));
    }

    [Fact]
    public void CountDegreesByIndex_CountsInStorageOrder()
    {
      // Arrange: Unsorted graph (High, Low, Mid) with a triangle plus a second High-Low edge.
      var graph = CreateUnsortedGraph();
      graph.Edges.Add(Edge(Low, High));

      // Act: Count.
      var degrees = GraphIndex.CountDegreesByIndex(graph);

      // Assert: High and Low have 3, Mid has 2, in storage order.
      Assert.Equal([3, 3, 2], degrees);
    }

    [Fact]
    public void CountDegreesByIndex_WithUnknownEndpoint_ThrowsInvalidOperationException()
    {
      // Arrange: An edge to a node outside the graph.
      var graph = new LilGraph { Nodes = [Node(Low)], Edges = [Edge(Low, Unknown)] };

      // Act/Assert: The strict variant refuses it.
      Assert.Throws<InvalidOperationException>(() => GraphIndex.CountDegreesByIndex(graph));
    }

    [Fact]
    public void CountDegreesByIndex_WithDuplicateId_ThrowsArgumentException()
    {
      // Arrange: Two nodes sharing an identifier.
      var graph = new LilGraph { Nodes = [Node(Low), Node(Low)] };

      // Act/Assert: The strict variant refuses it.
      Assert.Throws<ArgumentException>(() => GraphIndex.CountDegreesByIndex(graph));
    }
  }
}
