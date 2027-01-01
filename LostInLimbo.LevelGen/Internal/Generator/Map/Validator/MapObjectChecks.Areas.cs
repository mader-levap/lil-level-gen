using LostInLimbo.LevelGen.Api.Map;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Editor;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using LostInLimbo.LevelGen.Internal.Serialization;
using LostInLimbo.LevelGen.Internal.Utils;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;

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
      depths[index] = AreaTree.TryGetDepth(map, index + 1, out var depth) ? depth : -1;
    return depths;
  }

  /// <summary>Whether an area lies on a parent cycle (walking up from it returns to it).</summary>
  private static bool IsOnCycle(LilMap map, int areaId)
  {
    foreach (var id in AreaTree.Ancestors(map, areaId))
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
      if (area.Removed)
      {
        CheckRemovedArea(map, area, subject, issues);
        continue;
      }

      CheckEnum(area.State, new FieldName("Area", area.Id, "State"), subject, issues);
      CheckEnum(area.Role, new FieldName("Area", area.Id, "Role"), subject, issues);

      foreach (var childId in area.ChildIds)
      {
        var parentOfChild = map.Areas[childId - 1].ParentId;
        if (parentOfChild != area.Id)
          issues.Error(EnIssueCode.MapAreaTreeInvalid,
            Invariant($"Area {area.Id} lists child {childId}, whose ParentId is {parentOfChild}."), subject, LilIssueSubject.Area(childId));
      }
      if (area.ParentId != 0 && !map.Areas[area.ParentId - 1].ChildIds.Contains(area.Id))
        issues.Error(EnIssueCode.MapAreaTreeInvalid,
          Invariant($"Area {area.Id} names parent {area.ParentId}, which does not list it."), subject, LilIssueSubject.Area(area.ParentId));

      if (depths[area.Id - 1] < 0)
      {
        if (IsOnCycle(map, area.Id))
          issues.Error(EnIssueCode.MapAreaTreeInvalid, Invariant($"Area {area.Id} lies on a cycle of parents."), subject);
      }
      else if (area.Depth != depths[area.Id - 1])
      {
        issues.Error(EnIssueCode.MapAreaDepthMismatch,
          Invariant($"Area {area.Id} has Depth {area.Depth}; it lies {depths[area.Id - 1]} level(s) below its root."), subject);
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
      issues.Error(EnIssueCode.MapRemovedAreaInvalid,
        Invariant($"Removed area {area.Id} lists live child {childId}; a removed area's whole subtree is removed."),
        subject, LilIssueSubject.Area(childId));
      return;
    }
    if (area.Bounds is { } bounds)
      issues.Error(EnIssueCode.MapRemovedAreaInvalid, Invariant($"Removed area {area.Id} has Bounds {bounds}; removed areas have none."), subject);
  }

  /// <summary>Degeneration of the map and of every live area that sets its own: finite and at least 0.</summary>
  private static void CheckDegeneration(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    if (!MapRules.IsValidDegeneration(map.Degeneration))
      issues.Error(EnIssueCode.MapDegenerationInvalid, Invariant($"Map Degeneration {map.Degeneration} must be finite and at least 0."));
    foreach (var area in MapObjects.Live(map.Areas))
    {
      if (area.Degeneration is { } degeneration && !MapRules.IsValidDegeneration(degeneration))
        issues.Error(EnIssueCode.MapDegenerationInvalid, Invariant($"Area {area.Id} Degeneration {degeneration} must be finite and at least 0."),
          LilIssueSubject.Area(area.Id));
    }
  }

  /// <summary>Wear of the map and of every live area that sets its own.</summary>
  private static void CheckWear(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    if (!MapRules.IsValidWear(map.Wear))
      issues.Error(EnIssueCode.MapWearInvalid, Invariant($"Map Wear {map.Wear} must be from 0 to 1."));
    foreach (var area in MapObjects.Live(map.Areas))
    {
      if (area.Wear is { } wear && !MapRules.IsValidWear(wear))
        issues.Error(EnIssueCode.MapWearInvalid, Invariant($"Area {area.Id} Wear {wear} must be from 0 to 1."), LilIssueSubject.Area(area.Id));
    }
  }

  /// <summary>Roles and states against live children and stages; graph node and POI ids; facades; theme path; tags.</summary>
  private static void CheckAreaContents(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var depths = TreeDepths(map);
    foreach (var area in MapObjects.Live(map.Areas))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Area(area.Id);
      var liveChildren = map.Areas.LiveByIds(area.ChildIds).ToList();

      var stateProblem =
        area.Role == EnAreaRole.Reserved && liveChildren.Count > 0 ? "is Reserved, so it is a leaf, but has live children"
        : area.State is EnAreaState.Planned or EnAreaState.Finalized or EnAreaState.Building && liveChildren.Count > 0
          ? $"is {area.State}, so it has no live children, but has some"
        : area.State == EnAreaState.Expanded && liveChildren.Count == 0 ? "is Expanded, so it has live children, but has none"
        : area.State == EnAreaState.Building && area.Stage <= 0 ? Invariant($"is Building, so its stage is at least 1, but it is {area.Stage}")
        : area.State != EnAreaState.Building && area.Stage != 0 ? Invariant($"is {area.State}, so its stage is 0, but it is {area.Stage}")
        : null;
      if (stateProblem is not null)
        issues.Error(EnIssueCode.MapAreaStateInvalid, Invariant($"Area {area.Id} {stateProblem}."), subject);

      if (FindGraphNodeProblem(map, area, liveChildren) is { } nodeProblem)
        issues.Error(EnIssueCode.MapAreaGraphNodeIdsInvalid, Invariant($"Area {area.Id} GraphNodeIds: {nodeProblem}"), subject);
      if (FindPoiListProblem(area, liveChildren) is { } poiProblem)
        issues.Error(EnIssueCode.MapAreaPoiIdsInvalid, Invariant($"Area {area.Id} PoiIds: {poiProblem}"), subject);
      if (MapRules.FindFacadeProblem(area.Facades) is { } facadeProblem)
        issues.Error(EnIssueCode.MapAreaFacadesInvalid, Invariant($"Area {area.Id}: {facadeProblem}"), subject);

      // ResolveTheme walks the parents and throws on a cycle (reported by CheckAreaTree).
      if (depths[area.Id - 1] >= 0 && (area.Zone != 0 || area.Subtheme != 0))
      {
        var path = LevelMapQueries.ResolveTheme(map, area.Id);
        // A zone may do without a subtheme: zones belong to the theme, and a theme may have no subthemes.
        if (path.Theme == 0)
          issues.Error(EnIssueCode.MapAreaThemePathInvalid,
            Invariant($"Area {area.Id} sets a {(area.Subtheme != 0 ? "subtheme" : "zone")}, but no theme applies to it."), subject);
      }

      // Stage 2 has checked the string ids.
      foreach (var tag in area.Tags)
      {
        if (!TagNamespaces.IsAreaTag(map.Strings[tag]))
          issues.Error(EnIssueCode.MapAreaTagInvalid,
            Invariant($"Area {area.Id} tag \"{map.Strings[tag]}\" is not an area tag: areas carry function (f.), modifier (m.) and structural (s.) tags."),
            subject);
      }
    }
  }

  /// <summary>
  /// Why an area's graph node ids break the rules: strictly ascending, no empty GUID; at most one when
  /// <c>Finalized</c>; none when <c>Reserved</c>; the union of the live children's when <c>Expanded</c>.
  /// </summary>
  private static string? FindGraphNodeProblem(LilMap map, LilMapArea area, List<LilMapArea> liveChildren)
  {
    var ids = area.GraphNodeIds;
    if (FindIdOrderProblem(ids) is { } orderProblem) return orderProblem;
    if (area.Role == EnAreaRole.Reserved && ids.Count > 0) return Invariant($"a Reserved area lists no nodes, but it lists {ids.Count}.");
    if (area.State == EnAreaState.Finalized && ids.Count > 1) return Invariant($"a Finalized area lists at most one node, but it lists {ids.Count}.");
    if (area.State != EnAreaState.Expanded) return null;

    var union = new SortedSet<Guid>();
    foreach (var child in liveChildren) union.UnionWith(child.GraphNodeIds);
    return union.SequenceEqual(ids)
      ? null
      : Invariant($"an Expanded area lists the union of its live children's nodes ({union.Count}), but its list differs ({ids.Count}).");
  }

  /// <summary>
  /// Why an area's POI ids break the rules: strictly ascending, no empty GUID; none when <c>Reserved</c>; when
  /// <c>Expanded</c>, exactly what the live children list, each POI in one child only (nodes may be split, POIs can't).
  /// </summary>
  private static string? FindPoiListProblem(LilMapArea area, List<LilMapArea> liveChildren)
  {
    var ids = area.PoiIds;
    if (FindIdOrderProblem(ids) is { } orderProblem) return orderProblem;
    if (area.Role == EnAreaRole.Reserved && ids.Count > 0) return Invariant($"a Reserved area lists no POIs, but it lists {ids.Count}.");
    if (area.State != EnAreaState.Expanded) return null;

    var holders = new SortedDictionary<Guid, int>();
    foreach (var child in liveChildren)
    {
      foreach (var id in child.PoiIds)
      {
        // A repeat within one child is reported at the child.
        if (!holders.TryAdd(id, child.Id) && holders[id] != child.Id)
          return Invariant($"POI {id} is listed by both child {holders[id]} and child {child.Id}.");
      }
    }
    return holders.Keys.SequenceEqual(ids)
      ? null
      : Invariant($"an Expanded area lists exactly the POIs of its live children ({holders.Count}), but its list differs ({ids.Count}).");
  }

  /// <summary>Why a list of graph ids isn't strictly ascending without empty ids; null when it is.</summary>
  private static string? FindIdOrderProblem(List<Guid> ids)
  {
    for (var index = 0; index < ids.Count; index++)
    {
      if (ids[index] == Guid.Empty) return "an id is empty.";
      if (index > 0 && ids[index - 1].CompareTo(ids[index]) >= 0) return $"{ids[index]} does not follow {ids[index - 1]}; the list is sorted, without repeats.";
    }
    return null;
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
        MapChecks.ReportBoundsNotTight(issues, EnIssueCode.MapAreaBoundsNotTight, subject, Invariant($"Area {area.Id}"),
          "the cells it and its same-space descendants own", area.SpaceId, area.Bounds, expected);
      }

      if (expected is null && !map.Areas.AnyLive(area.ChildIds))
        issues.Warn(EnIssueCode.MapLeafWithoutCells, Invariant($"Leaf area {area.Id} owns no cells."), subject);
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
      // Neighboring cells mostly share an owner, so the last owner found sound is skipped without a lookup.
      var lastSoundOwner = 0;
      foreach (var (_, chunk) in space.Owners.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        for (var index = 0; index < ChunkAddressing.CellsPerChunk; index++)
        {
          var owner = chunk.Owner[index];
          if (owner == 0 || owner == lastSoundOwner || reported.Contains(owner)) continue;
          var area = map.Areas[owner - 1];
          var problem = area.SpaceId != space.Id ? Invariant($"which lies in space {area.SpaceId}")
            : map.Areas.AnyLive(area.ChildIds) ? "which is not a leaf" : null;
          if (problem is null)
          {
            lastSoundOwner = owner;
            continue;
          }
          reported.Add(owner);
          var cell = ChunkAddressing.CellAt(chunk.Origin, index);
          issues.Error(EnIssueCode.MapOwnerNotLiveLeaf, Invariant($"Cell {Format(cell)} of space {space.Id} is owned by area {owner}, {problem}."),
            LilIssueSubject.Area(owner), LilIssueSubject.Cell(space.Id, cell));
        }
      }

      var accessor = space.CreateAccessor();
      foreach (var (_, chunk) in space.Geometry.SortedChunks())
      {
        cancellationToken.ThrowIfCancellationRequested();
        for (var faceIndex = 0; faceIndex < ChunkAddressing.FacesPerChunk; faceIndex++)
        {
          if (chunk.Faces[faceIndex].BoundaryType == 0) continue;
          var face = chunk.FaceRefAt(faceIndex);
          if (IsOwned(ref accessor, face.GetCell(EnFaceSide.A)) || IsOwned(ref accessor, face.Cell)) continue;
          issues.Error(EnIssueCode.MapBoundaryWithoutOwnedCell,
            Invariant($"Face {Describe(face)} of space {space.Id} has a boundary but no owned cell on either side."),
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

  /// <summary>
  /// Enums, anchor, position, type (a reservation must claim something), POI link and the leaf it stands in, the support and
  /// pose of a carried entity, mount plane and support of every live entity (collision: <see cref="CheckEntityCollisions"/>).
  /// </summary>
  private static void CheckEntities(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var poiOwners = new Dictionary<Guid, int>();
    var poiLeaves = PoiLeaves(map);
    var held = new Dictionary<(int Support, int Hold), int>();
    foreach (var entity in MapObjects.Live(map.Entities))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.Entity(entity.Id);
      var kindDefined = CheckEnum(entity.Kind, new FieldName("Entity", entity.Id, "Kind"), subject, issues);
      var mountDefined = CheckEnum(entity.Mount, new FieldName("Entity", entity.Id, "Mount"), subject, issues);

      if (entity.Type == 0)
        issues.Error(EnIssueCode.MapEntityTypeMissing, Invariant($"Entity {entity.Id} has type 0; entry 0 of the entity type table is reserved."), subject);
      else if (kindDefined && entity.Kind == EnEntityKind.Reserve && entity.Type < map.EntityTypes.Count
        && map.EntityTypes[entity.Type].Occupancy == EnOccupancy.None)
        issues.Warn(EnIssueCode.MapEntityReserveClaimsNothing,
          Invariant($"Entity {entity.Id} is a Reserve entity but its type {entity.Type} claims no slots, so it reserves nothing."), subject);

      if (kindDefined && entity.Type < map.EntityTypes.Count && map.EntityTypes[entity.Type].Occupancy is var occupancy
        && MapRules.IsValidOccupancy(occupancy, entity.Type == 0) && !MapRules.IsOccupancyFor(entity.Kind, occupancy))
        issues.Error(EnIssueCode.MapEntityTypeOccupancyInvalid,
          Invariant($"Entity {entity.Id} is a {entity.Kind}, but its type {entity.Type} is Exact, which only a Reserve entity may be."), subject);
      if (kindDefined && !MapRules.IsValidPoiLink(entity.Kind, entity.PoiId))
        issues.Error(EnIssueCode.MapEntityPoiMismatch,
          Invariant($"Entity {entity.Id} is a {entity.Kind} with PoiId {entity.PoiId?.ToString() ?? "null"}; a non-empty PoiId is set exactly on POI entities."),
          subject);
      if (kindDefined && !MapRules.IsValidVariant(entity.Kind, entity.Variant))
        issues.Error(EnIssueCode.MapEntityVariantInvalid,
          Invariant($"Entity {entity.Id} is a {entity.Kind} with Variant {entity.Variant}; a variant is at least 0, and a Reserve has none."), subject);
      if (entity.PoiId is { } poiId && poiId != Guid.Empty)
      {
        if (poiOwners.TryGetValue(poiId, out var first))
          issues.Error(EnIssueCode.MapEntityPoiDuplicate,
            Invariant($"Entity {entity.Id} realizes POI {poiId}, as entity {first} does."), LilIssueSubject.Entity(first), subject);
        else
          poiOwners.Add(poiId, entity.Id);
      }

      if (entity.Type != 0 && entity.Type < map.EntityTypes.Count && EntityFootprint.IsTooLarge(entity, map.EntityTypes[entity.Type]))
        issues.Error(EnIssueCode.MapEntityFootprintInvalid, Invariant($"Entity {entity.Id} covers more than {MapRules.MaxFootprintCells} cells."), subject);

      // An anchor outside the limits, or a position that is non-finite or outside them, is reported by the
      // geometry checks; the position rules here would only repeat it.
      if (!CoordinateLimits.IsCellInLimits(entity.Anchor)) continue;
      CheckPoiLeaf(map, entity, poiLeaves, subject, issues);
      // The limits check also rejects NaN and infinities.
      var finite = CoordinateLimits.IsPositionInLimits(entity.Position);
      if (finite && MapRules.IsPositionPlaced(map, entity) == false)
        issues.Error(EnIssueCode.MapEntityPositionOutsideAnchor, entity.Support == 0
          ? Invariant($"Entity {entity.Id} Position {entity.Position} lies outside anchor cell {Format(entity.Anchor)}.")
          : Invariant($"Entity {entity.Id} Position {entity.Position} lies outside its own footprint (it is carried)."), subject);

      CheckEntityAnchor(map, entity, subject, issues);
      CheckEntitySupport(map, entity, held, subject, issues);
      if (!mountDefined || entity.Mount == EnMount.None) continue;
      if (finite && !MapRules.IsOnMountPlane(entity.Position, entity.Anchor, entity.Mount))
        issues.Error(EnIssueCode.MapEntityMountOffPlane,
          Invariant($"Entity {entity.Id} Position {entity.Position} is off the plane of mount {entity.Mount} of its anchor cell."), subject);
      if (!MapRules.HasSupport(map, map.Spaces[entity.SpaceId - 1], entity.Anchor, entity.Mount))
        issues.Error(EnIssueCode.MapEntityMountUnsupported,
          Invariant($"Entity {entity.Id} has no support at mount {entity.Mount} of cell {Format(entity.Anchor)}."),
          subject, LilIssueSubject.Cell(entity.SpaceId, entity.Anchor));
    }
  }

  /// <summary>Id of the live leaf that lists each POI (the first one, when a broken map has several).</summary>
  private static Dictionary<Guid, int> PoiLeaves(LilMap map)
  {
    var leaves = new Dictionary<Guid, int>();
    foreach (var area in MapObjects.Live(map.Areas))
    {
      if (area.PoiIds.Count == 0 || map.Areas.AnyLive(area.ChildIds)) continue;
      foreach (var id in area.PoiIds) leaves.TryAdd(id, area.Id);
    }
    return leaves;
  }

  /// <summary>
  /// A POI entity stands in the leaf that lists its POI. A POI no leaf lists may stand anywhere, and one in an unowned cell is
  /// reported with its anchor.
  /// </summary>
  private static void CheckPoiLeaf(LilMap map, LilEntity entity, Dictionary<Guid, int> poiLeaves, LilIssueSubject subject, IssueCollector issues)
  {
    if (entity.PoiId is not { } poiId || !poiLeaves.TryGetValue(poiId, out var leaf)) return;
    var owner = map.Spaces[entity.SpaceId - 1].GetOwner(entity.Anchor);
    if (owner == 0 || map.Areas[owner - 1].PoiIds.Contains(poiId)) return;
    issues.Error(EnIssueCode.MapEntityPoiOutsideArea,
      Invariant($"Entity {entity.Id} realizes POI {poiId} in area {owner}, but the POI was handed to area {leaf}."), subject, LilIssueSubject.Area(leaf));
  }

  /// <summary>
  /// Entity collision of every live entity whose anchor, position, rotation and type are sound (others are
  /// reported by <see cref="CheckEntities"/> or the geometry checks): placement against geometry
  /// (<see cref="EntityPlacementRules.CheckPlacement"/>) and overlap with an earlier entity, as the editor finds it
  /// (subjects: the entity, the earlier one, the cell; one issue per earlier entity, ascending): a reservation and an
  /// entity that isn't one by a shared slot (<see cref="SlotOccupancy.FindReservationConflicts"/>), else by the
  /// other's drawn box reaching into the reservation's box (<see cref="ReservationRules"/>); two entities that aren't
  /// reservations by drawn box (<see cref="DrawnOverlapRules"/>); two reservations never. Then an entity drawn into a
  /// feature (<see cref="CheckFeatureHits"/>), or a feature spilling into a reservation
  /// (<see cref="CheckFeatureSpills"/>). In id order, so each pair is reported once, at the later id. A carried entity
  /// with a fit support claims its slots outside its root's footprint, and its body is tested exactly against the others
  /// on that root, except its own supports below (<see cref="EnIssueCode.MapEntityStackOverlap"/>; subjects: the entity,
  /// the earlier one); with an unfit support or a root that isn't checkable it claims nothing.
  /// </summary>
  private static void CheckEntityCollisions(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var occupancy = new SlotOccupancy();
    var bodiesByRoot = new Dictionary<int, List<LilEntity>>();
    var carriedByRoot = new Dictionary<int, List<int>>();
    var participants = new Dictionary<int, DrawnOverlapRules.Participant?>();
    foreach (var entity in MapObjects.Live(map.Entities))
    {
      cancellationToken.ThrowIfCancellationRequested();
      if (!IsPlacementCheckable(map, entity)) continue;
      var space = map.Spaces[entity.SpaceId - 1];
      var type = map.EntityTypes[entity.Type];
      var subject = LilIssueSubject.Entity(entity.Id);
      var name = Invariant($"Entity {entity.Id}");
      LilEntity? root = null;
      if (entity.Support != 0)
      {
        root = CheckableRootOf(map, entity, type);
        if (root is null) continue;
      }

      var slots = root is null ? EntityFootprint.Slots(entity, type) : EntityFootprint.Slots(entity, type, root, map.EntityTypes[root.Type]);
      EntityPlacementRules.CheckPlacement(map, space, entity, type, root ?? entity, slots, name, issues, subject);

      var ownRoot = root ?? entity;
      var overlaps = occupancy.FindReservationConflicts(entity.Kind, type.Occupancy, slots);
      var claimant = DrawnOverlapRules.Of(map, entity, type, ownRoot);
      participants.Add(entity.Id, claimant);
      var keep = ReservationRules.Of(entity, type);
      if (keep is { } kept)
        CollectSpillsInto(map, entity.SpaceId, kept, occupancy, carriedByRoot, participants, overlaps);
      else if (claimant is not null)
      {
        var spillCells = EntityPlacementRules.DrawnCells(claimant.Cells, claimant.DrawnMin, claimant.DrawnMax);
        // A drawn box in its own cells spills nowhere, so only the exact ones matter.
        foreach (var id in occupancy.FindReservationHolders(entity.SpaceId, spillCells, onlyExact: spillCells == claimant.Cells))
        {
          if (overlaps.ContainsKey(id)) continue;
          var reservation = map.Entities[id - 1];
          if (ReservationRules.Of(reservation, map.EntityTypes[reservation.Type]) is { } reserved
              && ReservationRules.Hit(reserved, claimant) is { } spill)
            overlaps.Add(id, spill);
        }
      }
      if (claimant is not null)
      {
        var candidates = occupancy.FindCandidates(entity.SpaceId, DrawnOverlapRules.SearchCells(claimant));
        foreach (var id in candidates.ToArray())
          if (carriedByRoot.TryGetValue(id, out var carried)) candidates.UnionWith(carried);
        foreach (var id in candidates)
        {
          if (overlaps.ContainsKey(id) || participants[id] is not { } participant) continue;
          if (RootIdOf(map, participant.Entity) == ownRoot.Id) continue;
          if (DrawnOverlapRules.Overlap(claimant, participant) is { } cell) overlaps.Add(id, cell);
        }
      }
      foreach (var (holder, cell) in overlaps)
        issues.Error(EnIssueCode.MapEntityOverlap, Invariant($"{name} overlaps entity {holder} in cell {Format(cell)}."),
          subject, LilIssueSubject.Entity(holder), LilIssueSubject.Cell(entity.SpaceId, cell));
      if (keep is { } reservationKeep) CheckFeatureSpills(map, space, reservationKeep, name, subject, issues);
      else if (claimant is not null) CheckFeatureHits(map, space, claimant, name, subject, issues);
      occupancy.Hold(entity.Kind, type.Occupancy, entity.Id, slots);
      if (root is null) continue;
      var rootId = root.Id;
      if (!carriedByRoot.TryGetValue(rootId, out var onRoot)) carriedByRoot.Add(rootId, onRoot = []);
      onRoot.Add(entity.Id);
      if ((type.Occupancy & EnOccupancy.Body) == 0) continue;

      if (!bodiesByRoot.TryGetValue(rootId, out var bodies)) bodiesByRoot.Add(rootId, bodies = []);
      var below = StackingRules.SupportsBelow(map, entity);
      foreach (var other in bodies)
      {
        if (below.Contains(other.Id)) continue;
        if (StackingRules.BoxesOverlap(entity, type, other, map.EntityTypes[other.Type]))
          issues.Error(EnIssueCode.MapEntityStackOverlap, Invariant($"{name} overlaps entity {other.Id}, carried by the same root {rootId}."),
            subject, LilIssueSubject.Entity(other.Id));
      }
      bodies.Add(entity);
    }
  }

  /// <summary>
  /// <see cref="EnIssueCode.MapEntityHitsFeature"/> for each feature the entity's drawn box overlaps
  /// (<see cref="FeatureFitRules"/>), found over its drawn cells grown by one cell, ascending id (subjects: the entity,
  /// the feature).
  /// </summary>
  private static void CheckFeatureHits(LilMap map, LilSpace space, DrawnOverlapRules.Participant entity, string name, LilIssueSubject subject,
    IssueCollector issues)
  {
    foreach (var id in FeatureFitRules.FeaturesIn(space, DrawnOverlapRules.SearchCells(entity)))
    {
      if (id > map.Features.Count) continue;
      var feature = map.Features[id - 1];
      if (FeatureFitRules.DrawnBoxOf(map, feature) is not { } drawn || !FeatureFitRules.EntityHits(entity, feature, drawn)) continue;
      issues.Error(EnIssueCode.MapEntityHitsFeature,
        Invariant($"{name} would be drawn into feature {id} ({feature.Kind})."), subject, LilIssueSubject.Feature(id));
    }
  }

  /// <summary>
  /// Adds to <paramref name="overlaps"/> each earlier entity whose drawn box reaches into a reservation's box
  /// (<see cref="ReservationRules"/>), with the spill cell, unless already there: found over the kept cells grown by one
  /// cell, with everything carried on the entities found there.
  /// </summary>
  private static void CollectSpillsInto(LilMap map, int spaceId, ReservationRules.Keep keep, SlotOccupancy occupancy,
    Dictionary<int, List<int>> carriedByRoot, Dictionary<int, DrawnOverlapRules.Participant?> participants, SortedDictionary<int, LilPoint> overlaps)
  {
    var candidates = occupancy.FindCandidates(spaceId, ReservationRules.SearchCells(keep));
    foreach (var id in candidates.ToArray())
      if (carriedByRoot.TryGetValue(id, out var carried)) candidates.UnionWith(carried);
    foreach (var id in candidates)
    {
      if (overlaps.ContainsKey(id) || participants[id] is not { } participant) continue;
      if (ReservationRules.Hit(keep, participant) is { } cell) overlaps.Add(id, cell);
    }
  }

  /// <summary>
  /// <see cref="EnIssueCode.MapEntityHitsFeature"/> for each feature whose drawn box spills out of its box into a
  /// reservation's box (<see cref="ReservationRules"/>), ascending id (subjects: the reservation, the feature).
  /// </summary>
  private static void CheckFeatureSpills(LilMap map, LilSpace space, ReservationRules.Keep keep, string name, LilIssueSubject subject,
    IssueCollector issues)
  {
    foreach (var id in FeatureFitRules.FeaturesIn(space, ReservationRules.SearchCells(keep)))
    {
      if (id > map.Features.Count) continue;
      var feature = map.Features[id - 1];
      if (FeatureFitRules.DrawnBoxOf(map, feature) is not { } drawn || ReservationRules.SpillHit(keep, feature.Box, drawn.Min, drawn.Max) is null) continue;
      issues.Error(EnIssueCode.MapEntityHitsFeature,
        Invariant($"Feature {id} ({feature.Kind}) would be drawn into {name}."), subject, LilIssueSubject.Feature(id));
    }
  }

  /// <summary>
  /// The id of the entity on the grid at the bottom of a collision participant's chain: its own when it isn't carried.
  /// Every participant has a root (<see cref="CheckableRootOf"/>).
  /// </summary>
  private static int RootIdOf(LilMap map, LilEntity entity) => entity.Support == 0 ? entity.Id : StackingRules.RootOf(map, entity)!.Id;

  /// <summary>
  /// The support and pose of a carried entity: <see cref="EnIssueCode.MapEntitySupportInvalid"/> (subjects: the entity,
  /// the support), else, when both entities' placement is checkable and both types' stacking data valid,
  /// <see cref="EnIssueCode.MapEntityNotOnSurface"/>, or for a held entity <see cref="EnIssueCode.MapEntityHoldInvalid"/>,
  /// also when an earlier one is held there (<paramref name="held"/>) or there is no support.
  /// The support is known to be a live entity (stage 2).
  /// </summary>
  private static void CheckEntitySupport(LilMap map, LilEntity entity, Dictionary<(int Support, int Hold), int> held, LilIssueSubject subject, IssueCollector issues)
  {
    if (entity.Support == 0 && entity.Hold is { } none)
      issues.Error(EnIssueCode.MapEntityHoldInvalid, Invariant($"Entity {entity.Id} has Hold {none}, but no support that could hold it."), subject);
    if (entity.Support == 0 || entity.Type == 0) return;
    var type = map.EntityTypes[entity.Type];
    var supportSubject = LilIssueSubject.Entity(entity.Support);
    if (StackingRules.SupportProblem(map, entity, type) is { } supportProblem)
    {
      issues.Error(EnIssueCode.MapEntitySupportInvalid, Invariant($"Entity {entity.Id} can't be carried: {supportProblem}."), subject, supportSubject);
      return;
    }
    var support = map.Entities[entity.Support - 1];
    var supportType = map.EntityTypes[support.Type];
    if (!IsPlacementCheckable(map, entity) || !IsPlacementCheckable(map, support)) return;
    if (HasStackingProblem(type) || HasStackingProblem(supportType)) return; // reported by the table checks
    if (entity.Hold is { } hold)
    {
      if (StackingRules.HoldProblem(map, entity, type, support, supportType) is { } holdProblem)
        issues.Error(EnIssueCode.MapEntityHoldInvalid, Invariant($"Entity {entity.Id} isn't where it is held: {holdProblem}."), subject, supportSubject);
      else if (!held.TryAdd((support.Id, hold), entity.Id))
        issues.Error(EnIssueCode.MapEntityHoldInvalid,
          Invariant($"Entity {entity.Id} is held at hold {hold} of entity {support.Id}, as entity {held[(support.Id, hold)]} is."), subject, supportSubject,
          LilIssueSubject.Entity(held[(support.Id, hold)]));
      return;
    }
    if (StackingRules.PoseProblem(map, entity, type, support, supportType) is { } poseProblem)
      issues.Error(EnIssueCode.MapEntityNotOnSurface, Invariant($"Entity {entity.Id} doesn't rest on its support: {poseProblem}."), subject, supportSubject);
  }

  /// <summary>Whether an entity type's stacking data (surfaces, rest faces, holds) is invalid.</summary>
  private static bool HasStackingProblem(LilEntityType type) =>
    StackingRules.TypeProblem(type.Box.Min, type.Box.Max, type.Occupancy, type.Surfaces, type.RestFaces, isEntryZero: type.Id == 0) is not null
    || StackingRules.HoldsProblem(type.Box.Min, type.Box.Max, type.Holds, isEntryZero: type.Id == 0) is not null;

  /// <summary>
  /// The root of a carried entity that takes part in collision: its support is fit, and the placement of both its
  /// support and its root is checkable (its slots and drawn box depend on the root). Null otherwise: it claims nothing
  /// then, and the fault is reported at the entity that has it.
  /// </summary>
  private static LilEntity? CheckableRootOf(LilMap map, LilEntity entity, LilEntityType type)
  {
    if (StackingRules.SupportProblem(map, entity, type) is not null || !IsPlacementCheckable(map, map.Entities[entity.Support - 1])) return null;
    return StackingRules.SoundRootOf(map, entity) is { } root && IsPlacementCheckable(map, root) ? root : null;
  }

  /// <summary>
  /// Live object links: a defined kind other than <see cref="EnObjectLinkKind.None"/> (<see cref="EnIssueCode.MapEnumUndefined"/>);
  /// two different ends, no earlier live link of the same kind joining the same ends in either order, and the kind's
  /// rule (<see cref="ObjectLinkRules.KindProblem"/>), all reported as <see cref="EnIssueCode.MapObjectLinkInvalid"/>
  /// (subjects: the link, then the object or the earlier link). Ends are known to be live objects (stage 2). In id order.
  /// </summary>
  private static void CheckObjectLinks(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    var seen = new Dictionary<(EnObjectLinkKind Kind, LilMapObjectRef Low, LilMapObjectRef High), int>();
    foreach (var link in MapObjects.Live(map.ObjectLinks))
    {
      cancellationToken.ThrowIfCancellationRequested();
      var subject = LilIssueSubject.ObjectLink(link.Id);
      if (!CheckEnum(link.Kind, new FieldName("Object link", link.Id, "Kind"), subject, issues)) continue;
      if (link.Kind == EnObjectLinkKind.None)
      {
        issues.Error(EnIssueCode.MapEnumUndefined, Invariant($"Object link {link.Id} Kind is None."), subject);
        continue;
      }

      if (link.A == link.B)
      {
        issues.Error(EnIssueCode.MapObjectLinkInvalid, Invariant($"Object link {link.Id} joins {link.A} to itself."), subject, SubjectOf(link.A));
        continue;
      }

      if (ObjectLinkRules.KindProblem(map, link.Kind, link.A, link.B) is { } problem)
        issues.Error(EnIssueCode.MapObjectLinkInvalid,
          Invariant($"Object link {link.Id} ({link.Kind}): {problem}."), subject, SubjectOf(link.A), SubjectOf(link.B));

      var key = link.A.CompareTo(link.B) <= 0 ? (link.Kind, link.A, link.B) : (link.Kind, link.B, link.A);
      if (seen.TryGetValue(key, out var earlier))
        issues.Error(EnIssueCode.MapObjectLinkInvalid,
          Invariant($"Object link {link.Id} repeats object link {earlier} ({link.Kind}, {key.Item2} and {key.Item3})."),
          subject, LilIssueSubject.ObjectLink(earlier));
      else seen.Add(key, link.Id);
    }
  }

  /// <summary>Issue subject of a linkable object (an end known to be valid).</summary>
  private static LilIssueSubject SubjectOf(LilMapObjectRef reference) => reference.Kind switch
  {
    EnMapObjectKind.Opening => LilIssueSubject.Opening(reference.Id),
    EnMapObjectKind.Feature => LilIssueSubject.Feature(reference.Id),
    _ => LilIssueSubject.Entity(reference.Id),
  };

  /// <summary>
  /// Whether an entity passes every rule its footprint depends on: defined mount, a non-zero type whose box
  /// and occupancy are valid, finite position and unit rotation, anchor and position within the limits,
  /// position in the anchor box, or in its own footprint when carried (and on the mount plane when mounted), anchor
  /// inside the space bounds, owned and not solid. Missing support at the mount does not matter.
  /// </summary>
  private static bool IsPlacementCheckable(LilMap map, LilEntity entity)
  {
    if (!EnumBytes.IsDefined(entity.Mount) || entity.Type == 0) return false;
    if (!EntityFootprint.CanCompute(entity, map.EntityTypes[entity.Type]) || !MapRules.IsUnitRotation(entity.Rotation)) return false;
    if (!CoordinateLimits.IsCellInLimits(entity.Anchor) || !CoordinateLimits.IsPositionInLimits(entity.Position)) return false;
    if (MapRules.IsPositionPlaced(map, entity) != true) return false;
    if (entity.Mount != EnMount.None && !MapRules.IsOnMountPlane(entity.Position, entity.Anchor, entity.Mount)) return false;
    var space = map.Spaces[entity.SpaceId - 1];
    return space.Bounds is { } bounds && bounds.Contains(entity.Anchor)
      && space.GetCell(entity.Anchor).Fill != EnCellFill.Solid && space.GetOwner(entity.Anchor) != 0;
  }

  /// <summary>The anchor lies inside the space bounds, in an owned, non-solid cell (one issue, first problem).</summary>
  private static void CheckEntityAnchor(LilMap map, LilEntity entity, LilIssueSubject subject, IssueCollector issues)
  {
    var space = map.Spaces[entity.SpaceId - 1];
    if (space.Bounds is not { } bounds) return; // a space without cells is reported by the geometry checks
    var problem = !bounds.Contains(entity.Anchor) ? Invariant($"lies outside the bounds of space {space.Id}")
      : space.GetCell(entity.Anchor).Fill == EnCellFill.Solid ? "is solid"
      : space.GetOwner(entity.Anchor) == 0 ? "is not owned"
      : null;
    if (problem is not null)
      issues.Error(EnIssueCode.MapEntityAnchorInvalid, Invariant($"Anchor cell {Format(entity.Anchor)} of entity {entity.Id} {problem}."),
        subject, LilIssueSubject.Cell(entity.SpaceId, entity.Anchor));
  }

  #endregion

  #region Pieces

  /// <summary>Source shape per kind and source object space; asset key, variant, scale and hidden sides.</summary>
  private static void CheckPieces(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    for (var index = 0; index < map.Pieces.Count; index++)
    {
      var piece = map.Pieces[index];
      var subject = LilIssueSubject.Piece(index);
      var source = piece.Source;
      if (CheckEnum(source.Kind, new FieldName("Piece", index, "Source.Kind"), subject, issues)
          && FindSourceProblem(map, piece) is { } problem)
        issues.Error(EnIssueCode.MapPieceSourceInvalid, Invariant($"Piece {index} Source ({source.Kind}): {problem}"), subject);

      var scale = piece.Scale;
      var scaleBad = FloatChecks.IsFinite(scale) && (scale.X <= 0 || scale.Y <= 0 || scale.Z <= 0);
      var valueProblem = piece.AssetKey == 0 ? "has no asset key"
        : piece.Variant < 0 ? Invariant($"has Variant {piece.Variant}; variants are ≥ 0")
        : scaleBad ? Invariant($"has Scale {scale}; every component is > 0")
        : !EnumBytes<EnPieceSides>.HasOnlyDefinedBits((byte)piece.HiddenSides) ? $"has HiddenSides {(byte)piece.HiddenSides} with undefined bits"
        : piece.HiddenSides != EnPieceSides.None && !MapRules.AllowsHiddenSides(source.Kind)
          ? $"has HiddenSides {piece.HiddenSides}; a {source.Kind} piece has none"
        : null;
      if (valueProblem is not null)
        issues.Error(EnIssueCode.MapPieceValueInvalid, Invariant($"Piece {index} {valueProblem}."), subject);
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
    if (!needsId) return source.Id == 0 ? null : Invariant($"Id is {source.Id}, but this kind takes none.");

    // Stage 2 made the object live.
    var spaceId = source.Kind switch
    {
      EnPieceSource.Opening => map.Openings[source.Id - 1].SpaceId,
      EnPieceSource.Feature => map.Features[source.Id - 1].SpaceId,
      _ => map.Entities[source.Id - 1].SpaceId,
    };
    return spaceId == piece.SpaceId
      ? null
      : Invariant($"{source.Kind.ToString().ToLowerInvariant()} {source.Id} lies in space {spaceId}, the piece in space {piece.SpaceId}.");
  }

  #endregion

  #region Ordering

  /// <summary>Id lists inside live objects are strictly ascending: area tags and children, passage elements.</summary>
  private static void CheckIdListOrder(LilMap map, IssueCollector issues, CancellationToken cancellationToken)
  {
    foreach (var area in MapObjects.Live(map.Areas))
    {
      CheckAscending(area.Tags, new FieldName("Area", area.Id, "Tags"), LilIssueSubject.Area(area.Id), issues);
      CheckAscending(area.ChildIds, new FieldName("Area", area.Id, "ChildIds"), LilIssueSubject.Area(area.Id), issues);
    }
    foreach (var passage in MapObjects.Live(map.Passages))
    {
      var subject = LilIssueSubject.Passage(passage.Id);
      CheckAscending(passage.OpeningIds, new FieldName("Passage", passage.Id, "OpeningIds"), subject, issues);
      CheckAscending(passage.FeatureIds, new FieldName("Passage", passage.Id, "FeatureIds"), subject, issues);
      CheckAscending(passage.PortalIds, new FieldName("Passage", passage.Id, "PortalIds"), subject, issues);
    }
  }

  /// <summary>Reports a list that is not strictly ascending (one issue per list).</summary>
  private static void CheckAscending(List<int> list, FieldName field, LilIssueSubject subject, IssueCollector issues)
  {
    for (var index = 1; index < list.Count; index++)
    {
      if (list[index - 1] < list[index]) continue;
      issues.Error(EnIssueCode.MapIdListNotAscending,
        Invariant($"{field}: {list[index]} does not follow {list[index - 1]}; the list is sorted, without repeats."), subject);
      return;
    }
  }

  #endregion
}
