using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// Reads the brief of an area (<see cref="AreaBrief"/>). Reads only; deterministic, and independent of the order in which the
/// graph lists its nodes and edges.
/// </summary>
internal static class AreaBriefs
{
  /// <summary>The six faces of a cell, in the order of <see cref="AreaBrief.Envelope"/>.</summary>
  private static readonly EnMount[] Sides = [EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus, EnMount.Floor, EnMount.Ceiling];

  /// <summary>Read the brief of an area as the map is now.</summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="area">A live area of the context's map. With children, its cells are those of all of them.</param>
  /// <returns>The brief.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="InvalidOperationException">The area, or a passage into it, names a node, edge or POI the graph doesn't have.</exception>
  public static AreaBrief Read(MapBuildContext context, LilMapArea area)
  {
    if (context is null) throw new ArgumentNullException(nameof(context));
    if (area is null) throw new ArgumentNullException(nameof(area));

    var map = context.Map;
    var graph = context.Graph;
    var cells = CellsOf(map, area);
    var envelope = EnvelopeOf(map, area, cells);
    var held = new HashSet<Guid>(area.GraphNodeIds);
    var edges = area.GraphNodeIds.SelectMany(graph.EdgesOf).Distinct().OrderBy(edge => edge.Id).ToList();
    return new AreaBrief
    {
      Area = area,
      Cells = cells,
      Path = PathOf(context, area.Id),
      Degeneration = LevelMapQueries.ResolveDegeneration(map, area.Id),
      Tags = area.Tags.Select(id => map.Strings[id]).OrderBy(tag => tag, StringComparer.Ordinal).ToArray(),
      Nodes = area.GraphNodeIds.OrderBy(id => id).Select(graph.Node).ToArray(),
      InnerEdges = edges.Where(edge => held.Contains(edge.From) && held.Contains(edge.To)).ToArray(),
      OuterEdges = edges.Where(edge => !held.Contains(edge.From) || !held.Contains(edge.To)).ToArray(),
      Pois = area.PoiIds.OrderBy(id => id).Select(graph.Poi).ToArray(),
      Passages = map.Passages.Where(passage => !passage.Removed)
        .Select(passage => Pin(context, area, cells, envelope, passage)).OfType<PinnedPassage>().ToArray(),
      Features = map.Features.Where(feature => !feature.Removed && feature.SpaceId == area.SpaceId)
        .Select(feature => Pin(feature, cells)).OfType<PinnedFeature>().ToArray(),
      Envelope = envelope,
      Neighbors = NeighborsOf(context, envelope),
      Facades = FacadesOf(map, area),
    };
  }

  #region Look and place

  /// <summary>The resolved theme path of an area.</summary>
  /// <param name="context">Context of the step.</param>
  /// <param name="areaId">Id of the area; 0 for none.</param>
  /// <returns>The path; null without an area, or without a theme the catalog knows.</returns>
  public static ResolvedPath? PathOf(MapBuildContext context, int areaId) => areaId == 0 ? null
    : context.Themes.Resolver.Resolve(ThmPath.Of(context.Map, LevelMapQueries.ResolveTheme(context.Map, areaId)));

  /// <summary>The cells an area owns, by itself or through its descendants.</summary>
  private static CellMask CellsOf(LilMap map, LilMapArea area)
  {
    var mask = new CellMask(area.Bounds);
    if (area.Bounds is not { } bounds) return mask;
    var isUnder = new Dictionary<int, bool>();
    map.Spaces[area.SpaceId - 1].ForEachOwner(bounds, (cell, owner) =>
    {
      if (!isUnder.TryGetValue(owner, out var isOwn)) isUnder.Add(owner, isOwn = AreaTree.IsUnder(map, owner, area.Id));
      if (isOwn) mask.Add(cell);
    });
    return mask;
  }

  /// <summary>The outer faces of a set of cells, in the order <see cref="AreaBrief.Envelope"/> promises.</summary>
  private static IReadOnlyList<EnvelopeFace> EnvelopeOf(LilMap map, LilMapArea area, CellMask cells)
  {
    var accessor = map.Spaces[area.SpaceId - 1].CreateAccessor();
    var result = new List<EnvelopeFace>();
    foreach (var cell in cells.Cells())
      foreach (var mount in Sides)
      {
        var (face, side) = FaceAddressing.FaceOf(cell, mount);
        var other = face.GetCell(side.Opposite());
        if (cells.Contains(other)) continue;
        var owner = accessor.GetOwner(other);
        var beyond = !CoordinateLimits.IsCellInLimits(other) || accessor.GetCell(other).Fill == EnCellFill.Solid ? EnBeyond.Solid
          : owner == 0 ? EnBeyond.Void
          : map.Areas[owner - 1].Role == EnAreaRole.Reserved ? EnBeyond.Reserved
          : EnBeyond.Area;
        var value = accessor.GetFace(face);
        result.Add(new EnvelopeFace(face, side, beyond, owner, value.BoundaryType, value.Opening));
      }
    return result;
  }

  /// <summary>The areas behind the outer faces, by id.</summary>
  private static IReadOnlyDictionary<int, BriefNeighbor> NeighborsOf(MapBuildContext context, IReadOnlyList<EnvelopeFace> envelope)
  {
    var result = new SortedDictionary<int, BriefNeighbor>();
    foreach (var face in envelope)
      if (face.AreaId != 0 && !result.ContainsKey(face.AreaId))
        result.Add(face.AreaId, new BriefNeighbor(context.Map.Areas[face.AreaId - 1], PathOf(context, face.AreaId)));
    return result;
  }

  /// <summary>The facades of the nearest area, itself included, up the tree that has any and lies in the same space.</summary>
  private static IReadOnlyList<LilFacade> FacadesOf(LilMap map, LilMapArea area)
  {
    if (area.Facades.Count > 0) return area.Facades;
    foreach (var id in AreaTree.Ancestors(map, area.Id))
      if (map.Areas[id - 1] is { Facades.Count: > 0 } ancestor && ancestor.SpaceId == area.SpaceId) return ancestor.Facades;
    return [];
  }

  #endregion

  #region Pinned passages and features

  /// <summary>What a passage pins in an area; null when it doesn't lead into it.</summary>
  private static PinnedPassage? Pin(
    MapBuildContext context, LilMapArea area, CellMask cells, IReadOnlyList<EnvelopeFace> envelope, LilPassage passage)
  {
    var map = context.Map;
    if (OtherEnd(map, area, passage) is not { } other) return null;
    var touched = passage.Kind == EnPassageKind.Open ? BorderCells(map, area, envelope, passage) : ElementCells(map, area.SpaceId, passage);
    var own = InOrder(touched.Where(place => place.SpaceId == area.SpaceId && cells.Contains(place.Cell)).Select(place => place.Cell));
    if (own.Count == 0) return null;

    var edge = passage.GraphEdgeId is { } edgeId ? context.Graph.Edge(edgeId) : null;
    var nodes = edge is null ? NodesBeyond(map, touched, other) : new HashSet<Guid> { edge.From, edge.To };
    return new PinnedPassage
    {
      Passage = passage,
      OtherAreaId = other,
      Edge = edge,
      NodeIds = area.GraphNodeIds.Where(nodes.Contains).OrderBy(id => id).ToArray(),
      Cells = own,
      IsAnyCellEnough = passage.Kind == EnPassageKind.Open,
    };
  }

  /// <summary>
  /// The area at the far end of a passage that ends at this area or an ancestor of it; null for any other passage. When both
  /// ends do, one lies within the other, and the outer one is the far end.
  /// </summary>
  private static int? OtherEnd(LilMap map, LilMapArea area, LilPassage passage)
  {
    var (endsAtA, endsAtB) = (AreaTree.IsUnder(map, area.Id, passage.AreaA), AreaTree.IsUnder(map, area.Id, passage.AreaB));
    if (endsAtA && endsAtB) return AreaTree.IsUnder(map, passage.AreaA, passage.AreaB) ? passage.AreaB : passage.AreaA;
    return endsAtA ? passage.AreaB : endsAtB ? passage.AreaA : null;
  }

  /// <summary>Cells on both sides of a passage's openings and portals, and those its features are used from.</summary>
  private static List<(int SpaceId, LilPoint Cell)> ElementCells(LilMap map, int spaceId, LilPassage passage)
  {
    var result = new List<(int, LilPoint)>();
    foreach (var opening in map.Openings.LiveByIds(passage.OpeningIds))
      foreach (var side in new[] { EnFaceSide.A, EnFaceSide.B }) Add(opening.SpaceId, opening.Rect.GetCells(side));
    foreach (var portal in map.Portals.LiveByIds(passage.PortalIds))
      foreach (var end in new[] { portal.From, portal.To }) Add(end.SpaceId, end.Rect.GetCells(end.Side));
    foreach (var feature in map.Features.LiveByIds(passage.FeatureIds))
      foreach (var box in FootOf(feature).Concat(ArrivalOf(feature))) Add(feature.SpaceId, box);
    return result;

    void Add(int space, LilBox box)
    {
      foreach (var cell in box.Cells()) result.Add((space, cell));
    }
  }

  /// <summary>Cells on both sides of the faces an open passage leads through, those of the area's outer faces only.</summary>
  private static List<(int SpaceId, LilPoint Cell)> BorderCells(LilMap map, LilMapArea area, IReadOnlyList<EnvelopeFace> envelope, LilPassage passage)
  {
    var result = new List<(int, LilPoint)>();
    var space = map.Spaces[area.SpaceId - 1];
    if (passage.Region is not null && map.Areas[passage.AreaA - 1].SpaceId != area.SpaceId) return result;
    foreach (var outer in envelope)
    {
      if (outer.Beyond is EnBeyond.Void or EnBeyond.Solid) continue;
      if (passage.Region is { } region && !region.Contains(outer.Face)) continue;
      if (!PassageRealization.IsOpenBetween(map, space, passage, outer.Face)) continue;
      result.Add((area.SpaceId, outer.Face.GetCell(EnFaceSide.A)));
      result.Add((area.SpaceId, outer.Face.GetCell(EnFaceSide.B)));
    }
    return result;
  }

  /// <summary>
  /// Nodes on the far side of a passage: those of the leaves there that it touches, since they know best, otherwise those of the
  /// area at its far end.
  /// </summary>
  private static HashSet<Guid> NodesBeyond(LilMap map, List<(int SpaceId, LilPoint Cell)> touched, int other)
  {
    var owners = touched.Select(place => map.Spaces[place.SpaceId - 1].GetOwner(place.Cell)).Distinct().Where(owner => AreaTree.IsUnder(map, owner, other));
    var nodes = new HashSet<Guid>(owners.SelectMany(owner => map.Areas[owner - 1].GraphNodeIds));
    return nodes.Count > 0 ? nodes : [.. map.Areas[other - 1].GraphNodeIds];
  }

  /// <summary>What a feature pins in an area; null when none of its cells lie there.</summary>
  private static PinnedFeature? Pin(LilFeature feature, CellMask cells)
  {
    var foot = InOrder(FootOf(feature).SelectMany(box => box.Cells()).Where(cells.Contains));
    var arrival = InOrder(ArrivalOf(feature).SelectMany(box => box.Cells()).Where(cells.Contains));
    return foot.Count + arrival.Count == 0 ? null : new PinnedFeature(feature, foot, arrival);
  }

  /// <summary>
  /// The box of a feature and the cells it is climbed from: before the near end of stairs and ramps, before a ladder on a wall.
  /// What hangs free is climbed from any side, so no cell beside it is named.
  /// </summary>
  private static IEnumerable<LilBox> FootOf(LilFeature feature)
  {
    yield return feature.Box;
    if (feature.Direction is { } direction) yield return StairRules.Approach(feature.Box, direction);
    else if (feature.Mount is EnMount.XMinus or EnMount.XPlus or EnMount.YMinus or EnMount.YPlus)
    {
      var (face, side) = FaceAddressing.FaceOf(feature.Box.Min, feature.Mount);
      yield return LilBox.FromCell(feature.Box.Min.Move(face.Axis, side == EnFaceSide.A ? -1 : 1));
    }
  }

  /// <summary>The cells a feature arrives at: beyond the upper end of stairs and ramps, above a ladder or rope.</summary>
  private static IEnumerable<LilBox> ArrivalOf(LilFeature feature)
  {
    if (feature.Direction is { } direction)
    {
      var shape = feature.Shape == EnFeatureShape.None ? EnFeatureShape.Straight : feature.Shape; // a ramp runs like straight stairs
      yield return StairRules.Ends(feature.Box, direction, shape).Arrival;
    }
    else yield return new LilBox(feature.Box.Min with { Z = feature.Box.Max.Z }, feature.Box.Size with { Z = 1 });
  }

  /// <summary>Distinct cells in (Z, Y, X) order.</summary>
  private static IReadOnlyList<LilPoint> InOrder(IEnumerable<LilPoint> cells) =>
    cells.Distinct().OrderBy(cell => cell.Z).ThenBy(cell => cell.Y).ThenBy(cell => cell.X).ToArray();

  #endregion
}
