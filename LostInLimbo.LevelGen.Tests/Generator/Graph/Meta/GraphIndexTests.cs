using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

namespace LostInLimbo.LevelGen.Tests.Generator.Graph.Meta;

/// <summary>
/// Tests <see cref="GraphIndex"/>: identifier-sorted visit orders, node indexing and strict
/// endpoint resolution, per-node relationship counts and traversal lists.
/// </summary>
public sealed class GraphIndexTests
{
  /// <summary>Lowest of the three node identifiers: <c>Low &lt; Mid &lt; High</c>.</summary>
  private static readonly Guid Low = new("00000000-0000-0000-0000-000000000001");
  /// <summary>Middle identifier.</summary>
  private static readonly Guid Mid = new("00000000-0000-0000-0000-000000000002");
  /// <summary>Highest identifier.</summary>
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

      // Act/Assert: The missing endpoint is reported by its identifier.
      var exception = Assert.Throws<InvalidOperationException>(() => GraphIndex.ResolveEndpoints(indexById, edge));
      Assert.Contains(unknown.ToString(), exception.Message);
    }
  }

  /// <summary>Tests of the per-node relationship counts.</summary>
  public sealed class DegreeTests
  {
    /// <summary>Identifier of a node that is not in any test graph.</summary>
    private static readonly Guid Unknown = new("00000000-0000-0000-0000-0000000000ff");

    /// <summary>Creates an edge between two nodes; the identifier is irrelevant to counting, but unique within a graph.</summary>
    private static LilEdge Edge(int id, Guid from, Guid to) => new() { Id = GraphTestCreate.Id(id), From = from, To = to };

    [Fact]
    public void CountDegreesById_CountsBothEndsAndParallelEdges()
    {
      // Arrange: Low-Mid twice (parallel), Mid-High once, plus a node with no edges.
      var isolated = new Guid("00000000-0000-0000-0000-000000000004");
      var graph = new LilGraph
      {
        Nodes = [Node(High), Node(Low), Node(Mid), Node(isolated)],
        Edges = [Edge(101, Low, Mid), Edge(102, Mid, Low), Edge(103, Mid, High)],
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
        Edges = [unknownFrom ? Edge(101, Unknown, Low) : Edge(101, Low, Unknown)],
      };

      // Act: Count.
      var degrees = GraphIndex.CountDegreesById(graph);

      // Assert: Low counts the edge; the unknown node gains no entry.
      Assert.Equal(1, degrees[Low]);
      Assert.False(degrees.ContainsKey(Unknown), "Unknown node should get no degree entry.");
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
      graph.Edges.Add(Edge(101, Low, High));

      // Act: Count.
      var degrees = GraphIndex.CountDegreesByIndex(graph);

      // Assert: High and Low have 3, Mid has 2, in storage order.
      Assert.Equal([3, 3, 2], degrees);
    }

    [Fact]
    public void CountDegreesByIndex_WithUnknownEndpoint_ThrowsInvalidOperationException()
    {
      // Arrange: An edge to a node outside the graph.
      var graph = new LilGraph { Nodes = [Node(Low)], Edges = [Edge(101, Low, Unknown)] };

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

  /// <summary>Tests of the traversal lists: incident passages and neighbors.</summary>
  public sealed class TraversalListTests
  {
    /// <summary>Identifier of a node that is not in any test graph.</summary>
    private static readonly Guid Unknown = new("00000000-0000-0000-0000-0000000000ff");

    /// <summary>Isolated node of <see cref="CreateGraph"/>.</summary>
    private static readonly Guid Isolated = new("00000000-0000-0000-0000-000000000004");

    /// <summary>Two-way Low-Mid.</summary>
    private static readonly LilEdge TwoWay = new() { Id = new Guid("00000000-0000-0000-0000-0000000000a1"), From = Low, To = Mid };

    /// <summary>One-way Mid -> High.</summary>
    private static readonly LilEdge OneWay = new()
    {
      Id = new Guid("00000000-0000-0000-0000-0000000000a2"), From = Mid, To = High, Direction = EnPassageDirection.OneWay,
    };

    /// <summary>Two-way High-Low, stored after the others.</summary>
    private static readonly LilEdge Closing = new() { Id = new Guid("00000000-0000-0000-0000-0000000000a3"), From = High, To = Low };

    /// <summary>
    /// Creates Low, Mid, High and an isolated node, with <see cref="TwoWay"/>, <see cref="OneWay"/>,
    /// <see cref="Closing"/> and the given extra edges, in that order.
    /// </summary>
    private static LilGraph CreateGraph(params LilEdge[] extraEdges) => new()
    {
      Nodes = [Node(Low), Node(Mid), Node(High), Node(Isolated)],
      Edges = [TwoWay, OneWay, Closing, .. extraEdges],
    };

    [Fact]
    public void BuildIncidentEdges_Directed_UsesOneWayOnlyFromItsSource()
    {
      // Act: Directed lists.
      var incident = GraphIndex.BuildIncidentEdges(CreateGraph());

      // Assert: Two-way passages at both ends, the one-way only at Mid, edge list order, isolated node empty.
      Assert.Equal([TwoWay, Closing], incident[Low]);
      Assert.Equal([TwoWay, OneWay], incident[Mid]);
      Assert.Equal([Closing], incident[High]);
      Assert.Empty(incident[Isolated]);
    }

    [Fact]
    public void BuildIncidentEdges_Undirected_UsesOneWayFromBothEnds()
    {
      // Act: Undirected lists.
      var incident = GraphIndex.BuildIncidentEdges(CreateGraph(), undirected: true);

      // Assert: High now also lists the one-way passage.
      Assert.Equal([OneWay, Closing], incident[High]);
      Assert.Equal([TwoWay, OneWay], incident[Mid]);
    }

    [Fact]
    public void BuildIncidentEdges_WithFilter_DropsRejectedPassages()
    {
      // Act: Keep only two-way passages.
      var incident = GraphIndex.BuildIncidentEdges(CreateGraph(), edgeFilter: edge => edge.Direction == EnPassageDirection.Bidirectional);

      // Assert: The one-way passage is gone everywhere.
      Assert.Equal([TwoWay], incident[Mid]);
      Assert.DoesNotContain(incident.Values.SelectMany(list => list), edge => edge == OneWay);
    }

    [Fact]
    public void BuildIncidentEdges_SkipsUnknownEndpointsAndSelfLoops()
    {
      // Arrange: An edge to a node outside the graph and a self-loop.
      var dangling = new LilEdge { Id = new Guid("00000000-0000-0000-0000-0000000000b1"), From = Low, To = Unknown };
      var selfLoop = new LilEdge { Id = new Guid("00000000-0000-0000-0000-0000000000b2"), From = Isolated, To = Isolated };

      // Act: Build the lists.
      var incident = GraphIndex.BuildIncidentEdges(CreateGraph(dangling, selfLoop));

      // Assert: Neither edge appears, and no entry is created for the unknown node.
      Assert.Equal([TwoWay, Closing], incident[Low]);
      Assert.Empty(incident[Isolated]);
      Assert.False(incident.ContainsKey(Unknown), "Unknown node should get no incident entry.");
    }

    [Fact]
    public void BuildIncidentEdges_WithParallelPassage_KeepsBothInListOrder()
    {
      // Arrange: A second two-way Low-Mid passage after the others.
      var parallel = new LilEdge { Id = new Guid("00000000-0000-0000-0000-0000000000c1"), From = Mid, To = Low };

      // Act: Build the lists.
      var incident = GraphIndex.BuildIncidentEdges(CreateGraph(parallel));

      // Assert: Both passages, in list order.
      Assert.Equal([TwoWay, Closing, parallel], incident[Low]);
    }

    [Fact]
    public void BuildNeighbors_ReturnsOtherEndpointsInSameOrder()
    {
      // Act: Directed and undirected neighbors.
      var directed = GraphIndex.BuildNeighbors(CreateGraph());
      var undirected = GraphIndex.BuildNeighbors(CreateGraph(), undirected: true);

      // Assert: The other endpoint of every incident passage, for each node.
      Assert.Equal([Mid, High], directed[Low]);
      Assert.Equal([Low, High], directed[Mid]);
      Assert.Equal([Low], directed[High]);
      Assert.Empty(directed[Isolated]);
      Assert.Equal([Mid, Low], undirected[High]);
    }
  }
}
