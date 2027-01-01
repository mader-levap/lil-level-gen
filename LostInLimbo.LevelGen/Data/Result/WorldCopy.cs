using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;

namespace LostInLimbo.LevelGen.Data.Result;

/// <summary>
/// Creates deep copies of <see cref="LilWorld"/> data.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="LilWorld"/> is a mutable record: a plain <c>with</c> expression would only copy
/// the top-level references and leave the copy sharing its graph containers, map, stats
/// and nested lists with the source. This helper detaches every mutable part instead, so the
/// copy can be handed to consumers (e.g. <see cref="Api.LevelGenSession.World"/>) or
/// stored without either side being able to affect the other through shared state.
/// </para>
/// <para>
/// Maintenance rule: when mutable state is added to <see cref="LilWorld"/>, <see cref="LilWorldMeta"/>, <see cref="LilGraph"/>,
/// <see cref="LilNode"/>, <see cref="LilEdge"/>, <see cref="LilStats"/>, <see cref="LilMap"/> or a map record, extend
/// <see cref="Copy"/> accordingly so the detachment guarantee holds, and extend the binary world
/// format so the new state is saved too (versioning rule: see <c>WorldBinaryFormat</c>). Leaf records
/// (<see cref="LilPoi"/>, <see cref="LilCondition"/>, <see cref="LilStyle"/>) are immutable
/// (init-only), so they are shared and need no copying. The same goes for <see cref="LilWorldMeta.Props"/>,
/// <see cref="LilWorldMeta.Config"/> and <see cref="LilWorldMeta.Catalog"/>.
/// Note that <see cref="LilNode.Reach"/> and <see cref="LilNode.OpenReach"/> count as mutable
/// state even though their leaves are <see cref="Guid"/> values: the dictionary and all lists
/// must be detached too. Map records are copied with <c>with</c> plus fresh lists; spaces copy
/// their grids chunk by chunk (<see cref="LilSpace.DeepCopy"/>); struct values (<see cref="LilPortalEnd"/>,
/// <see cref="LilPieceSource"/>, boxes, rects) copy by value.
/// </para>
/// Deterministic: the copy preserves all values, identifiers and iteration order of the source.
/// </remarks>
public static class WorldCopy
{
  /// <summary>
  /// Creates a deep copy of the given world: the copy shares no mutable state with the source,
  /// so mutating either world cannot affect the other. Identifiers (node, edge and POI
  /// <see cref="Guid"/>s) and list contents are preserved, so the copy carries the same data
  /// and still satisfies the graph validation invariants.
  /// </summary>
  /// <param name="source">World to copy, or <see langword="null"/>.</param>
  /// <returns>
  /// A new <see cref="LilWorld"/> instance detached from <paramref name="source"/>, or
  /// <see langword="null"/> when <paramref name="source"/> is <see langword="null"/>.
  /// </returns>
  public static LilWorld? Copy(LilWorld? source)
  {
    if (source is null) return null;

    return new LilWorld
    {
      Phase = source.Phase,
      RunId = source.RunId,
      Meta = source.Meta with { },
      Graph = CopyGraph(source.Graph),
      Map = CopyMap(source.Map),
      Stats = source.Stats with { },
    };
  }

  /// <summary>
  /// Like <see cref="Copy"/>, with the map's revision bookkeeping reset: <see cref="LilMap.Revision"/> and
  /// <see cref="LilMap.RealizedRevision"/> are 0, and every chunk stamp of every space is 0 (the same chunks stay
  /// stamped). Everything else is preserved.
  /// </summary>
  /// <remarks>
  /// Revisions count edits and realizations, so they depend on where a run was paused: a run resumed step by step
  /// realizes at every pause and ends with higher revisions than one whole run of the same seed. Use this copy to
  /// compare such worlds by content. The source is not changed.
  /// </remarks>
  /// <param name="source">World to copy, or <see langword="null"/>.</param>
  /// <returns>The reset copy, or <see langword="null"/> when <paramref name="source"/> is <see langword="null"/>.</returns>
  public static LilWorld? CopyWithRevisionsReset(LilWorld? source)
  {
    var copy = Copy(source);
    if (copy is null) return null;

    copy.Map.Revision = 0;
    copy.Map.RealizedRevision = 0;
    foreach (var space in copy.Map.Spaces) space.ResetChunkRevisions();
    return copy;
  }

  /// <summary>
  /// Copies a graph with fresh node and edge lists. Nodes and edges are recreated via
  /// <c>with</c> so their mutable nested lists (<see cref="LilNode.Pois"/>,
  /// <see cref="LilEdge.Conditions"/>, <see cref="LilNode.OpenReach"/>) and dictionaries (<see cref="LilNode.Reach"/>) are
  /// detached as well; immutable leaf records inside them stay shared.
  /// </summary>
  /// <param name="source">Graph to copy. Must not be <see langword="null"/>.</param>
  /// <returns>A new <see cref="LilGraph"/> instance with fresh containers.</returns>
  private static LilGraph CopyGraph(LilGraph source)
  {
    var nodes = new List<LilNode>(source.Nodes.Count);
    foreach (var node in source.Nodes)
      nodes.Add(node with { Pois = [.. node.Pois], Reach = CopyReach(node.Reach), OpenReach = [.. node.OpenReach] });

    var edges = new List<LilEdge>(source.Edges.Count);
    foreach (var edge in source.Edges)
      edges.Add(edge with { Conditions = [.. edge.Conditions] });

    return new LilGraph { Nodes = nodes, Edges = edges };
  }

  /// <summary>
  /// Copies a reach dictionary with fresh inner lists, so neither the dictionary nor any
  /// required list is shared between source and copy.
  /// </summary>
  /// <param name="source">Reach dictionary to copy. Must not be <see langword="null"/>.</param>
  /// <returns>A new dictionary containing new lists with the same values.</returns>
  private static Dictionary<Guid, List<Guid>> CopyReach(Dictionary<Guid, List<Guid>> source)
  {
    var copy = new Dictionary<Guid, List<Guid>>(source.Count);
    foreach (var (startPoiId, required) in source)
      copy[startPoiId] = [.. required];

    return copy;
  }

  /// <summary>
  /// Copies a map: fresh lists everywhere, records recreated via <c>with</c> with their nested
  /// lists detached, spaces with copied grids. <see cref="LilCondition"/> locks are immutable and shared.
  /// </summary>
  /// <param name="source">Map to copy. Must not be <see langword="null"/>.</param>
  /// <returns>A new <see cref="LilMap"/> sharing no mutable state with <paramref name="source"/>.</returns>
  private static LilMap CopyMap(LilMap source)
  {
    return new LilMap
    {
      Strings = [.. source.Strings],
      Spaces = source.Spaces.ConvertAll(space => space.DeepCopy()),
      Areas = source.Areas.ConvertAll(area => area with
      {
        Tags = [.. area.Tags], GraphNodeIds = [.. area.GraphNodeIds], PoiIds = [.. area.PoiIds], ChildIds = [.. area.ChildIds],
        Facades = area.Facades.ConvertAll(facade => facade with { Bays = [.. facade.Bays] }),
      }),
      BoundaryTypes = source.BoundaryTypes.ConvertAll(type => type with { }),
      Finishes = source.Finishes.ConvertAll(finish => finish with { }),
      EntityTypes = source.EntityTypes.ConvertAll(type => type with { MapCollisions = [.. type.MapCollisions], Surfaces = [.. type.Surfaces], Holds = [.. type.Holds] }),
      Openings = source.Openings.ConvertAll(opening => opening with { Locks = [.. opening.Locks] }),
      Features = source.Features.ConvertAll(feature => feature with { }),
      Passages = source.Passages.ConvertAll(passage => passage with
      {
        OpeningIds = [.. passage.OpeningIds], FeatureIds = [.. passage.FeatureIds], PortalIds = [.. passage.PortalIds],
      }),
      Portals = source.Portals.ConvertAll(portal => portal with { }),
      Entities = source.Entities.ConvertAll(entity => entity with { }),
      ObjectLinks = source.ObjectLinks.ConvertAll(link => link with { }),
      Pieces = source.Pieces.ConvertAll(piece => piece with { }),
      Degeneration = source.Degeneration,
      Wear = source.Wear,
      RealizedRevision = source.RealizedRevision,
      Revision = source.Revision,
    };
  }
}
