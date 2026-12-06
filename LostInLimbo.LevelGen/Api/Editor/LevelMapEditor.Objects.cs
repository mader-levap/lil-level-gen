using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Validation;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Passages and entities: creation with rules, and removal.</summary>
public sealed partial class LevelMapEditor
{
  #region Add passages

  /// <summary>
  /// Create a passage between two areas. It starts <see cref="EnPassageState.Planned"/> with empty element
  /// lists; openings, features and portals join it when created with its id.
  /// </summary>
  /// <param name="spec">The passage's caller-set fields.</param>
  /// <returns>The new passage's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// An area is unknown or removed, or both are the same; the kind or direction is undefined, or the
  /// direction is not allowed for the kind; <c>Region</c> is invalid or outside the coordinate limits;
  /// <c>GraphEdgeId</c> is <see cref="Guid.Empty"/>.
  /// </exception>
  public int AddPassage(LilPassageSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    GetLiveArea(spec.AreaA, nameof(spec));
    GetLiveArea(spec.AreaB, nameof(spec));
    if (spec.AreaA == spec.AreaB)
      throw new ArgumentException($"A passage needs two different areas; both are {spec.AreaA}.", nameof(spec));
    CheckDefined(spec.Kind, "Passage kind", nameof(spec));
    CheckDefined(spec.Direction, "Passage direction", nameof(spec));
    if (!spec.Kind.AllowsDirection(spec.Direction))
      throw new ArgumentException($"A {spec.Kind} passage can't be {spec.Direction}.", nameof(spec));
    if (spec.Region is { } region) CheckRect(region, nameof(spec), "Region");
    if (spec.GraphEdgeId == Guid.Empty)
      throw new ArgumentException("GraphEdgeId must not be empty; use null for a purely architectural passage.", nameof(spec));

    var passage = new LilPassage
    {
      Id = Map.Passages.Count + 1,
      AreaA = spec.AreaA,
      AreaB = spec.AreaB,
      Region = spec.Region,
      Kind = spec.Kind,
      Direction = spec.Direction,
      Required = spec.Required,
      Secret = spec.Secret,
      GraphEdgeId = spec.GraphEdgeId,
      State = EnPassageState.Planned,
    };
    Map.Passages.Add(passage);
    return passage.Id;
  }

  /// <summary>The live passage a new element links to, or <see langword="null"/> for id 0.</summary>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  private LilPassage? GetLinkedPassage(int id, string paramName) =>
    id == 0 ? null : GetLive(Map.Passages, id, "Passage", paramName);

  #endregion

  #region Del passages

  /// <summary>
  /// Remove a passage: clears <c>PassageId</c> on its live openings. Features and portals hold no
  /// reference back; the tombstone keeps its element lists as history.
  /// </summary>
  /// <param name="id">Id of a live passage.</param>
  /// <exception cref="ArgumentException">No such passage, or it is removed.</exception>
  public void RemovePassage(int id)
  {
    var passage = GetLive(Map.Passages, id, "Passage", nameof(id));
    foreach (var openingId in passage.OpeningIds)
    {
      var opening = Map.Openings[openingId - 1];
      if (!opening.Removed && opening.PassageId == id) opening.PassageId = 0;
    }
    passage.Removed = true;
  }

  #endregion

  #region Add entities

  /// <summary>
  /// Place an entity. Its area is the owner of its anchor cell, looked up on demand, so it follows later
  /// ownership changes (no stored area id).
  /// </summary>
  /// <remarks>
  /// <para>
  /// <c>Position</c> lies in the closed anchor box <c>[x, x+1] × [y, y+1] × [z, z+1]</c> within
  /// <see cref="MapTolerances.PositionEpsilon"/>; a mounted entity's <c>Position</c> (its attachment point)
  /// also lies on the mounted face's plane within that tolerance: <c>Floor</c> at <c>z</c>, <c>Ceiling</c>
  /// at <c>z + 1</c>, <c>XMinus</c> at <c>x</c>, <c>XPlus</c> at <c>x + 1</c>, likewise for Y.
  /// </para>
  /// <para>
  /// A mount needs support: <c>Floor</c> a boundary type with <see cref="EnBoundaryFlags.BlocksMovement"/>
  /// on that face or a solid cell below; wall faces and <c>Ceiling</c> a boundary type with
  /// <see cref="EnBoundaryFlags.Mountable"/> or a solid cell behind the face. Openings are not considered.
  /// </para>
  /// <para>
  /// Collision: the entity's footprint and claimed slots come from its type (see <see cref="EntityFootprint"/>);
  /// the footprint must fit the space and the slots must be free (see <see cref="FindEntityConflicts"/>).
  /// </para>
  /// <para>
  /// Later geometry writes (a solid fill under the anchor or the footprint, <c>SetOwner(…, 0)</c>, a wall
  /// through the entity) are not refused; the validator reports them.
  /// </para>
  /// </remarks>
  /// <param name="spec">The entity's caller-set fields.</param>
  /// <returns>The new entity's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The space is unknown or removed; the kind or mount is undefined; the type is 0 or not in
  /// <see cref="LilMap.EntityTypes"/>; <c>PoiId</c> is
  /// set on a kind other than <see cref="EnEntityKind.Poi"/>, missing on a POI or <see cref="Guid.Empty"/>;
  /// the anchor or position is outside the coordinate limits; the position is not finite, outside the
  /// anchor box or off the mounted face's plane; the rotation is not a finite unit quaternion.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The anchor cell is solid or not owned; the mount has no support; another live entity already
  /// realizes the POI; the footprint does not fit (a <c>Surface</c> type without a mount, the anchor not
  /// covered, a cell outside the limits, solid or unowned); the entity crosses a movement-blocking face,
  /// covers an opening or overlaps another live entity. <see cref="FindEntityConflicts"/> lists these
  /// reasons without throwing; the message joins their texts.
  /// </exception>
  public int AddEntity(LilEntitySpec spec)
  {
    var entity = CheckEntitySpec(spec);
    var conflicts = CollectEntityConflicts(entity);
    if (conflicts.Count > 0)
      throw new InvalidOperationException(string.Join(" ", conflicts.Select(issue => issue.Message)));

    Map.Entities.Add(entity);
    if (entity.PoiId is { } poiId) _poiIds.Add(poiId, entity.Id);
    HoldSlots(entity);
    TouchEntity(entity);
    return entity.Id;
  }

  /// <summary>
  /// Find out, without changing anything, why <see cref="AddEntity"/> would refuse a spec whose input is
  /// valid. Lets builders try a spot without exceptions.
  /// </summary>
  /// <remarks>
  /// Errors come in this order, at most one per code except overlaps:
  /// <list type="number">
  /// <item><see cref="EnIssueCode.MapEntityAnchorInvalid"/>: the anchor cell is solid or not owned (subject: the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityMountUnsupported"/>: the mount has no support (the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityPoiDuplicate"/>: another live entity realizes the POI (that entity, the POI);</item>
  /// <item><see cref="EnIssueCode.MapEntityFootprintInvalid"/>: a <c>Surface</c> type without a mount, the
  /// footprint missing the anchor, or a footprint cell outside the limits, solid or unowned (the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityCrossesBoundary"/>: a face whose boundary type blocks movement lies
  /// between two footprint cells, even with an opening on it (the face);</item>
  /// <item><see cref="EnIssueCode.MapEntityBlocksOpening"/>: a claimed face surface is cut by an opening (the opening, the face);</item>
  /// <item><see cref="EnIssueCode.MapEntityOverlap"/>: one per live entity holding a slot the spec claims, in
  /// ascending id order (that entity, the first shared cell). Two <see cref="EnEntityKind.Reserve"/> entities never
  /// overlap: reservations of the same slot add up, and every other entity must avoid all of them.</item>
  /// </list>
  /// The proposed entity has no id yet, so it is never a subject. Footprint and slots: see <see cref="EntityFootprint"/>.
  /// </remarks>
  /// <param name="spec">The entity's caller-set fields.</param>
  /// <returns>The errors; empty when <see cref="AddEntity"/> would succeed.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The input is invalid, as for <see cref="AddEntity"/>.</exception>
  public IReadOnlyList<LilIssue> FindEntityConflicts(LilEntitySpec spec) => CollectEntityConflicts(CheckEntitySpec(spec));

  /// <summary>Validate a spec's input and build the entity it would add (with the next id).</summary>
  private LilEntity CheckEntitySpec(LilEntitySpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckEntityInput(spec);
    CheckEntityType(spec.Type, nameof(spec));
    return new LilEntity
    {
      Id = Map.Entities.Count + 1,
      Kind = spec.Kind,
      Type = spec.Type,
      SpaceId = spec.SpaceId,
      Position = spec.Position,
      Rotation = spec.Rotation,
      Anchor = spec.Anchor,
      Mount = spec.Mount,
      PoiId = spec.PoiId,
    };
  }

  /// <summary>Every map-state reason to refuse an entity with valid input (see <see cref="FindEntityConflicts"/>).</summary>
  private IReadOnlyList<LilIssue> CollectEntityConflicts(LilEntity entity)
  {
    var space = Map.Spaces[entity.SpaceId - 1];
    var type = Map.EntityTypes[entity.Type];
    var issues = new IssueCollector();
    var anchor = LilIssueSubject.Cell(entity.SpaceId, entity.Anchor);
    if (space.GetCell(entity.Anchor).Fill == EnCellFill.Solid)
      issues.Error(EnIssueCode.MapEntityAnchorInvalid, $"Anchor cell {MapText.Format(entity.Anchor)} is solid; anchor the entity in the cell in front of the solid.", anchor);
    else if (space.GetOwner(entity.Anchor) == 0)
      issues.Error(EnIssueCode.MapEntityAnchorInvalid, $"Anchor cell {MapText.Format(entity.Anchor)} is not owned by any area.", anchor);
    if (entity.Mount != EnMount.None && !MapRules.HasSupport(Map, space, entity.Anchor, entity.Mount))
      issues.Error(EnIssueCode.MapEntityMountUnsupported, $"Mount {entity.Mount} of cell {MapText.Format(entity.Anchor)} has no support.", anchor);
    if (entity.PoiId is { } poiId && _poiIds.TryGetValue(poiId, out var poiHolder))
      issues.Error(EnIssueCode.MapEntityPoiDuplicate, $"POI {poiId} is already realized by live entity {poiHolder}.",
        LilIssueSubject.Entity(poiHolder), LilIssueSubject.Poi(poiId));

    EntityPlacementRules.CheckPlacement(Map, space, entity, type, "The entity", issues);
    CollectOverlaps(entity, type, issues);
    return issues.ToResult().Issues;
  }

  /// <summary>
  /// One overlap error per live entity holding a claimed slot (a reservation only against non-reservations), ascending
  /// id, with the first shared cell.
  /// </summary>
  private void CollectOverlaps(LilEntity entity, LilEntityType type, IssueCollector issues)
  {
    foreach (var (holder, cell) in _occupancy.FindOverlaps(entity.Kind, EntityFootprint.Slots(entity, type)))
      issues.Error(EnIssueCode.MapEntityOverlap, $"The entity overlaps live entity {holder} in cell {MapText.Format(cell)}.",
        LilIssueSubject.Entity(holder), LilIssueSubject.Cell(entity.SpaceId, cell));
  }

  /// <summary>
  /// Add an entity's slots to the occupancy index, keeping non-reservation slots already held. Skips an entity of a
  /// broken map (space not live, type out of range, footprint not computable); the validator reports those.
  /// </summary>
  private void HoldSlots(LilEntity entity)
  {
    if (TryGetSlots(entity, out var slots)) _occupancy.Hold(entity.Kind, entity.Id, slots);
  }

  /// <summary>Remove an entity's slots from the occupancy index, only where it is a holder.</summary>
  private void ReleaseSlots(LilEntity entity)
  {
    if (TryGetSlots(entity, out var slots)) _occupancy.Release(entity.Kind, entity.Id, slots);
  }

  /// <summary>The slots of an entity, or false when its space, type or footprint input is broken.</summary>
  private bool TryGetSlots(LilEntity entity, out IReadOnlyList<LilSlotRef> slots)
  {
    slots = Array.Empty<LilSlotRef>();
    if (entity.SpaceId < 1 || entity.SpaceId > Map.Spaces.Count || Map.Spaces[entity.SpaceId - 1].Removed) return false;
    if (entity.Type == 0 || entity.Type >= Map.EntityTypes.Count) return false;
    var type = Map.EntityTypes[entity.Type];
    if (!EntityFootprint.CanCompute(entity, type)) return false;
    slots = EntityFootprint.Slots(entity, type);
    return true;
  }

  /// <summary>Checks of an entity spec that need nothing from the map.</summary>
  private static void CheckEntityInput(LilEntitySpec spec)
  {
    const string param = nameof(spec);
    CheckDefined(spec.Kind, "Entity kind", param);
    CheckDefined(spec.Mount, "Mount", param);
    if (!MapRules.IsValidPoiLink(spec.Kind, spec.PoiId))
      throw new ArgumentException("A non-empty PoiId must be set exactly when the kind is Poi.", param);
    if (!CoordinateLimits.IsCellInLimits(spec.Anchor))
      throw new ArgumentException($"Anchor {spec.Anchor} is outside the coordinate limits.", param);
    if (!CoordinateLimits.IsPositionInLimits(spec.Position))
      throw new ArgumentException($"Position {spec.Position} is not finite or outside the coordinate limits.", param);
    if (!MapRules.IsUnitRotation(spec.Rotation))
      throw new ArgumentException($"Rotation {spec.Rotation} is not a finite unit quaternion.", param);
    if (!MapRules.IsInAnchorBox(spec.Position, spec.Anchor))
      throw new ArgumentException($"Position {spec.Position} lies outside anchor cell {spec.Anchor}.", param);
    if (spec.Mount != EnMount.None && !MapRules.IsOnMountPlane(spec.Position, spec.Anchor, spec.Mount))
      throw new ArgumentException($"Position {spec.Position} is off the plane of mount {spec.Mount} of cell {spec.Anchor}.", param);
  }

  /// <summary>Reject entity type 0 (the "none" entry) or an index outside <see cref="LilMap.EntityTypes"/>.</summary>
  private void CheckEntityType(ushort type, string paramName)
  {
    if (type == 0 || type >= Map.EntityTypes.Count)
      throw new ArgumentException($"Entity type {type} does not exist; add it with AddEntityType (the table has {Map.EntityTypes.Count} entries, entry 0 is reserved).", paramName);
  }

  #endregion

  #region Del entities

  /// <summary>
  /// Remove an entity together with every entity connected to it through <see cref="EnEntityLinkKind.Bound"/> links
  /// (following chains). For each removed entity: deletes the pieces sourced from it, frees its POI for another
  /// entity and its collision slots; then removes every live link touching a removed entity. Deterministic.
  /// </summary>
  /// <param name="id">Id of a live entity.</param>
  /// <returns>Ids of the removed entities, ascending; always contains <paramref name="id"/>.</returns>
  /// <exception cref="ArgumentException">No such entity, or it is removed.</exception>
  public IReadOnlyList<int> RemoveEntity(int id)
  {
    GetLive(Map.Entities, id, "Entity", nameof(id));
    var group = BoundGroup(id);
    foreach (var memberId in group) RemoveSingleEntity(Map.Entities[memberId - 1]);
    foreach (var memberId in group)
    {
      if (!_linksByEntity.TryGetValue(memberId, out var links)) continue;
      foreach (var linkId in links.ToArray()) RemoveLink(Map.EntityLinks[linkId - 1]);
    }
    return group;
  }

  /// <summary>Remove one live entity: its POI, slots, pieces and chunk stamp; links are left to the caller.</summary>
  private void RemoveSingleEntity(LilEntity entity)
  {
    if (entity.PoiId is { } poiId && _poiIds.TryGetValue(poiId, out var holder) && holder == entity.Id) _poiIds.Remove(poiId);
    ReleaseSlots(entity);
    DeletePieces(EnPieceSource.Entity, entity.Id);
    TouchEntity(entity);
    entity.Removed = true;
  }

  /// <summary>
  /// The live entity and every live entity reachable from it over live <see cref="EnEntityLinkKind.Bound"/> links,
  /// ascending. Breadth-first over the sorted link index, so the result never depends on hash order.
  /// </summary>
  private List<int> BoundGroup(int id)
  {
    var group = new SortedSet<int> { id };
    var queue = new Queue<int>();
    queue.Enqueue(id);
    while (queue.Count > 0)
    {
      var current = queue.Dequeue();
      if (!_linksByEntity.TryGetValue(current, out var links)) continue;
      foreach (var linkId in links)
      {
        var link = Map.EntityLinks[linkId - 1];
        if (link.Kind != EnEntityLinkKind.Bound) continue;
        var other = link.EntityA == current ? link.EntityB : link.EntityA;
        if (group.Add(other)) queue.Enqueue(other);
      }
    }
    return group.ToList();
  }

  #endregion

  #region Entity links

  /// <summary>
  /// Link two different live entities. The link's kind says what it means; <see cref="EnEntityLinkKind.Bound"/>
  /// makes <see cref="RemoveEntity"/> remove both. The ends keep their order (by convention the owner first).
  /// </summary>
  /// <param name="spec">The link's caller-set fields.</param>
  /// <returns>The new link's id.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// The kind is undefined or <see cref="EnEntityLinkKind.None"/>; both ends are the same entity; an end is unknown
  /// or removed.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// A live link of the same kind already joins the same entities (in either order for a symmetric kind).
  /// </exception>
  public int AddEntityLink(LilEntityLinkSpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    CheckDefined(spec.Kind, "Entity link kind", nameof(spec));
    if (spec.Kind == EnEntityLinkKind.None) throw new ArgumentException("Entity link kind must not be None.", nameof(spec));
    if (spec.EntityA == spec.EntityB) throw new ArgumentException($"An entity link needs two different entities; both are {spec.EntityA}.", nameof(spec));
    GetLive(Map.Entities, spec.EntityA, "Entity", nameof(spec));
    GetLive(Map.Entities, spec.EntityB, "Entity", nameof(spec));
    if (FindLink(spec.Kind, spec.EntityA, spec.EntityB) is { } existing)
      throw new InvalidOperationException($"Entity link {existing} ({spec.Kind}) already joins entities {spec.EntityA} and {spec.EntityB}.");

    var link = new LilEntityLink { Id = Map.EntityLinks.Count + 1, Kind = spec.Kind, EntityA = spec.EntityA, EntityB = spec.EntityB };
    Map.EntityLinks.Add(link);
    IndexLink(link);
    return link.Id;
  }

  /// <summary>Remove a link only; both entities stay.</summary>
  /// <param name="id">Id of a live entity link.</param>
  /// <exception cref="ArgumentException">No such link, or it is removed.</exception>
  public void RemoveEntityLink(int id) => RemoveLink(GetLive(Map.EntityLinks, id, "Entity link", nameof(id)));

  /// <summary>The id of a live link of a kind joining two entities (any order: every kind so far is symmetric), or null.</summary>
  private int? FindLink(EnEntityLinkKind kind, int entityA, int entityB)
  {
    if (!_linksByEntity.TryGetValue(entityA, out var links)) return null;
    foreach (var linkId in links)
    {
      var link = Map.EntityLinks[linkId - 1];
      if (link.Kind == kind && (link.EntityA == entityB || link.EntityB == entityB)) return link.Id;
    }
    return null;
  }

  /// <summary>Add a live link to the index under both ends.</summary>
  private void IndexLink(LilEntityLink link)
  {
    foreach (var end in new[] { link.EntityA, link.EntityB })
    {
      if (!_linksByEntity.TryGetValue(end, out var links)) _linksByEntity.Add(end, links = []);
      links.Add(link.Id);
    }
  }

  /// <summary>Tombstone a live link and drop it from the index.</summary>
  private void RemoveLink(LilEntityLink link)
  {
    foreach (var end in new[] { link.EntityA, link.EntityB })
    {
      if (_linksByEntity.TryGetValue(end, out var links) && links.Remove(link.Id) && links.Count == 0) _linksByEntity.Remove(end);
    }
    link.Removed = true;
  }

  #endregion
}
