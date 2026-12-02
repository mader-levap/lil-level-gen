using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Graph;

namespace LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;

/// <summary>
/// Index-based lookups over a level graph shared by the processors: stable visit
/// orders, node index by identifier and strict edge-endpoint resolution.
/// </summary>
/// <remarks>
/// Indices are positions in <see cref="LilGraph.Nodes"/> and <see cref="LilGraph.Edges"/> at the
/// time of the call. The graph is only read. Deterministic: visit orders are sorted by
/// identifier, so they never depend on insertion or hash order.
/// </remarks>
internal static class GraphIndex
{
  /// <summary>
  /// Produces the node indices in ascending <see cref="LilNode.Id"/> order.
  /// </summary>
  /// <param name="graph">Graph to order.</param>
  /// <returns>Node indices sorted by identifier; empty for a node-less graph.</returns>
  public static List<int> NodeVisitOrder(LilGraph graph)
  {
    var order = Range(graph.Nodes.Count);
    order.Sort((left, right) => graph.Nodes[left].Id.CompareTo(graph.Nodes[right].Id));
    return order;
  }

  /// <summary>
  /// Produces the edge indices in ascending <see cref="LilEdge.Id"/> order.
  /// </summary>
  /// <param name="graph">Graph to order.</param>
  /// <returns>Edge indices sorted by identifier; empty for an edge-less graph.</returns>
  public static List<int> EdgeVisitOrder(LilGraph graph)
  {
    var order = Range(graph.Edges.Count);
    order.Sort((left, right) => graph.Edges[left].Id.CompareTo(graph.Edges[right].Id));
    return order;
  }

  /// <summary>
  /// Maps every node identifier to its index in <see cref="LilGraph.Nodes"/>.
  /// </summary>
  /// <param name="graph">Graph to index.</param>
  /// <returns>Node index per identifier.</returns>
  /// <exception cref="ArgumentException">Two nodes share an identifier.</exception>
  public static Dictionary<Guid, int> IndexNodesById(LilGraph graph)
  {
    var indexById = new Dictionary<Guid, int>(graph.Nodes.Count);
    for (var i = 0; i < graph.Nodes.Count; i++)
    {
      indexById.Add(graph.Nodes[i].Id, i);
    }

    return indexById;
  }

  /// <summary>
  /// Resolves both endpoints of an edge to node indices.
  /// </summary>
  /// <param name="indexById">Node index per identifier, from <see cref="IndexNodesById"/>.</param>
  /// <param name="edge">Edge to resolve.</param>
  /// <returns>Node indices of <see cref="LilEdge.From"/> and <see cref="LilEdge.To"/>.</returns>
  /// <exception cref="InvalidOperationException">The edge references a missing node.</exception>
  public static (int From, int To) ResolveEndpoints(Dictionary<Guid, int> indexById, LilEdge edge)
  {
    if (!indexById.TryGetValue(edge.From, out var from))
      throw new InvalidOperationException($"Edge {edge.Id} references unknown node {edge.From}.");
    if (!indexById.TryGetValue(edge.To, out var to))
      throw new InvalidOperationException($"Edge {edge.Id} references unknown node {edge.To}.");
    return (from, to);
  }

  /// <summary>
  /// Counts the relationships touching every node, keyed by node identifier. Lenient: an
  /// endpoint that is not in the graph is skipped, because the validator reports dangling
  /// edges separately and callers only need degrees for capacity checks.
  /// </summary>
  /// <param name="graph">Graph to count; only read.</param>
  /// <returns>
  /// Relationship count per node identifier; every node is present, an isolated one with 0.
  /// Each edge counts once at each end (parallel passages count twice, secret edges count).
  /// Nodes sharing an identifier share one count.
  /// </returns>
  public static Dictionary<Guid, int> CountDegreesById(LilGraph graph)
  {
    var degrees = new Dictionary<Guid, int>(graph.Nodes.Count);
    foreach (var node in graph.Nodes)
    {
      degrees[node.Id] = 0;
    }

    foreach (var edge in graph.Edges)
    {
      if (degrees.TryGetValue(edge.From, out var fromDegree)) degrees[edge.From] = fromDegree + 1;
      if (degrees.TryGetValue(edge.To, out var toDegree)) degrees[edge.To] = toDegree + 1;
    }

    return degrees;
  }

  /// <summary>
  /// Counts the relationships touching every node, by node index. Strict: every endpoint
  /// must resolve to a node.
  /// </summary>
  /// <param name="graph">Graph to count; only read.</param>
  /// <returns>
  /// Relationship count per index in <see cref="LilGraph.Nodes"/>. Each edge counts once at
  /// each end (parallel passages count twice, secret edges count).
  /// </returns>
  /// <exception cref="ArgumentException">Two nodes share an identifier.</exception>
  /// <exception cref="InvalidOperationException">An edge references a missing node.</exception>
  public static int[] CountDegreesByIndex(LilGraph graph)
  {
    var indexById = IndexNodesById(graph);
    var degrees = new int[graph.Nodes.Count];
    foreach (var edge in graph.Edges)
    {
      var (from, to) = ResolveEndpoints(indexById, edge);
      degrees[from]++;
      degrees[to]++;
    }

    return degrees;
  }

  /// <summary>
  /// Lists, per node, the passages a traversal may leave it by. A passage is always usable from
  /// <see cref="LilEdge.From"/>; from <see cref="LilEdge.To"/> only when it is bidirectional or
  /// <paramref name="undirected"/> is set.
  /// </summary>
  /// <remarks>
  /// Lenient: an edge with an endpoint outside the graph is skipped (the validator reports it).
  /// Self-loops are skipped, as they reach no other node. Edges keep their list order, so the
  /// result is deterministic.
  /// </remarks>
  /// <param name="graph">Graph to index; only read.</param>
  /// <param name="undirected">True to make every passage usable from both ends, ignoring its direction.</param>
  /// <param name="edgeFilter">
  /// Decides per passage whether it is usable (true); null keeps every passage. Evaluated once
  /// per passage with known, distinct endpoints, in list order.
  /// </param>
  /// <returns>
  /// Usable passages per node identifier; every node is present, an isolated one with an empty
  /// list. Nodes sharing an identifier share one list.
  /// </returns>
  public static Dictionary<Guid, List<LilEdge>> BuildIncidentEdges(
    LilGraph graph,
    bool undirected = false,
    Func<LilEdge, bool>? edgeFilter = null)
  {
    var incident = new Dictionary<Guid, List<LilEdge>>(graph.Nodes.Count);
    foreach (var node in graph.Nodes)
    {
      incident[node.Id] = [];
    }

    foreach (var edge in graph.Edges)
    {
      if (edge.From == edge.To) continue;
      if (!incident.TryGetValue(edge.From, out var fromList)) continue;
      if (!incident.TryGetValue(edge.To, out var toList)) continue;
      if (edgeFilter != null && !edgeFilter(edge)) continue;

      fromList.Add(edge);
      if (undirected || edge.Direction == EnPassageDirection.Bidirectional) toList.Add(edge);
    }

    return incident;
  }

  /// <summary>
  /// Lists, per node, the nodes a traversal can step to directly; the neighbor view of
  /// <see cref="BuildIncidentEdges"/>, with the same rules, keys and order.
  /// </summary>
  /// <param name="graph">Graph to index; only read.</param>
  /// <param name="undirected">True to make every passage usable from both ends, ignoring its direction.</param>
  /// <param name="edgeFilter">Decides per passage whether it is usable (true); null keeps every passage.</param>
  /// <returns>
  /// Neighbor identifiers per node identifier, one entry per usable passage (parallel passages
  /// repeat a neighbor); every node is present.
  /// </returns>
  public static Dictionary<Guid, List<Guid>> BuildNeighbors(
    LilGraph graph,
    bool undirected = false,
    Func<LilEdge, bool>? edgeFilter = null)
  {
    var incident = BuildIncidentEdges(graph, undirected, edgeFilter);
    var neighbors = new Dictionary<Guid, List<Guid>>(incident.Count);
    foreach (var pair in incident)
    {
      var list = new List<Guid>(pair.Value.Count);
      foreach (var edge in pair.Value)
      {
        // Self-loops are excluded, so the other endpoint is unambiguous.
        list.Add(edge.From == pair.Key ? edge.To : edge.From);
      }

      neighbors[pair.Key] = list;
    }

    return neighbors;
  }

  /// <summary>
  /// Creates the list <c>0, 1, ..., count - 1</c>.
  /// </summary>
  /// <param name="count">Number of indices.</param>
  /// <returns>Ascending indices.</returns>
  private static List<int> Range(int count)
  {
    var indices = new List<int>(count);
    for (var i = 0; i < count; i++)
    {
      indices.Add(i);
    }

    return indices;
  }
}
