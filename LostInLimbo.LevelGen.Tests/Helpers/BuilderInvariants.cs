using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Support.DebugCatalog;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>
/// What must hold for every map, whatever builders made it: while it is built, that the generator can go on, and at the end, that
/// the map can be played as its graph says. Only the end checks need a graph; a map whose root areas hold no nodes skips them.
/// </summary>
internal static class BuilderInvariants
{
  /// <summary>Assert that <see cref="FindStepProblems"/> finds nothing.</summary>
  /// <param name="map">The map after a step.</param>
  /// <param name="findBuilder">Finds the builder an area names.</param>
  public static void AssertStep(LilMap map, Func<string, AMapBuilder?> findBuilder) => AssertNone(FindStepProblems(map, findBuilder));

  /// <summary>Assert that <see cref="FindProblems"/> finds nothing.</summary>
  /// <param name="world">A world with a finished map.</param>
  public static void AssertHold(LilWorld world) => AssertNone(FindProblems(world));

  /// <summary>After every step: each pending area names a builder that can go on with it.</summary>
  /// <param name="map">The map after a step.</param>
  /// <param name="findBuilder">Finds the builder an area names.</param>
  /// <returns>The problems; empty when there are none.</returns>
  public static IReadOnlyList<string> FindStepProblems(LilMap map, Func<string, AMapBuilder?> findBuilder) =>
    Live(map.Areas).Where(area => area.State is EnAreaState.Planned or EnAreaState.Building && findBuilder(map.Strings[area.Builder]) is null)
      .Select(area => $"Area {area.Id} is {area.State}, but no builder is called '{map.Strings[area.Builder]}'.").ToList();

  /// <summary>
  /// At the end: no passage is left planned; and for a map made from a graph,
  /// <list type="number">
  /// <item>every node of an area is in a child, a leaf holds one node, and one without is reserved;</item>
  /// <item>the cells of a node are connected without passing through another;</item>
  /// <item>nodes are joined only where an edge says so, and every edge has a passage, a chokepoint exactly one;</item>
  /// <item>every passage joins the nodes of its edge, or lies within one node when it has none;</item>
  /// <item>direction, secrecy and conditions of an edge are on its passage and openings;</item>
  /// <item>every POI is handed down to one leaf, which holds its node, and its entity stands there.</item>
  /// </list>
  /// </summary>
  /// <param name="world">A world with a finished map.</param>
  /// <returns>The problems; empty when there are none.</returns>
  public static IReadOnlyList<string> FindProblems(LilWorld world)
  {
    var map = world.Map;
    var problems = Live(map.Passages).Where(passage => passage.State == EnPassageState.Planned)
      .Select(passage => $"Passage {passage.Id} is still planned.").ToList();
    var roots = Live(map.Areas).Where(area => area.ParentId == 0).ToList();
    if (roots.All(area => area.GraphNodeIds.Count == 0)) return problems;

    var unknown = UnknownIds(world).ToList();
    if (unknown.Count > 0) return [.. problems, .. unknown];
    var check = new Checker(world);
    return [.. problems, .. check.Areas(), .. check.Connections(), .. check.Passages(), .. check.Pois(roots)];
  }

  /// <summary>Fail with all problems.</summary>
  private static void AssertNone(IReadOnlyList<string> problems) => Assert.True(problems.Count == 0, string.Join("\n", problems));

  /// <summary>The objects that aren't removed.</summary>
  private static IEnumerable<T> Live<T>(IEnumerable<T> objects) where T : IMapObject => objects.Where(item => !item.Removed);

  /// <summary>Ids of the graph that areas and passages name and the graph doesn't have; the other checks rely on them.</summary>
  private static IEnumerable<string> UnknownIds(LilWorld world)
  {
    var nodes = world.Graph.Nodes.Select(node => node.Id).ToHashSet();
    var pois = world.Graph.Nodes.SelectMany(node => node.Pois).Select(poi => poi.Id).ToHashSet();
    var edges = world.Graph.Edges.Select(edge => edge.Id).ToHashSet();
    foreach (var area in Live(world.Map.Areas))
    {
      foreach (var id in area.GraphNodeIds.Where(id => !nodes.Contains(id)))
        yield return $"Area {area.Id} holds node {Short(id)}, which the graph doesn't have.";
      foreach (var id in area.PoiIds.Where(id => !pois.Contains(id))) yield return $"Area {area.Id} lists POI {Short(id)}, which the graph doesn't have.";
    }
    foreach (var passage in Live(world.Map.Passages))
      if (passage.GraphEdgeId is { } id && !edges.Contains(id)) yield return $"Passage {passage.Id} realizes edge {Short(id)}, which the graph doesn't have.";
  }

  /// <summary>The last group of an id without leading zeros, which is all of it in graphs made by hand.</summary>
  private static string Short(Guid id) => id.ToString()[^12..].TrimStart('0');

  /// <summary>Ids as text, sorted.</summary>
  private static string Text(IEnumerable<Guid> ids) => ids.Order().Select(Short).ToList() is { Count: > 0 } texts ? string.Join(", ", texts) : "none";

  /// <summary>The checks of a map made from a graph.</summary>
  private sealed class Checker
  {
    /// <summary>The map.</summary>
    private readonly LilMap _map;

    /// <summary>The graph.</summary>
    private readonly MapGraph _graph;

    /// <summary>Live areas without live children.</summary>
    private readonly IReadOnlyList<LilMapArea> _leaves;

    /// <summary>Node of each leaf that has one, by area id.</summary>
    private readonly Dictionary<int, Guid> _nodeOf;

    /// <summary>What each passage touches, by passage id: the leaves and what it pins there.</summary>
    private readonly ILookup<int, (LilMapArea Leaf, PinnedPassage Pin)> _touched;

    /// <summary>Prepare the checks.</summary>
    /// <param name="world">The world; every id its map takes from the graph is known.</param>
    public Checker(LilWorld world)
    {
      _map = world.Map;
      _graph = new MapGraph(world.Graph);
      _leaves = Live(_map.Areas).Where(area => !area.ChildIds.Any(id => !_map.Areas[id - 1].Removed)).ToList();
      _nodeOf = _leaves.Where(leaf => leaf.GraphNodeIds.Count > 0).ToDictionary(leaf => leaf.Id, leaf => leaf.GraphNodeIds[0]);
      var (config, catalog) = (CnfLevelGeneration.Default, world.Meta.Catalog ?? DebugThemeCatalog.Shared);
      var context = new MapBuildContext(_map, config, new LilStats(), 1, catalog, null, new MapBuildShared(_map, config, catalog, world.Graph));
      _touched = _leaves.SelectMany(leaf => AreaBriefs.Read(context, leaf).Passages.Select(pin => (Leaf: leaf, Pin: pin)))
        .ToLookup(entry => entry.Pin.Passage.Id);
    }

    /// <summary>1: Nodes are handed down to the leaves.</summary>
    public IEnumerable<string> Areas()
    {
      foreach (var area in Live(_map.Areas).Except(_leaves))
      {
        var handed = area.ChildIds.Select(id => _map.Areas[id - 1]).Where(child => !child.Removed).SelectMany(child => child.GraphNodeIds).ToHashSet();
        foreach (var id in area.GraphNodeIds.Where(id => !handed.Contains(id))) yield return $"Node {Short(id)} of area {area.Id} is in none of its children.";
      }
      foreach (var leaf in _leaves)
      {
        if (leaf.GraphNodeIds.Count > 1) yield return $"Leaf {leaf.Id} holds {leaf.GraphNodeIds.Count} nodes.";
        if (leaf.GraphNodeIds.Count == 0 && leaf.Role != EnAreaRole.Reserved) yield return $"Leaf {leaf.Id} holds no node, but is not reserved.";
      }
    }

    /// <summary>2 and the first half of 3: what is connected, cell by cell.</summary>
    public IReadOnlyList<string> Connections()
    {
      var problems = new SortedSet<string>(StringComparer.Ordinal);
      var parts = new Dictionary<(int Space, LilPoint Cell), (int Space, LilPoint Cell)>();
      foreach (var space in Live(_map.Spaces))
        if (space.Bounds is { } bounds)
          foreach (var cell in bounds.Cells())
            if (NodeAt(space, cell) is not null) parts.Add((space.Id, cell), (space.Id, cell));

      foreach (var (spaceId, cell) in parts.Keys.ToList())
      {
        var space = _map.Spaces[spaceId - 1];
        foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
        {
          var face = new LilFaceRef(cell, axis);
          var other = face.GetCell(EnFaceSide.A);
          if (!parts.ContainsKey((spaceId, other))) continue;
          var opening = space.GetFace(face).Opening is > 0 and var id ? _map.Openings[id - 1] : null;
          if (LevelMapQueries.BlocksMovement(_map, spaceId, face) || opening?.PassableFrom == EnOpeningPass.None) continue;
          var (nodeA, nodeB) = (NodeAt(space, other)!.Value, NodeAt(space, cell)!.Value);
          if (nodeA != nodeB)
          {
            if (!IsAllowed(space.GetOwner(other), space.GetOwner(cell), nodeA, nodeB, opening?.PassageId))
              problems.Add(
                $"Nodes {Text([nodeA, nodeB])} are joined between areas {space.GetOwner(other)} and {space.GetOwner(cell)} without a passage of an edge.");
          }
          else if (opening is null || (opening.PassableFrom == EnOpeningPass.Both && opening.Locks.Count == 0)) Join((spaceId, other), (spaceId, cell));
        }
      }
      foreach (var portal in Live(_map.Portals))
      {
        var ends = new[] { portal.From, portal.To }.Select(end => (end.SpaceId, end.Rect.GetCells(end.Side).Min)).ToArray();
        var nodes = ends.Select(end => NodeAt(_map.Spaces[end.SpaceId - 1], end.Min)).ToArray();
        if (nodes[0] is not { } from || nodes[1] is not { } to) continue;
        if (from == to) Join(ends[0], ends[1]);
        else if (!Live(_map.Passages).Any(passage => passage.PortalIds.Contains(portal.Id) && Joins(passage, from, to)))
          problems.Add($"Nodes {Text([from, to])} are joined by portal {portal.Id} without a passage of an edge.");
      }

      foreach (var node in parts.Keys.GroupBy(place => NodeAt(_map.Spaces[place.Space - 1], place.Cell)!.Value))
      {
        var count = node.Select(Find).Distinct().Count();
        if (count > 1) problems.Add($"Node {Short(node.Key)} falls into {count} parts.");
      }
      return [.. problems];

      (int, LilPoint) Find((int, LilPoint) place)
      {
        while (parts[place] != place) place = parts[place] = parts[parts[place]];
        return place;
      }

      void Join((int, LilPoint) first, (int, LilPoint) second) => parts[Find(first)] = Find(second);
    }

    /// <summary>The second half of 3, 4 and 5: what each passage and each edge became.</summary>
    public IEnumerable<string> Passages()
    {
      foreach (var passage in Live(_map.Passages))
      {
        var touched = _touched[passage.Id].Where(entry => _nodeOf.ContainsKey(entry.Leaf.Id)).ToList();
        if (passage.GraphEdgeId is not { } edgeId)
        {
          var nodes = touched.Select(entry => _nodeOf[entry.Leaf.Id]).Distinct().ToList();
          if (nodes.Count > 1 && passage.Kind != EnPassageKind.Open) yield return $"Passage {passage.Id} has no edge, but joins the nodes {Text(nodes)}.";
          continue;
        }

        var edge = _graph.Edge(edgeId);
        var (atA, atB) = (NodesAt(touched, passage.AreaA), NodesAt(touched, passage.AreaB));
        if (!IsOf(atA, edge.From) || !IsOf(atB, edge.To))
        {
          if (!IsOf(atA, edge.To) || !IsOf(atB, edge.From))
            yield return
              $"Passage {passage.Id} realizes edge {Short(edgeId)} from {Short(edge.From)} to {Short(edge.To)}, but joins {Text(atA)} to {Text(atB)}.";
          else if (edge.Direction == EnPassageDirection.OneWay) yield return $"Passage {passage.Id} leads against its edge {Short(edgeId)}.";
        }
        if (passage.Direction != edge.Direction) yield return $"Passage {passage.Id} is {passage.Direction}, but its edge is {edge.Direction}.";
        if (passage.Secret != edge.Secret) yield return $"Passage {passage.Id} is {(edge.Secret ? "not " : "")}secret, unlike its edge.";
        foreach (var problem in Openings(passage, edge)) yield return problem;

        // An open border may reach beyond the edge's nodes; whether that joins others is checked cell by cell.
        bool IsOf(HashSet<Guid> nodes, Guid node) => passage.Kind == EnPassageKind.Open ? nodes.Contains(node) : nodes.SetEquals([node]);
      }
      foreach (var edge in _graph.Edges)
      {
        var count = Live(_map.Passages).Count(passage => passage.GraphEdgeId == edge.Id);
        if (count == 0) yield return $"Edge {Short(edge.Id)} has no passage.";
        if (count > 1 && edge.Chokepoint) yield return $"Edge {Short(edge.Id)} is a chokepoint, but has {count} passages.";
      }
    }

    /// <summary>6: POIs are handed down and stand where they are listed.</summary>
    /// <param name="roots">The live root areas.</param>
    public IEnumerable<string> Pois(IReadOnlyList<LilMapArea> roots)
    {
      var listed = roots.SelectMany(root => root.PoiIds).ToHashSet();
      foreach (var poi in roots.SelectMany(root => root.GraphNodeIds).Distinct().SelectMany(id => _graph.Node(id).Pois))
        if (!listed.Contains(poi.Id)) yield return $"POI {Short(poi.Id)} is listed by no root area.";
      foreach (var area in Live(_map.Areas).Except(_leaves))
      {
        var handed = area.ChildIds.Select(id => _map.Areas[id - 1]).Where(child => !child.Removed).SelectMany(child => child.PoiIds).ToList();
        if (!handed.Order().SequenceEqual(area.PoiIds.Order()))
          yield return $"Area {area.Id} lists the POIs {Text(area.PoiIds)}, but its children list {Text(handed)}.";
      }
      foreach (var leaf in _leaves)
        foreach (var id in leaf.PoiIds)
        {
          if (!leaf.GraphNodeIds.Contains(_graph.Poi(id).Node.Id)) yield return $"Leaf {leaf.Id} lists POI {Short(id)}, but not its node.";
          var stands = Live(_map.Entities).Where(entity => entity.PoiId == id)
            .Select(entity => _map.Spaces[entity.SpaceId - 1].GetOwner(entity.Anchor)).ToList();
          if (!stands.SequenceEqual([leaf.Id]))
            yield return $"POI {Short(id)} of leaf {leaf.Id} stands in: {(stands.Count == 0 ? "none" : string.Join(", ", stands))}.";
        }
    }

    /// <summary>5 for the openings of a passage.</summary>
    private IEnumerable<string> Openings(LilPassage passage, LilEdge edge)
    {
      var openings = Live(_map.Openings).Where(opening => passage.OpeningIds.Contains(opening.Id)).ToList();
      if (openings.Count == 0 && (edge.Secret || edge.Conditions.Count > 0)) yield return $"Passage {passage.Id} has no opening to be locked or secret.";
      foreach (var opening in openings)
      {
        if (opening.Secret != edge.Secret) yield return $"Opening {opening.Id} is {(edge.Secret ? "not " : "")}secret, unlike its edge.";
        if (!Sorted(opening.Locks).SequenceEqual(Sorted(edge.Conditions))) yield return $"Opening {opening.Id} has other conditions than its edge.";
      }

      static IEnumerable<LilCondition> Sorted(IEnumerable<LilCondition> conditions) =>
        conditions.OrderBy(condition => condition.Type).ThenBy(condition => condition.RequiresPoi);
    }

    /// <summary>The nodes a passage touches at one of its ends.</summary>
    private HashSet<Guid> NodesAt(IEnumerable<(LilMapArea Leaf, PinnedPassage Pin)> touched, int endId) =>
      touched.Where(entry => AreaTree.IsUnder(_map, entry.Leaf.Id, endId)).Select(entry => _nodeOf[entry.Leaf.Id]).ToHashSet();

    /// <summary>The node of the leaf a cell belongs to; null for a solid cell or one without a node.</summary>
    private Guid? NodeAt(LilSpace space, LilPoint cell) =>
      space.GetCell(cell).Fill != EnCellFill.Solid && _nodeOf.TryGetValue(space.GetOwner(cell), out var node) ? node : null;

    /// <summary>
    /// Whether two nodes may be joined at a face between two leaves: by the passage of the opening there, otherwise by a
    /// passage between the two leaves that needs no opening.
    /// </summary>
    private bool IsAllowed(int ownerA, int ownerB, Guid nodeA, Guid nodeB, int? passageId) => passageId is { } id
      ? id > 0 && Joins(_map.Passages[id - 1], nodeA, nodeB)
      : Live(_map.Passages).Any(passage => passage.Kind is EnPassageKind.Open or EnPassageKind.Stairs or EnPassageKind.Climb
        && Joins(passage, nodeA, nodeB) && MapRules.AreOwnersBetween(_map, ownerA, ownerB, passage));

    /// <summary>Whether a passage realizes an edge between two nodes.</summary>
    private bool Joins(LilPassage passage, Guid first, Guid second) =>
      passage.GraphEdgeId is { } id && _graph.Edge(id) is var edge && ((edge.From, edge.To) == (first, second) || (edge.To, edge.From) == (first, second));
  }
}
