using LostInLimbo.LevelGen.Api.Map;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Validator;

/// <summary>Object checks, second file: the area tree, ownership, entities, pieces and the order of id lists.</summary>
internal static partial class MapObjectChecks
{
  #region Area tree

  /// <summary>
  /// Where each area sits in the tree, found by walking up its parents (at most as many steps as there are
  /// areas): its depth, or −1 when the walk never reaches a root (it lies on or under a parent cycle).
  /// </summary>
  private static int[] TreeDepths(LilMap map)
  {
    var depths = new int[map.Areas.Count];
    for (var index = 0; index < map.Areas.Count; index++)
    {
      var steps = 0;
      var id = map.Areas[index].ParentId;
      while (id != 0 && steps < map.Areas.Count)
      {
        id = map.Areas[id - 1].ParentId;
        steps++;
      }
      depths[index] = id == 0 ? steps : -1;
    }
    return depths;
  }

  /// <summary>Whether an area lies on a parent cycle (walking up from it returns to it).</summary>
  private static bool IsOnCycle(LilMap map, int areaId)
  {
    var steps = 0;
    for (var id = map.Areas[areaId - 1].ParentId; id != 0 && steps < map.Areas.Count; id = map.Areas[id - 1].ParentId, steps++)
      if (id == areaId) return true;
    return false;
  }

  /// <summary>
  /// Enums, parent/child links, cycles and depth of every live area; removed areas list no live children and
  /// have no bounds.
  /// </summary>
  private static void CheckAreaTree(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var depths = TreeDepths(map);
    foreach (var area in map.Areas)
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Area(area.Id);
      var name = $"Area {area.Id}";
      if (area.Removed)
      {
        CheckRemovedArea(map, area, subject, issues);
        continue;
      }

      CheckEnum(EnumBytes<EnAreaState>.IsDefined((byte)area.State), $"{name} State", area.State, subject, issues);
      CheckEnum(EnumBytes<EnAreaRole>.IsDefined((byte)area.Role), $"{name} Role", area.Role, subject, issues);

      foreach (var childId in area.ChildIds)
      {
        var parentOfChild = map.Areas[childId - 1].ParentId;
        if (parentOfChild != area.Id)
          issues.Error(EnIssueCode.MapAreaTreeInvalid, $"{name} lists child {childId}, whose ParentId is {parentOfChild}.", subject, LilIssueSubject.Area(childId));
      }
      if (area.ParentId != 0 && !map.Areas[area.ParentId - 1].ChildIds.Contains(area.Id))
        issues.Error(EnIssueCode.MapAreaTreeInvalid, $"{name} names parent {area.ParentId}, which does not list it.", subject, LilIssueSubject.Area(area.ParentId));

      if (depths[area.Id - 1] < 0)
      {
        if (IsOnCycle(map, area.Id))
          issues.Error(EnIssueCode.MapAreaTreeInvalid, $"{name} lies on a cycle of parents.", subject);
      }
      else if (area.Depth != depths[area.Id - 1])
      {
        issues.Error(EnIssueCode.MapAreaDepthMismatch, $"{name} has Depth {area.Depth}; it lies {depths[area.Id - 1]} level(s) below its root.", subject);
      }
    }
  }

  /// <summary>A removed area lists no live child (its whole subtree is removed) and has no bounds.</summary>
  private static void CheckRemovedArea(LilMap map, LilMapArea area, LilIssueSubject subject, IssueCollector issues)
  {
    foreach (var childId in area.ChildIds)
    {
      // Ids of removed areas are not checked by stage 2, so guard the index.
      if (childId < 1 || childId > map.Areas.Count || map.Areas[childId - 1].Removed) continue;
      issues.Error(EnIssueCode.MapRemovedAreaInvalid, $"Removed area {area.Id} lists live child {childId}; a removed area's whole subtree is removed.",
        subject, LilIssueSubject.Area(childId));
      return;
    }
    if (area.Bounds is { } bounds)
      issues.Error(EnIssueCode.MapRemovedAreaInvalid, $"Removed area {area.Id} has Bounds {bounds}; removed areas have none.", subject);
  }

  /// <summary>Roles and states against live children; graph node ids; theme path.</summary>
  private static void CheckAreaContents(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var depths = TreeDepths(map);
    foreach (var area in MapObjects.Live(map.Areas))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Area(area.Id);
      var liveChildren = LiveChildren(map, area);

      var stateProblem =
        area.Role == EnAreaRole.Reserved && liveChildren.Count > 0 ? "is Reserved, so it is a leaf, but has live children"
        : area.State is EnAreaState.Planned or EnAreaState.Finalized && liveChildren.Count > 0 ? $"is {area.State}, so it has no live children, but has some"
        : area.State == EnAreaState.Expanded && liveChildren.Count == 0 ? "is Expanded, so it has live children, but has none"
        : null;
      if (stateProblem is not null)
        issues.Error(EnIssueCode.MapAreaStateInvalid, $"Area {area.Id} {stateProblem}.", subject);

      if (FindGraphNodeProblem(map, area, liveChildren) is { } nodeProblem)
        issues.Error(EnIssueCode.MapAreaGraphNodeIdsInvalid, $"Area {area.Id} GraphNodeIds: {nodeProblem}", subject);

      // ResolveTheme walks the parents and throws on a cycle (reported by CheckAreaTree).
      if (depths[area.Id - 1] >= 0 && (area.Zone != 0 || area.Subtheme != 0))
      {
        var path = LevelMapQueries.ResolveTheme(map, area.Id);
        if (area.Zone != 0 && path.Subtheme == 0)
          issues.Error(EnIssueCode.MapAreaThemePathInvalid, $"Area {area.Id} sets a zone, but no subtheme applies to it.", subject);
        else if (area.Subtheme != 0 && path.Theme == 0)
          issues.Error(EnIssueCode.MapAreaThemePathInvalid, $"Area {area.Id} sets a subtheme, but no theme applies to it.", subject);
      }
    }
  }

  /// <summary>The live areas an area lists as children.</summary>
  private static List<LilMapArea> LiveChildren(LilMap map, LilMapArea area)
  {
    var children = new List<LilMapArea>();
    foreach (var childId in area.ChildIds)
      if (!map.Areas[childId - 1].Removed) children.Add(map.Areas[childId - 1]);
    return children;
  }

  /// <summary>
  /// Why an area's graph node ids break the rules: strictly ascending and non-empty; at most one when
  /// <c>Finalized</c>; none when <c>Reserved</c>; the union of the live children's when <c>Expanded</c>.
  /// </summary>
  private static string? FindGraphNodeProblem(LilMap map, LilMapArea area, List<LilMapArea> liveChildren)
  {
    var ids = area.GraphNodeIds;
    for (var index = 0; index < ids.Count; index++)
    {
      if (ids[index] == Guid.Empty) return "an id is empty.";
      if (index > 0 && ids[index - 1].CompareTo(ids[index]) >= 0) return $"{ids[index]} does not follow {ids[index - 1]}; the list is sorted, without repeats.";
    }
    if (area.Role == EnAreaRole.Reserved && ids.Count > 0) return $"a Reserved area lists no nodes, but it lists {ids.Count}.";
    if (area.State == EnAreaState.Finalized && ids.Count > 1) return $"a Finalized area lists at most one node, but it lists {ids.Count}.";
    if (area.State != EnAreaState.Expanded) return null;

    var union = new SortedSet<Guid>();
    foreach (var child in liveChildren) union.UnionWith(child.GraphNodeIds);
    return union.SequenceEqual(ids) ? null : $"an Expanded area lists the union of its live children's nodes ({union.Count}), but its list differs ({ids.Count}).";
  }

  /// <summary>Every live area's bounds are tight; a live leaf without cells is a warning.</summary>
  private static void CheckAreaBounds(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var expectedBounds = TightBounds.OfAreas(map, cancellationToken);
    foreach (var area in MapObjects.Live(map.Areas))
    {
      var subject = LilIssueSubject.Area(area.Id);
      var expected = expectedBounds[area.Id - 1];
      if (area.Bounds != expected)
      {
        var subjects = new List<LilIssueSubject> { subject };
        if (area.Bounds is { } stored) subjects.Add(LilIssueSubject.Cells(area.SpaceId, stored));
        if (expected is { } tight) subjects.Add(LilIssueSubject.Cells(area.SpaceId, tight));
        issues.Error(EnIssueCode.MapAreaBoundsNotTight,
          $"Area {area.Id} has Bounds {Describe(area.Bounds)}; the cells it and its same-space descendants own span {Describe(expected)}.", subjects.ToArray());
      }

      if (expected is null && LiveChildren(map, area).Count == 0)
        issues.Warn(EnIssueCode.MapLeafWithoutCells, $"Leaf area {area.Id} owns no cells.", subject);
    }
  }

  #endregion

  #region Ownership

  /// <summary>
  /// Every owner entry of a live space names a live leaf of that space (one issue per space and owner, naming
  /// the first cell); every face with a boundary has an owned cell on at least one side.
  /// </summary>
  private static void CheckOwnership(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var space in MapObjects.Live(map.Spaces))
    {
      var reported = new HashSet<int>();
      foreach (var key in space.Owners.SortedKeys)
      {
        cancellationToken.ThrowIfCancellationRequested();
        if (!space.Owners.TryGet(key, out var chunk)) continue;
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          var owner = chunk.Owner[index];
          if (owner == 0 || reported.Contains(owner)) continue;
          var area = map.Areas[owner - 1];
          var problem = area.SpaceId != space.Id ? $"which lies in space {area.SpaceId}"
            : LiveChildren(map, area).Count > 0 ? "which is not a leaf" : null;
          if (problem is null) continue;
          reported.Add(owner);
          var cell = ChunkAddressing.CellAt(chunk.Origin, index);
          issues.Error(EnIssueCode.MapOwnerNotLiveLeaf, $"Cell {Format(cell)} of space {space.Id} is owned by area {owner}, {problem}.",
            LilIssueSubject.Area(owner), LilIssueSubject.Cell(space.Id, cell));
        }
      }

      var accessor = space.CreateAccessor();
      foreach (var key in space.Geometry.SortedKeys)
      {
        cancellationToken.ThrowIfCancellationRequested();
        if (!space.Geometry.TryGet(key, out var chunk)) continue;
        for (var faceIndex = 0; faceIndex < ChunkAddressing.FacesPerChunk; faceIndex++)
        {
          if (chunk.Faces[faceIndex].BoundaryType == 0) continue;
          var face = new LilFaceRef(ChunkAddressing.CellAt(chunk.Origin, faceIndex / 3), (EnDimension)(faceIndex % 3));
          if (IsOwned(ref accessor, face.GetCell(EnFaceSide.A)) || IsOwned(ref accessor, face.Cell)) continue;
          issues.Error(EnIssueCode.MapBoundaryWithoutOwnedCell, $"Face {Describe(face)} of space {space.Id} has a boundary but no owned cell on either side.",
            LilIssueSubject.Face(space.Id, face));
        }
      }
    }
  }

  /// <summary>Whether a cell is owned; a cell beyond the coordinate limits never is.</summary>
  private static bool IsOwned(ref SpaceAccessor accessor, LilPoint cell) =>
    CoordinateLimits.IsCellInLimits(cell) && accessor.GetOwner(cell) != 0;

  #endregion

  #region Entities

  /// <summary>Enums, anchor, position, key, POI link, mount plane and support of every live entity.</summary>
  private static void CheckEntities(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var poiOwners = new Dictionary<Guid, int>();
    foreach (var entity in MapObjects.Live(map.Entities))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Entity(entity.Id);
      var name = $"Entity {entity.Id}";
      var kindDefined = CheckEnum(EnumBytes<EnEntityKind>.IsDefined((byte)entity.Kind), $"{name} Kind", entity.Kind, subject, issues);
      var mountDefined = CheckEnum(EnumBytes<EnMount>.IsDefined((byte)entity.Mount), $"{name} Mount", entity.Mount, subject, issues);

      if (entity.Key == 0)
        issues.Error(EnIssueCode.MapEntityKeyMissing, $"{name} has no key.", subject);

      if (kindDefined && ((entity.Kind == EnEntityKind.Poi) != entity.PoiId.HasValue || entity.PoiId == Guid.Empty))
        issues.Error(EnIssueCode.MapEntityPoiMismatch,
          $"{name} is a {entity.Kind} with PoiId {entity.PoiId?.ToString() ?? "null"}; a non-empty PoiId is set exactly on POI entities.", subject);
      if (entity.PoiId is { } poiId && poiId != Guid.Empty)
      {
        if (poiOwners.TryGetValue(poiId, out var first))
          issues.Error(EnIssueCode.MapEntityPoiDuplicate, $"{name} realizes POI {poiId}, as entity {first} does.", LilIssueSubject.Entity(first), subject);
        else
          poiOwners.Add(poiId, entity.Id);
      }

      // An anchor outside the limits, or a position that is non-finite or outside them, is reported by the
      // geometry checks; the position rules here would only repeat it.
      if (!CoordinateLimits.IsCellInLimits(entity.Anchor)) continue;
      var finite = IsFinite(entity.Position.X) && IsFinite(entity.Position.Y) && IsFinite(entity.Position.Z)
        && CoordinateLimits.IsPositionInLimits(entity.Position);
      if (finite && !MapRules.IsInAnchorBox(entity.Position, entity.Anchor))
        issues.Error(EnIssueCode.MapEntityPositionOutsideAnchor, $"{name} Position {entity.Position} lies outside anchor cell {Format(entity.Anchor)}.", subject);

      CheckEntityAnchor(map, entity, subject, issues);
      if (!mountDefined || entity.Mount == EnMount.None) continue;
      if (finite && !MapRules.IsOnMountPlane(entity.Position, entity.Anchor, entity.Mount))
        issues.Error(EnIssueCode.MapEntityMountOffPlane, $"{name} Position {entity.Position} is off the plane of mount {entity.Mount} of its anchor cell.", subject);
      if (!MapRules.HasSupport(map, map.Spaces[entity.SpaceId - 1], entity.Anchor, entity.Mount))
        issues.Error(EnIssueCode.MapEntityMountUnsupported, $"{name} has no support at mount {entity.Mount} of cell {Format(entity.Anchor)}.",
          subject, LilIssueSubject.Cell(entity.SpaceId, entity.Anchor));
    }
  }

  /// <summary>The anchor lies inside the space bounds, in an owned, non-solid cell (one issue, first problem).</summary>
  private static void CheckEntityAnchor(LilMap map, LilEntity entity, LilIssueSubject subject, IssueCollector issues)
  {
    var space = map.Spaces[entity.SpaceId - 1];
    if (space.Bounds is not { } bounds) return; // a space without cells is reported by the geometry checks
    var problem = !bounds.Contains(entity.Anchor) ? $"lies outside the bounds of space {space.Id}"
      : space.GetCell(entity.Anchor).Fill == EnCellFill.Solid ? "is solid"
      : space.GetOwner(entity.Anchor) == 0 ? "is not owned"
      : null;
    if (problem is not null)
      issues.Error(EnIssueCode.MapEntityAnchorInvalid, $"Anchor cell {Format(entity.Anchor)} of entity {entity.Id} {problem}.",
        subject, LilIssueSubject.Cell(entity.SpaceId, entity.Anchor));
  }

  #endregion

  #region Pieces

  /// <summary>Source shape per kind and source object space; asset key, variant and scale.</summary>
  private static void CheckPieces(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    for (var index = 0; index < map.Pieces.Count; index++)
    {
      var piece = map.Pieces[index];
      var subject = LilIssueSubject.Piece(index);
      var name = $"Piece {index}";
      var source = piece.Source;
      if (CheckEnum(EnumBytes<EnPieceSource>.IsDefined((byte)source.Kind), $"{name} Source.Kind", source.Kind, subject, issues)
          && FindSourceProblem(map, piece) is { } problem)
        issues.Error(EnIssueCode.MapPieceSourceInvalid, $"{name} Source ({source.Kind}): {problem}", subject);

      var scale = piece.Scale;
      var scaleBad = IsFinite(scale.X) && IsFinite(scale.Y) && IsFinite(scale.Z) && (scale.X <= 0 || scale.Y <= 0 || scale.Z <= 0);
      var valueProblem = piece.AssetKey == 0 ? "has no asset key"
        : piece.Variant < 0 ? $"has Variant {piece.Variant}; variants are ≥ 0"
        : scaleBad ? $"has Scale {scale}; every component is > 0"
        : null;
      if (valueProblem is not null)
        issues.Error(EnIssueCode.MapPieceValueInvalid, $"{name} {valueProblem}.", subject);
    }
  }

  /// <summary>Why a piece's source breaks the source table, or names an object in another space.</summary>
  private static string? FindSourceProblem(LilMap map, LilPiece piece)
  {
    var source = piece.Source;
    var (needsBox, needsRect, needsId) = source.Kind switch
    {
      EnPieceSource.Cells => (true, false, false),
      EnPieceSource.Faces => (false, true, false),
      EnPieceSource.Opening or EnPieceSource.Feature or EnPieceSource.Entity => (false, false, true),
      _ => (false, false, false),
    };
    if (source.Box.HasValue != needsBox) return needsBox ? "Box is missing." : "Box is set, but this kind takes none.";
    if (source.Rect.HasValue != needsRect) return needsRect ? "Rect is missing." : "Rect is set, but this kind takes none.";
    if (!needsId) return source.Id == 0 ? null : $"Id is {source.Id}, but this kind takes none.";

    // Stage 2 made the object live.
    var spaceId = source.Kind switch
    {
      EnPieceSource.Opening => map.Openings[source.Id - 1].SpaceId,
      EnPieceSource.Feature => map.Features[source.Id - 1].SpaceId,
      _ => map.Entities[source.Id - 1].SpaceId,
    };
    return spaceId == piece.SpaceId ? null : $"{source.Kind.ToString().ToLowerInvariant()} {source.Id} lies in space {spaceId}, the piece in space {piece.SpaceId}.";
  }

  #endregion

  #region Ordering

  /// <summary>Id lists inside live objects are strictly ascending: area tags and children, passage elements.</summary>
  private static void CheckIdListOrder(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var area in MapObjects.Live(map.Areas))
    {
      CheckAscending(area.Tags, $"Area {area.Id} Tags", LilIssueSubject.Area(area.Id), issues);
      CheckAscending(area.ChildIds, $"Area {area.Id} ChildIds", LilIssueSubject.Area(area.Id), issues);
    }
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      var subject = LilIssueSubject.Passage(passage.Id);
      CheckAscending(passage.OpeningIds, $"Passage {passage.Id} OpeningIds", subject, issues);
      CheckAscending(passage.FeatureIds, $"Passage {passage.Id} FeatureIds", subject, issues);
      CheckAscending(passage.PortalIds, $"Passage {passage.Id} PortalIds", subject, issues);
    }
  }

  /// <summary>Reports a list that is not strictly ascending (one issue per list).</summary>
  private static void CheckAscending(List<int> list, string field, LilIssueSubject subject, IssueCollector issues)
  {
    for (var index = 1; index < list.Count; index++)
    {
      if (list[index - 1] < list[index]) continue;
      issues.Error(EnIssueCode.MapIdListNotAscending, $"{field}: {list[index]} does not follow {list[index - 1]}; the list is sorted, without repeats.", subject);
      return;
    }
  }

  #endregion

  /// <summary>Describes optional bounds for messages.</summary>
  private static string Describe(LilBox? box) =>
    box is { } value ? $"{Format(value.Min)} size {Format(value.Size)}" : "null";
}
