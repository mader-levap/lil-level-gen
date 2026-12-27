using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Internal.Generator.Graph.Meta;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// The level graph as map builders read it: nodes, edges and POIs by id, and the edges of each node. Read only.
/// </summary>
/// <remarks>
/// Built once per map generator, after the graph is finished, so it doesn't follow later changes. Every list is sorted by id, so
/// nothing depends on the order the graph lists things in. Empty for a map made without a graph.
/// </remarks>
internal sealed class MapGraph
{
  /// <summary>Nodes by id.</summary>
  private readonly Dictionary<Guid, LilNode> _nodes = [];

  /// <summary>Edges by id.</summary>
  private readonly Dictionary<Guid, LilEdge> _edges = [];

  /// <summary>POIs by id, each with the node that holds it.</summary>
  private readonly Dictionary<Guid, (LilPoi Poi, LilNode Node)> _pois = [];

  /// <summary>Edges touching each node, sorted by id.</summary>
  private readonly Dictionary<Guid, List<LilEdge>> _edgesOf = [];

  /// <summary>Index a graph.</summary>
  /// <param name="graph">The finished graph; may be empty.</param>
  /// <exception cref="ArgumentNullException"><paramref name="graph"/> is null.</exception>
  /// <exception cref="ArgumentException">Two nodes, edges or POIs share an id.</exception>
  /// <exception cref="InvalidOperationException">An edge names a node the graph doesn't have.</exception>
  public MapGraph(LilGraph graph)
  {
    if (graph is null) throw new ArgumentNullException(nameof(graph));
    Nodes = GraphIndex.NodeVisitOrder(graph).Select(index => graph.Nodes[index]).ToArray();
    Edges = GraphIndex.EdgeVisitOrder(graph).Select(index => graph.Edges[index]).ToArray();
    foreach (var node in Nodes)
    {
      _nodes.Add(node.Id, node);
      _edgesOf.Add(node.Id, []);
      foreach (var poi in node.Pois) _pois.Add(poi.Id, (poi, node));
    }

    var indexById = GraphIndex.IndexNodesById(graph);
    foreach (var edge in Edges)
    {
      _ = GraphIndex.ResolveEndpoints(indexById, edge);
      _edges.Add(edge.Id, edge);
      _edgesOf[edge.From].Add(edge);
      if (edge.To != edge.From) _edgesOf[edge.To].Add(edge);
    }
    SmallestRelSize = Nodes.Count == 0 ? 0 : Nodes.Min(node => node.RelSize);
  }

  /// <summary>A graph without nodes.</summary>
  public static MapGraph Empty { get; } = new(new LilGraph());

  /// <summary>All nodes, by id.</summary>
  public IReadOnlyList<LilNode> Nodes { get; }

  /// <summary>All edges, by id.</summary>
  public IReadOnlyList<LilEdge> Edges { get; }

  /// <summary>Whether there are no nodes.</summary>
  public bool IsEmpty => Nodes.Count == 0;

  /// <summary>The smallest <see cref="LilNode.RelSize"/> of all nodes; 0 without nodes.</summary>
  public int SmallestRelSize { get; }

  /// <summary>The node of an id.</summary>
  /// <param name="id">Node id.</param>
  /// <returns>The node.</returns>
  /// <exception cref="InvalidOperationException">The graph has no such node.</exception>
  public LilNode Node(Guid id) => _nodes.TryGetValue(id, out var node) ? node : throw Unknown("node", id);

  /// <summary>The edge of an id.</summary>
  /// <param name="id">Edge id.</param>
  /// <returns>The edge.</returns>
  /// <exception cref="InvalidOperationException">The graph has no such edge.</exception>
  public LilEdge Edge(Guid id) => _edges.TryGetValue(id, out var edge) ? edge : throw Unknown("edge", id);

  /// <summary>The POI of an id.</summary>
  /// <param name="id">POI id.</param>
  /// <returns>The POI and the node that holds it.</returns>
  /// <exception cref="InvalidOperationException">The graph has no such POI.</exception>
  public (LilPoi Poi, LilNode Node) Poi(Guid id) => _pois.TryGetValue(id, out var found) ? found : throw Unknown("POI", id);

  /// <summary>The edges touching a node, in either direction, by id; parallel edges each count.</summary>
  /// <param name="nodeId">Node id.</param>
  /// <returns>The edges; empty for an isolated node.</returns>
  /// <exception cref="InvalidOperationException">The graph has no such node.</exception>
  public IReadOnlyList<LilEdge> EdgesOf(Guid nodeId) => _edgesOf.TryGetValue(nodeId, out var edges) ? edges : throw Unknown("node", nodeId);

  /// <summary>
  /// How many times larger a node is than the smallest one: the one relative size used for floor area, because the plain
  /// <see cref="LilNode.RelSize"/> depends on the graph's configuration.
  /// </summary>
  /// <param name="node">A node of this graph.</param>
  /// <returns>The ratio, at least 1.</returns>
  public float RelScale(LilNode node) => (float)node.RelSize / Math.Max(1, SmallestRelSize);

  /// <summary>Error for an id the graph doesn't have.</summary>
  private static InvalidOperationException Unknown(string what, Guid id) => new(Invariant($"The graph has no {what} {id}."));
}
