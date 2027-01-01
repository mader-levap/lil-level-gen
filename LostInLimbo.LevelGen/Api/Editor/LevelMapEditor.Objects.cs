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
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Editor;

/// <summary>Passages and entities: creation with rules, and removal (links: <c>LevelMapEditor.Links.cs</c>).</summary>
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
      throw new ArgumentException(Invariant($"A passage needs two different areas; both are {spec.AreaA}."), nameof(spec));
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
  /// <see cref="MapTolerances.PositionEpsilon"/>. A carried entity's instead lies in the closed box of its own
  /// footprint (its anchor is a cell of its support's footprint, and its pivot may rise past those cells). A mounted
  /// entity's <c>Position</c> (its attachment point) also lies on the mounted face's plane within that tolerance:
  /// <c>Floor</c> at <c>z</c>, <c>Ceiling</c> at <c>z + 1</c>, <c>XMinus</c> at <c>x</c>, <c>XPlus</c> at
  /// <c>x + 1</c>, likewise for Y.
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
  /// <see cref="LilMap.EntityTypes"/>; <c>PoiId</c> is set on a kind other than <see cref="EnEntityKind.Poi"/>, missing
  /// on a POI or <see cref="Guid.Empty"/>; the anchor or position is outside the coordinate limits; the position is not
  /// finite, outside the anchor box (for a carried entity: outside its own footprint) or off the mounted face's plane;
  /// the rotation is not a finite unit quaternion; the support is neither 0 nor a live entity; the variant is negative, or
  /// set on a <see cref="EnEntityKind.Reserve"/>.
  /// </exception>
  /// <exception cref="InvalidOperationException">
  /// The anchor cell is solid or not owned; the mount has no support, or too little of it touches supported faces;
  /// another live entity already realizes the POI; the support is unfit, or the entity doesn't rest on one of its
  /// surfaces; the footprint does not fit (a <c>Surface</c> type without a mount, the anchor not covered, a cell outside
  /// the limits, solid or unowned); the entity crosses a movement-blocking face, would be drawn into one or into a cell
  /// that can't hold it, covers an opening, overlaps another live entity, overlaps a live feature as drawn, or overlaps
  /// an entity carried by the same root. <see cref="FindEntityConflicts"/> lists these reasons without throwing; the
  /// message joins their texts.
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
    IndexSupport(entity);
    TouchEntity(entity);
    return entity.Id;
  }

  /// <summary>
  /// Find out, without changing anything, why <see cref="AddEntity"/> would refuse a spec whose input is
  /// valid. Lets builders try a spot without exceptions.
  /// </summary>
  /// <remarks>
  /// Errors come in this order, at most one per code except the per-entity and per-feature ones (overlaps, feature hits,
  /// stack overlaps):
  /// <list type="number">
  /// <item><see cref="EnIssueCode.MapEntityFootprintInvalid"/>, without a subject: it covers too many cells
  /// (<see cref="EntityFootprint"/>). Nothing later is checked then;</item>
  /// <item><see cref="EnIssueCode.MapEntityAnchorInvalid"/>: the anchor cell is solid or not owned (subject: the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityMountUnsupported"/>: the mount has no support (the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityPoiDuplicate"/>: another live entity realizes the POI (that entity, the POI);</item>
  /// <item><see cref="EnIssueCode.MapEntitySupportInvalid"/>, for a carried entity: the support is unfit (it lies in
  /// another space, has no Body or no surfaces, or not the hold at which it is to hold the entity, either end is a Reserve),
  /// or the entity has a mount, stands without rest faces or has an
  /// anchor outside the support's footprint, or, on a broken map, the support's footprint or the entity at the bottom
  /// of its chain can't be computed (the support). Nothing later is checked then;</item>
  /// <item><see cref="EnIssueCode.MapEntityNotOnSurface"/>: the support rests on no face, no rest face is down, the box
  /// isn't on and inside one of the surfaces of the face the support rests on, or it rises above a compartment a
  /// support below stands in (the support);</item>
  /// <item><see cref="EnIssueCode.MapEntityHoldInvalid"/>, instead of that for a held entity: it isn't exactly where the support holds it, or turned another way,
  /// or rises above such a compartment (the support), or something is held there already (the support, that entity);</item>
  /// <item><see cref="EnIssueCode.MapEntityFootprintInvalid"/>: a <c>Surface</c> type without a mount, the
  /// footprint missing the anchor, or a footprint cell outside the limits, solid or unowned (the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityCrossesBoundary"/>: a face whose boundary type blocks movement lies
  /// between two footprint cells, even with an opening on it (the face);</item>
  /// <item><see cref="EnIssueCode.MapEntityHitsBoundary"/>, only without a crossing: a <see cref="EnOccupancy.Body"/>
  /// entity (not a Reserve) doesn't fit between the boundaries around its footprint (the limiting face), or its drawn
  /// box (see <c>DrawnFit</c>; its root's shift, when carried) crosses a movement-blocking plane or its inner box
  /// reaches more than <see cref="MapTolerances.PositionEpsilon"/> into a movement-blocking boundary (the face);</item>
  /// <item><see cref="EnIssueCode.MapEntityFootprintInvalid"/> also when the drawn box spills into a cell outside the
  /// limits, solid or unowned (the cell);</item>
  /// <item><see cref="EnIssueCode.MapEntityBlocksOpening"/>: a claimed face surface is cut by an opening whose clear
  /// area or frame the entity covers (any opening, in its mount's face), or the drawn
  /// box comes within <see cref="MapTolerances.WallContactDistance"/> of an opening (its frame included) in a face of a
  /// cell it spills into or, for a <see cref="EnOccupancy.Body"/> entity (not a Reserve), beside its footprint (the
  /// opening, the face);</item>
  /// <item><see cref="EnIssueCode.MapEntityMountContactLow"/>, for a mounted grid entity, only after none of the
  /// footprint, spill and opening problems, with a fit and with support at the anchor: the drawn box face turned most
  /// toward the mount, projected onto its plane, has less than <see cref="StackingRules.MinContactFraction"/> over
  /// supported faces without an opening (the first unsupported face it touches);</item>
  /// <item><see cref="EnIssueCode.MapEntityOverlap"/>: one per live entity it overlaps, in ascending id order (that
  /// entity, a cell). A <see cref="EnEntityKind.Reserve"/> entity and any other sort overlap when they share a slot
  /// (the first shared cell), or when the other's drawn box spills out of its own cells into the reservation's box
  /// (<c>ReservationRules</c>; the spill cell); two reservations never do. Any other two entities whose types have a
  /// body or a surface overlap when their drawn boxes do (touching allowed; the cell of the overlap's center), a body
  /// near a wall counting up to the wall; a flat surface item never overlaps another flat one beside it, nor a body on
  /// the same mount plane. Entities on the same root are left to
  /// <see cref="EnIssueCode.MapEntityStackOverlap"/>;</item>
  /// <item><see cref="EnIssueCode.MapEntityHitsFeature"/>: one per live feature, in ascending id order (that feature):
  /// an entity whose root's footprint misses the feature's box overlaps its drawn box; a reservation has the feature's
  /// drawn box spill out of its box into the reservation's box;</item>
  /// <item><see cref="EnIssueCode.MapEntityStackOverlap"/>, for a carried entity: one per live
  /// <see cref="EnOccupancy.Body"/> entity on the same root whose box overlaps the spec's (exact test, touching allowed;
  /// not its own supports), in ascending id order (that entity).</item>
  /// </list>
  /// The proposed entity has no id yet, so it is never a subject. Footprint and slots: see <see cref="EntityFootprint"/>.
  /// </remarks>
  /// <param name="spec">The entity's caller-set fields.</param>
  /// <returns>The errors; empty when <see cref="AddEntity"/> would succeed.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="spec"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">The input is invalid, as for <see cref="AddEntity"/>.</exception>
  public IReadOnlyList<LilIssue> FindEntityConflicts(LilEntitySpec spec) => CollectEntityConflicts(CheckEntitySpec(spec));

  /// <summary>
  /// Whether a live non-reservation entity holds a cell's volume slot (<see cref="EnMount.None"/>), as
  /// <see cref="AddEntity"/> sees it: a body standing in the cell, not a carpet on its floor. For builder parts that
  /// route around entities (<c>PathKeeper</c>). Deterministic.
  /// </summary>
  /// <param name="spaceId">Id of the space.</param>
  /// <param name="cell">The cell.</param>
  /// <returns>True when the volume is held.</returns>
  internal bool IsVolumeHeld(int spaceId, LilPoint cell) => _occupancy.HasBlockingHolder(new LilSlotRef(spaceId, cell, EnMount.None));

  /// <summary>
  /// Whether a live entity's or feature's drawn box spills into a box kept clear, as a reservation there would see it
  /// (<see cref="ReservationRules"/>): for builder parts that place reservations around drawn things
  /// (<c>PathKeeper</c>). Deterministic.
  /// </summary>
  /// <param name="spaceId">Id of a live space.</param>
  /// <param name="cells">The cells the box keeps; within the coordinate limits.</param>
  /// <param name="min">Minimum corner of the kept box, meters.</param>
  /// <param name="max">Maximum corner of the kept box, meters.</param>
  /// <returns>True when something is drawn into it.</returns>
  internal bool IsDrawnInto(int spaceId, LilBox cells, System.Numerics.Vector3 min, System.Numerics.Vector3 max)
  {
    var keep = ReservationRules.Of(cells, min, max);
    return FindSpillsInto(spaceId, keep).Count > 0 || FeaturesSpillingInto(Map.Spaces[spaceId - 1], keep).Any();
  }

  /// <summary>
  /// How much room there is above one surface of a live support, in meters, so a builder picks only items whose
  /// turned height fits. Geometry only: entities above (a wall shelf, a ceiling lamp) are left to
  /// <see cref="FindEntityConflicts"/>. Deterministic.
  /// </summary>
  /// <remarks>
  /// A surface of a face the support doesn't rest on gives 0 (a standing book's cover, a crate's top while it lies on
  /// its side; see <see cref="LilEntitySurface.Face"/>), and so does every surface of a support resting on no face. A
  /// compartment gives its own height. An open surface is measured as drawn (its height plus the realization offset of
  /// the support's root) along the support's up axis, up to the first ceiling over each cell column under it: the
  /// underside of a movement-blocking boundary (its plane minus half its thickness), or else the plane of an unowned,
  /// solid or out-of-limits cell; the smallest over the columns. A support whose up axis isn't a grid axis (tilted)
  /// gives 0 there. On a carried support, the room is no more than what is left under the compartments its supports
  /// stand in. At least 0.
  /// </remarks>
  /// <param name="supportId">Id of a live entity, on the grid or carried.</param>
  /// <param name="surfaceIndex">Index into its type's <see cref="LilEntityType.Surfaces"/>.</param>
  /// <returns>The headroom, meters, ≥ 0.</returns>
  /// <exception cref="ArgumentException">No live entity has <paramref name="supportId"/>, or its footprint or its root's can't be computed.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="surfaceIndex"/> is not an index of its type's surfaces.</exception>
  public float FindSurfaceHeadroom(int supportId, int surfaceIndex)
  {
    var support = GetLive(Map.Entities, supportId, "Entity", nameof(supportId));
    var type = Map.EntityTypes[support.Type];
    if (surfaceIndex < 0 || surfaceIndex >= type.Surfaces.Count)
      throw new ArgumentOutOfRangeException(nameof(surfaceIndex), surfaceIndex, Invariant($"Entity {supportId}'s type has {type.Surfaces.Count} surfaces."));
    if (!EntityFootprint.CanCompute(support, type))
      throw new ArgumentException(Invariant($"Entity {supportId}'s footprint can't be computed."), nameof(supportId));
    var root = StackingRules.RootOf(Map, support);
    if (root is null || root.Type >= Map.EntityTypes.Count || !EntityFootprint.CanCompute(root, Map.EntityTypes[root.Type]))
      throw new ArgumentException(Invariant($"Entity {supportId}'s root can't be found or its footprint can't be computed."), nameof(supportId));
    return SurfaceHeadroom.Measure(Map, support, root, surfaceIndex);
  }

  /// <summary>Validate a spec's input and build the entity it would add (with the next id).</summary>
  private LilEntity CheckEntitySpec(LilEntitySpec spec)
  {
    if (spec is null) throw new ArgumentNullException(nameof(spec));
    GetLiveSpace(spec.SpaceId, nameof(spec));
    CheckEntityInput(spec);
    CheckEntityType(spec.Type, nameof(spec));
    if (!MapRules.IsOccupancyFor(spec.Kind, Map.EntityTypes[spec.Type].Occupancy))
      throw new ArgumentException(Invariant($"Entity type {spec.Type} is Exact, which only a Reserve entity may be, not a {spec.Kind}."), nameof(spec));
    if (spec.Support != 0) GetLive(Map.Entities, spec.Support, "Support entity", nameof(spec));
    var entity = new LilEntity
    {
      Id = Map.Entities.Count + 1,
      Kind = spec.Kind,
      Type = spec.Type,
      SpaceId = spec.SpaceId,
      Position = spec.Position,
      Rotation = spec.Rotation,
      Anchor = spec.Anchor,
      Mount = spec.Mount,
      Support = spec.Support,
      Hold = spec.Hold,
      PoiId = spec.PoiId,
      Variant = spec.Variant,
    };
    if (entity.Support != 0 && MapRules.IsPositionPlaced(Map, entity) != true)
      throw new ArgumentException(Invariant($"Position {spec.Position} lies outside the carried entity's own footprint."), nameof(spec));
    return entity;
  }

  /// <summary>Every map-state reason to refuse an entity with valid input (see <see cref="FindEntityConflicts"/>).</summary>
  private IReadOnlyList<LilIssue> CollectEntityConflicts(LilEntity entity)
  {
    var space = Map.Spaces[entity.SpaceId - 1];
    var type = Map.EntityTypes[entity.Type];
    var issues = new IssueCollector();
    if (EntityFootprint.IsTooLarge(entity, type))
    {
      issues.Error(EnIssueCode.MapEntityFootprintInvalid, $"The entity covers more than {MapRules.MaxFootprintCells} cells.");
      return issues.ToResult().Issues;
    }
    var anchor = LilIssueSubject.Cell(entity.SpaceId, entity.Anchor);
    if (space.GetCell(entity.Anchor).Fill == EnCellFill.Solid)
      issues.Error(EnIssueCode.MapEntityAnchorInvalid,
        $"Anchor cell {MapText.Format(entity.Anchor)} is solid; anchor the entity in the cell in front of the solid.", anchor);
    else if (space.GetOwner(entity.Anchor) == 0)
      issues.Error(EnIssueCode.MapEntityAnchorInvalid, $"Anchor cell {MapText.Format(entity.Anchor)} is not owned by any area.", anchor);
    if (entity.Mount != EnMount.None && !MapRules.HasSupport(Map, space, entity.Anchor, entity.Mount))
      issues.Error(EnIssueCode.MapEntityMountUnsupported, $"Mount {entity.Mount} of cell {MapText.Format(entity.Anchor)} has no support.", anchor);
    if (entity.PoiId is { } poiId && _poiIds.TryGetValue(poiId, out var poiHolder))
      issues.Error(EnIssueCode.MapEntityPoiDuplicate, Invariant($"POI {poiId} is already realized by live entity {poiHolder}."),
        LilIssueSubject.Entity(poiHolder), LilIssueSubject.Poi(poiId));

    LilEntity? root = null;
    if (entity.Support != 0)
    {
      var supportSubject = LilIssueSubject.Entity(entity.Support);
      if (StackingRules.SupportProblem(Map, entity, type) is { } supportProblem)
      {
        issues.Error(EnIssueCode.MapEntitySupportInvalid, $"The entity can't be carried: {supportProblem}.", supportSubject);
        return issues.ToResult().Issues;
      }
      var support = Map.Entities[entity.Support - 1];
      root = StackingRules.SoundRootOf(Map, entity);
      if (root is null || !EntityFootprint.CanCompute(support, Map.EntityTypes[support.Type]))
      {
        issues.Error(EnIssueCode.MapEntitySupportInvalid,
          Invariant($"The entity can't be carried: its support {support.Id} is broken, or the chain of supports below it is."), supportSubject);
        return issues.ToResult().Issues;
      }
      var supportType = Map.EntityTypes[support.Type];
      if (entity.Hold is { } hold)
      {
        if (StackingRules.HoldProblem(Map, entity, type, support, supportType) is { } holdProblem)
          issues.Error(EnIssueCode.MapEntityHoldInvalid, $"The entity isn't where it is held: {holdProblem}.", supportSubject);
        else if (HeldAt(support.Id, hold) is { } held)
          issues.Error(EnIssueCode.MapEntityHoldInvalid, Invariant($"Entity {support.Id} already holds entity {held} at hold {hold}."), supportSubject,
            LilIssueSubject.Entity(held));
      }
      else if (StackingRules.PoseProblem(Map, entity, type, support, supportType) is { } poseProblem)
        issues.Error(EnIssueCode.MapEntityNotOnSurface, $"The entity doesn't rest on its support: {poseProblem}.", supportSubject);
    }

    var slots = root is null ? EntityFootprint.Slots(entity, type) : EntityFootprint.Slots(entity, type, root, Map.EntityTypes[root.Type]);
    EntityPlacementRules.CheckPlacement(Map, space, entity, type, root ?? entity, slots, "The entity", issues);
    CollectOverlaps(entity, type, root, slots, issues);
    CollectFeatureHits(entity, type, root ?? entity, issues);
    if (root is not null) CollectStackOverlaps(entity, type, root, issues);
    return issues.ToResult().Issues;
  }

  /// <summary>
  /// One overlap error per live entity it overlaps, ascending id: a reservation against the other sort by slot
  /// (<see cref="SlotOccupancy.FindReservationConflicts"/>, the first shared cell), else by the other's drawn box reaching
  /// into the reservation's box (<see cref="ReservationRules"/>, the cell where it does); anything else also by drawn box
  /// (<see cref="DrawnOverlapRules"/>, the overlap cell) against the entities that take part, found over its drawn cells
  /// grown by one cell (<see cref="DrawnOverlapRules.SearchCells"/>) with everything carried on the grid entities found
  /// there. Entities on its own root are left to <see cref="CollectStackOverlaps"/>.
  /// </summary>
  private void CollectOverlaps(LilEntity entity, LilEntityType type, LilEntity? root, IReadOnlyList<LilSlotRef> slots, IssueCollector issues)
  {
    var overlaps = _occupancy.FindReservationConflicts(entity.Kind, type.Occupancy, slots);
    var ownRoot = root ?? entity;
    if (ReservationRules.Of(entity, type) is { } keep)
    {
      foreach (var pair in FindSpillsInto(entity.SpaceId, keep))
        if (!overlaps.ContainsKey(pair.Key)) overlaps.Add(pair.Key, pair.Value);
    }
    else if (DrawnOverlapRules.Of(Map, entity, type, ownRoot) is { } claimant)
    {
      var spillCells = EntityPlacementRules.DrawnCells(claimant.Cells, claimant.DrawnMin, claimant.DrawnMax);
      // A drawn box in its own cells spills nowhere, so only the exact ones matter.
      foreach (var id in _occupancy.FindReservationHolders(entity.SpaceId, spillCells, onlyExact: spillCells == claimant.Cells))
      {
        if (overlaps.ContainsKey(id)) continue;
        var reservation = Map.Entities[id - 1];
        if (ReservationRules.Of(reservation, Map.EntityTypes[reservation.Type]) is { } kept && ReservationRules.Hit(kept, claimant) is { } cell)
          overlaps.Add(id, cell);
      }
      var candidates = _occupancy.FindCandidates(entity.SpaceId, DrawnOverlapRules.SearchCells(claimant));
      foreach (var id in candidates.ToArray())
        if (Map.Entities[id - 1].Support == 0) candidates.UnionWith(CarriedOn(id));
      foreach (var id in candidates)
      {
        if (overlaps.ContainsKey(id)) continue;
        if (ParticipantOf(id, exceptRootId: ownRoot.Id) is not { } participant) continue;
        if (DrawnOverlapRules.Overlap(claimant, participant) is { } cell) overlaps.Add(id, cell);
      }
    }
    foreach (var (holder, cell) in overlaps)
      issues.Error(EnIssueCode.MapEntityOverlap, Invariant($"The entity overlaps live entity {holder} in cell {MapText.Format(cell)}."),
        LilIssueSubject.Entity(holder), LilIssueSubject.Cell(entity.SpaceId, cell));
  }

  /// <summary>
  /// One <see cref="EnIssueCode.MapEntityHitsFeature"/> per live feature the entity's drawn box overlaps, ascending id
  /// (see <see cref="FeatureFitRules"/>), found over its drawn cells grown by one cell.
  /// </summary>
  private void CollectFeatureHits(LilEntity entity, LilEntityType type, LilEntity root, IssueCollector issues)
  {
    var space = Map.Spaces[entity.SpaceId - 1];
    if (ReservationRules.Of(entity, type) is { } keep)
    {
      foreach (var (id, kind) in FeaturesSpillingInto(space, keep))
        issues.Error(EnIssueCode.MapEntityHitsFeature, Invariant($"Feature {id} ({kind}) would be drawn into the reservation."), LilIssueSubject.Feature(id));
      return;
    }
    if (DrawnOverlapRules.Of(Map, entity, type, root) is not { } participant) return;
    foreach (var id in FeatureFitRules.FeaturesIn(space, DrawnOverlapRules.SearchCells(participant)))
    {
      var feature = Map.Features[id - 1];
      if (FeatureFitRules.DrawnBoxOf(Map, feature) is not { } drawn || !FeatureFitRules.EntityHits(participant, feature, drawn)) continue;
      issues.Error(EnIssueCode.MapEntityHitsFeature, Invariant($"The entity would be drawn into feature {id} ({feature.Kind})."), LilIssueSubject.Feature(id));
    }
  }

  /// <summary>
  /// One stack overlap error per live <see cref="EnOccupancy.Body"/> entity carried by the same root whose box overlaps
  /// the entity's (exact test), ascending id, except the entity's own supports below it, which it rests on or stands
  /// inside, and any whose footprint can't be computed (a broken map). Nothing for an entity without a body.
  /// </summary>
  private void CollectStackOverlaps(LilEntity entity, LilEntityType type, LilEntity root, IssueCollector issues)
  {
    if ((type.Occupancy & EnOccupancy.Body) == 0) return;
    var below = StackingRules.SupportsBelow(Map, entity);
    foreach (var otherId in CarriedOn(root.Id))
    {
      if (below.Contains(otherId)) continue;
      var other = Map.Entities[otherId - 1];
      var otherType = Map.EntityTypes[other.Type];
      if ((otherType.Occupancy & EnOccupancy.Body) == 0 || !EntityFootprint.CanCompute(other, otherType)) continue;
      if (!StackingRules.BoxesOverlap(entity, type, other, otherType)) continue;
      issues.Error(EnIssueCode.MapEntityStackOverlap, Invariant($"The entity overlaps live entity {otherId}, carried by the same root {root.Id}."),
        LilIssueSubject.Entity(otherId));
    }
  }

  /// <summary>
  /// The live non-reservation entities whose drawn boxes reach into a kept box (<see cref="ReservationRules"/>), with the
  /// cell where they do, ascending id: found over the kept cells grown by one cell, with everything carried on the grid entities
  /// found there.
  /// </summary>
  private SortedDictionary<int, LilPoint> FindSpillsInto(int spaceId, ReservationRules.Keep keep)
  {
    var result = new SortedDictionary<int, LilPoint>();
    var candidates = _occupancy.FindCandidates(spaceId, ReservationRules.SearchCells(keep));
    foreach (var id in candidates.ToArray())
      if (Map.Entities[id - 1].Support == 0) candidates.UnionWith(CarriedOn(id));
    foreach (var id in candidates)
    {
      if (ParticipantOf(id) is not { } participant) continue;
      if (ReservationRules.Hit(keep, participant) is { } cell) result.Add(id, cell);
    }
    return result;
  }

  /// <summary>
  /// A live entity as the drawn overlap test sees it (<see cref="DrawnOverlapRules.Of"/>), or null when it takes no part.
  /// On a broken map that includes an entity whose own footprint can't be computed or without a sound root
  /// (<see cref="StackingRules.SoundRootOf"/>): the support index lists such entities, though they claim nothing.
  /// </summary>
  /// <param name="id">Id of the live entity.</param>
  /// <param name="exceptRootId">Root whose entities (itself included) take no part; 0 for none.</param>
  private DrawnOverlapRules.Participant? ParticipantOf(int id, int exceptRootId = 0)
  {
    var entity = Map.Entities[id - 1];
    var type = Map.EntityTypes[entity.Type];
    if (!EntityFootprint.CanCompute(entity, type) || StackingRules.SoundRootOf(Map, entity) is not { } root || root.Id == exceptRootId) return null;
    return DrawnOverlapRules.Of(Map, entity, type, root);
  }

  /// <summary>The live features whose drawn boxes spill out of their boxes into a kept box, ascending id.</summary>
  private IEnumerable<(int Id, EnFeatureKind Kind)> FeaturesSpillingInto(LilSpace space, ReservationRules.Keep keep)
  {
    foreach (var id in FeatureFitRules.FeaturesIn(space, ReservationRules.SearchCells(keep)))
    {
      var feature = Map.Features[id - 1];
      if (FeatureFitRules.DrawnBoxOf(Map, feature) is { } drawn && ReservationRules.SpillHit(keep, feature.Box, drawn.Min, drawn.Max) is not null)
        yield return (id, feature.Kind);
    }
  }

  /// <summary>Ids of the live entities above a root (up the support index), ascending.</summary>
  private SortedSet<int> CarriedOn(int rootId)
  {
    var result = new SortedSet<int>();
    var queue = new Queue<int>();
    queue.Enqueue(rootId);
    while (queue.Count > 0)
    {
      if (!_carriedBySupport.TryGetValue(queue.Dequeue(), out var carried)) continue;
      foreach (var id in carried)
      {
        if (result.Add(id)) queue.Enqueue(id);
      }
    }
    return result;
  }

  /// <summary>The live entity that another one holds at one of its holds; null when there is none.</summary>
  private int? HeldAt(int supportId, int hold)
  {
    if (!_carriedBySupport.TryGetValue(supportId, out var carried)) return null;
    foreach (var id in carried)
      if (Map.Entities[id - 1].Hold == hold) return id;
    return null;
  }

  /// <summary>Add a live carried entity to the support index.</summary>
  private void IndexSupport(LilEntity entity)
  {
    if (entity.Support == 0) return;
    if (!_carriedBySupport.TryGetValue(entity.Support, out var carried)) _carriedBySupport.Add(entity.Support, carried = []);
    carried.Add(entity.Id);
  }

  /// <summary>Remove an entity from the support index, as carried and as support.</summary>
  private void UnindexSupport(LilEntity entity)
  {
    _carriedBySupport.Remove(entity.Id);
    if (entity.Support != 0 && _carriedBySupport.TryGetValue(entity.Support, out var carried) && carried.Remove(entity.Id) && carried.Count == 0)
      _carriedBySupport.Remove(entity.Support);
  }

  /// <summary>
  /// Add an entity's slots to the occupancy index (the other holders of a slot stay). Skips an entity of a broken map
  /// (space not live, type out of range, footprint not computable); the validator reports those.
  /// </summary>
  private void HoldSlots(LilEntity entity)
  {
    if (TryGetSlots(entity, out var slots)) _occupancy.Hold(entity.Kind, Map.EntityTypes[entity.Type].Occupancy, entity.Id, slots);
  }

  /// <summary>Remove an entity's slots from the occupancy index, only where it is a holder.</summary>
  private void ReleaseSlots(LilEntity entity)
  {
    if (TryGetSlots(entity, out var slots)) _occupancy.Release(entity.Kind, Map.EntityTypes[entity.Type].Occupancy, entity.Id, slots);
  }

  /// <summary>
  /// The slots of an entity. False (it claims nothing) when its space, type or footprint input is broken, or when it is
  /// carried with an unfit support or without a sound root (<see cref="StackingRules.SoundRootOf"/>). A support removed
  /// in the same group still counts, so release matches hold.
  /// </summary>
  private bool TryGetSlots(LilEntity entity, out IReadOnlyList<LilSlotRef> slots)
  {
    slots = Array.Empty<LilSlotRef>();
    if (entity.SpaceId < 1 || entity.SpaceId > Map.Spaces.Count || Map.Spaces[entity.SpaceId - 1].Removed) return false;
    if (entity.Type == 0 || entity.Type >= Map.EntityTypes.Count) return false;
    var type = Map.EntityTypes[entity.Type];
    if (!EntityFootprint.CanCompute(entity, type)) return false;
    if (entity.Support == 0)
    {
      slots = EntityFootprint.Slots(entity, type);
      return true;
    }

    if (StackingRules.SupportProblem(Map, entity, type) is not null) return false;
    if (StackingRules.SoundRootOf(Map, entity, allowRemoved: true) is not { } root) return false;
    slots = EntityFootprint.Slots(entity, type, root, Map.EntityTypes[root.Type]);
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
    if (!MapRules.IsValidVariant(spec.Kind, spec.Variant))
      throw new ArgumentException(Invariant($"Variant {spec.Variant} of a {spec.Kind} is not allowed: it must be at least 0, and a Reserve has none."), param);
    if (!CoordinateLimits.IsCellInLimits(spec.Anchor))
      throw new ArgumentException(Invariant($"Anchor {spec.Anchor} is outside the coordinate limits."), param);
    if (!CoordinateLimits.IsPositionInLimits(spec.Position))
      throw new ArgumentException(Invariant($"Position {spec.Position} is not finite or outside the coordinate limits."), param);
    if (!MapRules.IsUnitRotation(spec.Rotation))
      throw new ArgumentException(Invariant($"Rotation {MapText.Format(spec.Rotation)} is not a finite unit quaternion."), param);
    if (spec.Support == 0 && !MapRules.IsInAnchorBox(spec.Position, spec.Anchor))
      throw new ArgumentException(Invariant($"Position {spec.Position} lies outside anchor cell {spec.Anchor}."), param);
    if (spec.Hold is { } hold && (hold < 0 || spec.Support == 0))
      throw new ArgumentException(Invariant($"Hold {hold} needs a support and must be at least 0."), param);
    if (spec.Mount != EnMount.None && !MapRules.IsOnMountPlane(spec.Position, spec.Anchor, spec.Mount))
      throw new ArgumentException(Invariant($"Position {spec.Position} is off the plane of mount {spec.Mount} of cell {spec.Anchor}."), param);
  }

  /// <summary>Reject entity type 0 (the "none" entry) or an index outside <see cref="LilMap.EntityTypes"/>.</summary>
  private void CheckEntityType(ushort type, string paramName)
  {
    if (type == 0 || type >= Map.EntityTypes.Count)
      throw new ArgumentException(
        Invariant($"Entity type {type} does not exist; add it with AddEntityType (the table has {Map.EntityTypes.Count} entries, entry 0 is reserved)."),
        paramName);
  }

  #endregion

  #region Del entities

  /// <summary>
  /// Remove an entity together with every object connected to it through <see cref="EnObjectLinkKind.Bound"/> links
  /// (following chains, across object kinds; see <see cref="RemoveBoundGroup"/>) and every entity it carries
  /// (<see cref="LilEntity.Support"/>, up the chain; one way: removing a carried entity keeps its support). For each
  /// removed entity: deletes the pieces sourced from it, frees its POI for another entity and frees its collision slots.
  /// </summary>
  /// <param name="id">Id of a live entity.</param>
  /// <returns>The removed objects, sorted by kind, then id; always contains the entity.</returns>
  /// <exception cref="ArgumentException">No such entity, or it is removed.</exception>
  /// <exception cref="InvalidOperationException">A bound opening cannot be removed (a portal lies in it); nothing changed.</exception>
  public IReadOnlyList<LilMapObjectRef> RemoveEntity(int id)
  {
    GetLive(Map.Entities, id, "Entity", nameof(id));
    return RemoveBoundGroup(LilMapObjectRef.Entity(id));
  }

  /// <summary>Remove one live entity: its POI, slots, pieces and chunk stamp; links are left to the caller.</summary>
  private void RemoveSingleEntity(LilEntity entity)
  {
    if (entity.PoiId is { } poiId && _poiIds.TryGetValue(poiId, out var holder) && holder == entity.Id) _poiIds.Remove(poiId);
    ReleaseSlots(entity);
    UnindexSupport(entity);
    DeletePieces(EnPieceSource.Entity, entity.Id);
    TouchEntity(entity);
    entity.Removed = true;
  }

  #endregion
}
