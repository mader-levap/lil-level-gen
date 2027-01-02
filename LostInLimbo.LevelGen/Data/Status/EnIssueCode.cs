namespace LostInLimbo.LevelGen.Data.Status;

/// <summary>
/// Stable, machine-readable identifier of the kind of a <see cref="LilIssue"/>. Tests and tooling
/// should match on the code; <see cref="LilIssue.Message"/> is for humans and may change.
/// </summary>
/// <remarks>
/// <para>There is deliberately no value 0, so a <see langword="default"/> code is detectably invalid.</para>
/// <para>
/// Declared <c>ushort</c> (not <c>byte</c> like map-data enums) so map codes fit their ranges:
/// 1-9 generic, 10-199 graph checks (10-29 fundamentals, 30-49 structure, 50+ reachability), 200-399 structural
/// map checks (200-219 fundamentals, 220-239 references, 240-269 geometry, 270-369 objects, 370-399 against the theme catalog); 400-499 are reserved
/// for map-graph consistency checks; 500-599 theme catalog checks (500-519 general, 520-559 assets, 560-579 themes, 580-599
/// degeneration).
/// </para>
/// </remarks>
public enum EnIssueCode : ushort
{
  #region Generic

  /// <summary>A graph or map builder failed.</summary>
  BuildFailure = 1,
  /// <summary>Deliberate failure requested by a debug hook (see <see cref="Config.CnfDebug"/>).</summary>
  DebugFailure = 2,
  /// <summary>Deliberate warning requested by a debug hook (see <see cref="Config.CnfDebug"/>).</summary>
  DebugWarning = 3,

  #endregion

  #region Graph: fundamentals and indexes

  /// <summary>The graph is <see langword="null"/>.</summary>
  GraphNull = 10,
  /// <summary>The graph has no nodes.</summary>
  GraphEmpty,
  /// <summary>A node has an empty id.</summary>
  NodeIdEmpty,
  /// <summary>Two nodes share an id.</summary>
  NodeIdDuplicate,
  /// <summary>A POI has an empty id.</summary>
  PoiIdEmpty,
  /// <summary>Two POIs share an id.</summary>
  PoiIdDuplicate,
  /// <summary>The graph has no Start POI.</summary>
  StartPoiMissing,
  /// <summary>The graph has no Exit POI.</summary>
  ExitPoiMissing,

  #endregion

  #region Graph: structure

  /// <summary>A mandatory Goal POI sits in a secret node.</summary>
  GoalInSecretNode = 30,
  /// <summary>An edge has an empty id.</summary>
  EdgeIdEmpty,
  /// <summary>Two edges share an id.</summary>
  EdgeIdDuplicate,
  /// <summary>An edge references a node that does not exist.</summary>
  EdgeMissingNode,
  /// <summary>An edge connects a node to itself.</summary>
  EdgeSelfLoop,
  /// <summary>A condition has an empty RequiresPoi.</summary>
  ConditionPoiEmpty,
  /// <summary>A condition references a POI that does not exist.</summary>
  ConditionPoiMissing,
  /// <summary>A solution condition references a POI that is not a Solution.</summary>
  ConditionPoiNotSolution,
  /// <summary>A node has more edges than its MaxEdges cap.</summary>
  NodeOverMaxEdges,

  #endregion

  #region Graph: reachability

  /// <summary>A reachable conditioned passage can never be opened (softlock).</summary>
  ConditionUnsatisfiable = 50,
  /// <summary>A Goal POI is trapped behind a one-way passage whose far side never reaches an exit.</summary>
  GoalTrapped,
  /// <summary>A needed Solution POI is trapped behind a one-way passage whose far side never reaches an exit.</summary>
  SolutionTrapped,
  /// <summary>A one-way passage leads into a region that never reaches an exit.</summary>
  OneWayPointOfNoReturn,
  /// <summary>A Goal POI is left behind by a one-way passage the player must cross to reach the exit.</summary>
  GoalStranded,
  /// <summary>
  /// A Solution POI the far side of a one-way passage needs can be left behind: a player may cross
  /// before fetching it, and the far side then never reaches an exit or a mandatory goal, nor a way back.
  /// </summary>
  SolutionStranded,
  /// <summary>An exit node is not reachable from any start.</summary>
  ExitUnreachable,
  /// <summary>A start node cannot reach any exit.</summary>
  StartCannotReachExit,
  /// <summary>Some nodes are not reachable from any start.</summary>
  NodesUnreachable,

  #endregion

  #region Map: fundamentals

  /// <summary>The map is <see langword="null"/>.</summary>
  MapNull = 200,
  /// <summary>A list of the map, or a list or box inside a map object, is <see langword="null"/>.</summary>
  MapListNull,
  /// <summary>An object, table entry, string or lock in a map list is <see langword="null"/>.</summary>
  MapEntryNull,
  /// <summary>An object's id is not its list index + 1, or a table entry's id is not its index.</summary>
  MapIdNotDense,
  /// <summary>A boundary type, finish or entity type table holds more than <see cref="Result.Map.LilMap.MaxTableCount"/> entries.</summary>
  MapTableTooLarge,
  /// <summary>A grid chunk key lies outside the key range of the coordinate limits.</summary>
  MapChunkKeyOutOfLimits,
  /// <summary>The string, boundary type, finish or entity type table has no entries, so its reserved entry 0 is missing.</summary>
  MapTableEmpty,

  #endregion

  #region Map: references

  /// <summary>A string id lies outside the string table.</summary>
  MapStringIdOutOfRange = 220,
  /// <summary>
  /// An object's id reference names no object (beyond its list, or 0 where 0 is not allowed), or a link end names an
  /// object kind that cannot be linked.
  /// </summary>
  MapReferenceMissing,
  /// <summary>An object's id reference names a removed object.</summary>
  MapReferenceRemoved,
  /// <summary>A cell's material, a face's boundary type or finish, a piece's finish, or an entity's type lies outside its table.</summary>
  MapTableIndexOutOfRange,
  /// <summary>A cell's feature, a face's opening or an owner entry names no object.</summary>
  MapGridReferenceMissing,
  /// <summary>A cell's feature, a face's opening or an owner entry names a removed object.</summary>
  MapGridReferenceRemoved,

  #endregion

  #region Map: geometry

  /// <summary>String 0 is not the empty string.</summary>
  MapStringZeroNotEmpty = 240,
  /// <summary>A string appears twice in the string table.</summary>
  MapStringDuplicate,
  /// <summary>A boundary type, finish or entity type has the wrong key: non-zero on entry 0, or 0 on another entry.</summary>
  MapTableKeyInvalid,
  /// <summary>Two entries of the boundary type, finish or entity type table share a key; upper and lower case make no difference.</summary>
  MapTableKeyDuplicate,
  /// <summary>A boundary type's kind is undefined, <c>None</c> on an entry other than 0, or not <c>None</c> on entry 0.</summary>
  MapBoundaryTypeKindInvalid,
  /// <summary>A boundary type has undefined flag bits, or entry 0 has flags.</summary>
  MapBoundaryTypeFlagsInvalid,
  /// <summary>A boundary type's thickness is not 0 on entry 0, or not finite with 0 &lt; thickness &lt; 1 m on another entry.</summary>
  MapBoundaryTypeThicknessInvalid,
  /// <summary>
  /// An entity type's box or inner box is invalid: not zero on entry 0; on another entry a corner not finite or outside
  /// the coordinate limits, min above max on an axis, more than 262,144 m³ (a side below 1 m counts as 1 m), a <c>Body</c> box
  /// without a positive extent on every axis, or an inner corner outside the box.
  /// </summary>
  MapEntityTypeBoxInvalid,
  /// <summary>
  /// An entity type has undefined occupancy bits, entry 0 has occupancy, <c>Exact</c> isn't together with <c>Body</c> alone, or an
  /// entity that isn't a <c>Reserve</c> has a type with <c>Exact</c>.
  /// </summary>
  MapEntityTypeOccupancyInvalid,
  /// <summary>
  /// An entity type's stacking data is invalid: entry 0 has surfaces or rest faces; a surface has a face that is not
  /// exactly one face, a corner not finite or outside the coordinate limits, min above max on an axis, an empty standing
  /// area, lies outside the type's box, or sits on a type without <c>Body</c>; or the rest faces have undefined bits.
  /// </summary>
  MapEntityTypeStackingInvalid,
  /// <summary>A position, rotation, scale, inset or frame protrusion holds NaN or an infinity.</summary>
  MapFloatNotFinite,
  /// <summary>A rotation is not a unit quaternion within <see cref="Result.Map.MapTolerances.RotationEpsilon"/>.</summary>
  MapRotationNotUnit,
  /// <summary>An entity or piece position lies outside the coordinate limits.</summary>
  MapPositionOutOfLimits,
  /// <summary>A box, rect or anchor of an object is invalid or lies outside the coordinate limits.</summary>
  MapGeometryOutOfLimits,
  /// <summary>A cell is not canonical (its fill uses another fill's field, its shape is not <c>Full</c>, or its fill is undefined).</summary>
  MapCellNotCanonical,
  /// <summary>A feature cell lies outside its feature's box, or in another space than the feature.</summary>
  MapFeatureCellOutsideBox,
  /// <summary>A cell in a feature's box is not a cell of that feature.</summary>
  MapFeatureBoxNotFilled,
  /// <summary>A face between two cells of the same feature is not fully empty.</summary>
  MapFeatureInnerFaceNotEmpty,
  /// <summary>A face's boundary kind does not fit its axis: <c>Slab</c> off a Z face, or <c>Wall</c>/<c>Railing</c> on one.</summary>
  MapFaceBoundaryAxisMismatch,
  /// <summary>A face between two solid cells is not fully empty.</summary>
  MapFaceBetweenSolidsNotEmpty,
  /// <summary>A face between a solid and a non-solid cell has a finish on the solid side.</summary>
  MapFaceSolidSideFinish,
  /// <summary>A face between a solid and a non-solid cell carries an opening, and no portal end lies on it.</summary>
  MapFaceSolidSideOpening,
  /// <summary>A face between a solid and a non-solid cell has a boundary type that does not block sight.</summary>
  MapFaceSolidSideSeeThrough,
  /// <summary>A face with no boundary between two non-solid cells has a finish.</summary>
  MapFaceOpenFinishes,
  /// <summary>A space's <c>Bounds</c> is not the tight box of its cells in use.</summary>
  MapSpaceBoundsNotTight,
  /// <summary>A space without cells in use has a live opening, feature or entity.</summary>
  MapSpaceWithoutBoundsReferenced,
  /// <summary>A removed space still holds non-default grid data or has <c>Bounds</c>.</summary>
  MapRemovedSpaceNotEmpty,
  /// <summary>A face without a boundary names a dominant side.</summary>
  MapFaceOpenDominant,

  #endregion

  #region Map: objects

  /// <summary>An enum field of a map object holds an undefined value, or an object link's kind is <c>None</c>.</summary>
  MapEnumUndefined = 270,
  /// <summary>A face of an opening's rect does not reference the opening, or a face outside the rect (or in another space) does.</summary>
  MapOpeningFaceMismatch,
  /// <summary>A face of an opening's rect has a boundary type without <c>BlocksMovement</c>.</summary>
  MapOpeningFaceNotBlocking,
  /// <summary>The faces of an opening's rect do not all share one boundary type.</summary>
  MapOpeningMixedBoundaryTypes,
  /// <summary>An opening's kind does not fit its rect's axis (doorways and arches on X/Y faces, hatches on Z faces).</summary>
  MapOpeningKindAxisMismatch,
  /// <summary>An opening's rect lies outside its space's bounds (faces on the max edge count as inside).</summary>
  MapOpeningOutsideSpaceBounds,
  /// <summary>An opening's locks are not sorted by type, then POI, or one repeats.</summary>
  MapOpeningLocksNotSorted,
  /// <summary>An opening's inset has a negative margin or leaves no clear area in its rect.</summary>
  MapOpeningInsetInvalid,
  /// <summary>An opening's frame stands out of its wall by a negative distance, or by 0.5 m or more, or is wider than its inset or negative.</summary>
  MapOpeningFrameInvalid,
  /// <summary>
  /// Warning: an opening's inset margin is smaller than the part of its rect a perpendicular boundary covers at that
  /// edge, so the clear area reaches into the boundary (holes and a doorway's bottom, its threshold, are not checked).
  /// </summary>
  MapOpeningInsetCovered,
  /// <summary>
  /// Error: the clear size of an opening, or of a run of openings joined into one, is below the minimum for its kind:
  /// no glass to speak of in a window, or too small for the player to walk or crawl through. Clear size is the rect
  /// less, at each edge, the larger of the inset and what perpendicular boundaries cover (the minimums are in
  /// <c>CnfValidMapOpt</c>).
  /// </summary>
  MapOpeningTooSmall,
  /// <summary>A stairs or ramp feature lacks a cardinal direction, or another kind has one.</summary>
  MapFeatureDirectionInvalid,
  /// <summary>A feature's mount is not allowed for its kind.</summary>
  MapFeatureMountInvalid,
  /// <summary>A mounted ladder or rope has nothing to hang on at a cell of its mounted side.</summary>
  MapFeatureMountUnsupported,
  /// <summary>
  /// A feature's shape doesn't suit its kind (stairs without a shape, another kind with one) or its box: a staircase's
  /// direction across the long side, a U-turn of odd width, a spiral not on 2 × 2, a straight flight under 2 layers.
  /// </summary>
  MapFeatureShapeInvalid,
  /// <summary>
  /// A staircase doesn't fit the rise between its floors: a cell under its near end or where it arrives has no floor,
  /// the rise is 0 or less, or the box is too short for the risers the rise needs.
  /// </summary>
  MapFeatureRiseUnfit,
  /// <summary>
  /// A feature's outer box (what is drawn) has a corner not finite or outside <c>[0, box size]</c>, no extent on an
  /// axis, or less than the box's extent where it must fill it: in height, along the direction of stairs and ramps, on
  /// every axis for a spiral; or a wall-mounted ladder's doesn't touch its mount's side.
  /// </summary>
  MapFeatureOuterInvalid,
  /// <summary>A feature's inner box has a corner not finite, min above max on an axis, or a corner outside its outer box.</summary>
  MapFeatureInnerInvalid,
  /// <summary>
  /// A staircase, or a ladder narrower than its box, can't be drawn between the walls beside it: even with its inner box
  /// clipping into their thickness, its drawn piece would cross a wall's plane.
  /// </summary>
  MapFeatureTooNarrow,
  /// <summary>
  /// Error: a flight of a staircase is too narrow to walk on: its drawn width less what is clipped into the walls
  /// beside it, shared by the two flights of a U-turn or a spiral, is below <c>CnfValidMapOpt.MinWalkWidth</c>.
  /// </summary>
  MapFeatureWidthTooSmall,
  /// <summary>Two features' drawn boxes overlap (touching is allowed): stairs shifted off a wall into the feature beside them.</summary>
  MapFeatureHitsFeature,
  /// <summary>A passage's direction is not allowed for its kind.</summary>
  MapPassageDirectionInvalid,
  /// <summary>An opening of a secret passage is not secret.</summary>
  MapPassageSecretOpeningVisible,
  /// <summary>An opening's <c>PassableFrom</c> breaks its passage's direction (one-way doors, vents and drops: the AreaA side only; otherwise both).</summary>
  MapPassageOpeningWrongSide,
  /// <summary>A <c>Realized</c> passage's elements don't realize its kind.</summary>
  MapPassageRealizationMismatch,
  /// <summary>A required passage of a finished map was never built: it is still <c>Planned</c>.</summary>
  MapPassageRequiredNotRealized,
  /// <summary>An opening's <c>PassageId</c> and the passage's <c>OpeningIds</c> disagree, or an element is listed by two passages.</summary>
  MapPassageLinkMismatch,
  /// <summary>An opening of a passage does not lie between cells under its <c>AreaA</c> and <c>AreaB</c>.</summary>
  MapPassageOpeningOutsideAreas,
  /// <summary>An opening of a passage in <c>AreaA</c>'s space lies outside the passage's <c>Region</c>.</summary>
  MapPassageOpeningOutsideRegion,
  /// <summary>A portal's direction differs from its passage's, or a one-way portal's ends are not on the AreaA (From) and AreaB (To) sides.</summary>
  MapPortalDirectionMismatch,
  /// <summary>A portal's end sizes don't match under its turn.</summary>
  MapPortalEndSizeMismatch,
  /// <summary>A portal end's faces don't let the player through from its side.</summary>
  MapPortalEndBlocked,
  /// <summary>A cell on a portal end's side is solid or unowned.</summary>
  MapPortalEndCellInvalid,
  /// <summary>Two portal ends share a face on the same side.</summary>
  MapPortalEndFaceShared,
  /// <summary>Area parent and child links disagree, or areas form a cycle of parents.</summary>
  MapAreaTreeInvalid,
  /// <summary>An area's <c>Depth</c> is not its distance from its root.</summary>
  MapAreaDepthMismatch,
  /// <summary>
  /// An area's role or state disagrees with its live children (a <c>Reserved</c>, <c>Planned</c>, <c>Building</c> or
  /// <c>Finalized</c> area with children, an <c>Expanded</c> one without) or with its stage (a <c>Building</c> area at
  /// stage 0 or less, any other area at a stage other than 0).
  /// </summary>
  MapAreaStateInvalid,
  /// <summary>
  /// An area's graph node ids are unsorted, repeated or empty, too many for its state or role, or (expanded) not the
  /// union of its children's.
  /// </summary>
  MapAreaGraphNodeIdsInvalid,
  /// <summary>
  /// An area's POI ids are unsorted, repeated or empty, listed on a reserved area, listed by two of its children, or
  /// (expanded) not exactly those of its children.
  /// </summary>
  MapAreaPoiIdsInvalid,
  /// <summary>
  /// A facade of an area is no wall, lies outside the coordinate limits, has an undefined front or bays that don't divide its
  /// length into 2s and 3s, or overlaps another one of the area.
  /// </summary>
  MapAreaFacadesInvalid,
  /// <summary>An area sets a subtheme or a zone, but no theme applies to it.</summary>
  MapAreaThemePathInvalid,
  /// <summary>An area tag is not a valid area tag: no namespace, an unknown one, or one areas may not carry (see <c>TagNamespaces</c>).</summary>
  MapAreaTagInvalid,
  /// <summary>An area's <c>Bounds</c> is not the tight box of the cells it and its same-space descendants own.</summary>
  MapAreaBoundsNotTight,
  /// <summary>A removed area lists a live child or has <c>Bounds</c>.</summary>
  MapRemovedAreaInvalid,
  /// <summary>Warning: a live leaf area owns no cells.</summary>
  MapLeafWithoutCells,
  /// <summary>An owner entry names an area of another space or one with live children.</summary>
  MapOwnerNotLiveLeaf,
  /// <summary>A face with a boundary has no owned cell on either side.</summary>
  MapBoundaryWithoutOwnedCell,
  /// <summary>An entity's anchor cell lies outside its space's bounds, is solid or is unowned.</summary>
  MapEntityAnchorInvalid,
  /// <summary>
  /// An entity's position lies outside its anchor cell, or for a carried entity outside its own footprint (beyond
  /// <see cref="Result.Map.MapTolerances.PositionEpsilon"/>).
  /// </summary>
  MapEntityPositionOutsideAnchor,
  /// <summary>An entity has type 0 (the reserved "none" entry).</summary>
  MapEntityTypeMissing,
  /// <summary>A POI entity lacks a non-empty <c>PoiId</c>, or another kind has one.</summary>
  MapEntityPoiMismatch,
  /// <summary>Two live entities realize the same POI.</summary>
  MapEntityPoiDuplicate,
  /// <summary>An entity realizes a POI in another area than the leaf the POI was handed to.</summary>
  MapEntityPoiOutsideArea,
  /// <summary>A mounted entity's position is off the plane of its mounted face.</summary>
  MapEntityMountOffPlane,
  /// <summary>A mounted entity has no support at its mounted face.</summary>
  MapEntityMountUnsupported,
  /// <summary>
  /// An entity's footprint, or a cell its drawn box spills into outside the footprint, lies outside the coordinate
  /// limits, is solid or unowned; or the footprint does not cover its anchor or has more than 262,144 cells; or a <c>Surface</c>
  /// entity has no mount.
  /// </summary>
  MapEntityFootprintInvalid,
  /// <summary>A face whose boundary type blocks movement lies between two cells of an entity's footprint (openings do not help).</summary>
  MapEntityCrossesBoundary,
  /// <summary>
  /// An entity covers a part of an opening (its clear area and frame; the whole faces where it is dressed) in a face surface it
  /// claims; or the entity is drawn in front of an opening, in its own cells
  /// (only something with a body) or in the next one (within the wall contact distance of the wall's surface, or of the
  /// opening's frame where it stands out).
  /// </summary>
  MapEntityBlocksOpening,
  /// <summary>
  /// An entity overlaps another live entity: a reservation and another entity claim the same collision slot (an <c>Exact</c>
  /// one: another entity's body is drawn into its box), or two
  /// other entities' drawn boxes overlap (touching allowed; a body near a wall counts as reaching it; a flat surface item
  /// under a body mounted on the same plane is allowed). Entities on one root are tested by
  /// <see cref="MapEntityStackOverlap"/> instead.
  /// </summary>
  MapEntityOverlap,
  /// <summary>
  /// A carried entity's support is unfit: its id is not lower, it lies in another space, it has no <c>Body</c> or no
  /// surfaces, either end is a <c>Reserve</c>, the carried entity has a mount or no rest faces, or
  /// its anchor lies outside the support's footprint.
  /// </summary>
  MapEntitySupportInvalid,
  /// <summary>
  /// A carried entity doesn't rest on its support: the support rests on no face (so it carries nothing), no rest face is
  /// turned down, its box bottom is at the height of no surface of the face the support rests on, no such surface at that
  /// height holds it (less than 80% of its face in contact on an open surface; not wholly inside a compartment), or it
  /// rises above a compartment that a support below it stands in.
  /// </summary>
  MapEntityNotOnSurface,
  /// <summary>
  /// Two carried <c>Body</c> entities on the same root overlap (exact box test; touching is allowed). An entity is not
  /// tested against its own supports.
  /// </summary>
  MapEntityStackOverlap,
  /// <summary>
  /// A <c>Body</c> entity, or a mounted <c>Surface</c> entity on the grid (never a <c>Reserve</c>), can't be drawn clear
  /// of movement-blocking boundaries: on some axis no position keeps its drawn box off the far side of a wall and its
  /// inner box out of the walls' thickness; or its drawn box (with its root's shift, when carried) crosses such a
  /// boundary's plane, or its inner box reaches into the boundary's thickness. Touching is allowed.
  /// </summary>
  MapEntityHitsBoundary,
  /// <summary>
  /// A mounted entity on the grid rests on too little of its mount: less than 80% of its face turned toward the mount,
  /// projected onto the mount plane, lies over faces of its drawn cells that support the mount, less what openings take
  /// of them.
  /// Not reported when the anchor's mounted face has no support (<see cref="MapEntityMountUnsupported"/>), the entity
  /// covers an opening (<see cref="MapEntityBlocksOpening"/>), its footprint or spill is invalid
  /// (<see cref="MapEntityFootprintInvalid"/>), or it can't be fitted between boundaries
  /// (<see cref="MapEntityHitsBoundary"/>).
  /// </summary>
  MapEntityMountContactLow,
  /// <summary>
  /// An entity's drawn box overlaps a feature's drawn box (touching allowed), unless the footprint of the entity's root
  /// (itself when not carried) meets the feature's box: an entity may stand in a feature cell, and what it carries goes with it.
  /// For a <c>Reserve</c> entity: a feature's drawn box spills out of the feature's box into the reservation's box.
  /// </summary>
  MapEntityHitsFeature,
  /// <summary>A <c>Reserve</c> entity's type claims no slots (occupancy none), so it reserves nothing.</summary>
  MapEntityReserveClaimsNothing,
  /// <summary>A piece's source fields don't fit its kind, or its source object lies in another space.</summary>
  MapPieceSourceInvalid,
  /// <summary>A piece has no asset key, a negative variant, a scale component ≤ 0, or hidden sides that are undefined or not allowed for its source.</summary>
  MapPieceValueInvalid,
  /// <summary>An id list inside an object (area tags or children, passage elements) is not strictly ascending.</summary>
  MapIdListNotAscending,
  /// <summary>
  /// A live object link joins an object to itself, repeats another live link of the same kind and ends (in either
  /// order), or breaks its kind's rule (a <c>Joined</c> link whose ends are not two neighboring openings).
  /// </summary>
  MapObjectLinkInvalid,
  /// <summary>The degeneration of the map or of an area is negative or not finite.</summary>
  MapDegenerationInvalid,
  /// <summary>The wear of the map or of an area is not from 0 to 1.</summary>
  MapWearInvalid,
  /// <summary>An entity's variant is negative, or a <c>Reserve</c> entity has one.</summary>
  MapEntityVariantInvalid,
  /// <summary>
  /// A secret opening has a dressing, or a dressing's depth is negative, 0.5 m or more, or set without a dressing.
  /// </summary>
  MapOpeningDressingInvalid,
  /// <summary>An arch is locked, secret or not passable from both sides, or an opening nobody can pass has locks.</summary>
  MapOpeningPassInvalid,

  #endregion

  #region Map: against the theme catalog

  /// <summary>An area that is played in has no theme.</summary>
  MapAreaThemeMissing = 370,
  /// <summary>An area names a theme, subtheme or zone the catalog lacks.</summary>
  MapAreaThemeUnknown,
  /// <summary>An area has a zone its subtheme doesn't allow, or one without a subtheme in a theme that has some.</summary>
  MapAreaZoneNotAllowed,
  /// <summary>An entity's type, reservations aside, is no entity asset of the catalog.</summary>
  MapEntityTypeNotInCatalog,
  /// <summary>An entity type's box or occupancy differs from its asset's.</summary>
  MapEntityTypeDiffers,
  /// <summary>An entity has a variant its asset lacks.</summary>
  MapEntityVariantUnknown,
  /// <summary>Pieces show an asset the catalog lacks, or stand in for one (then a warning).</summary>
  MapPieceAssetUnknown,
  /// <summary>A finish is no material of the catalog.</summary>
  MapFinishUnknown,
  /// <summary>
  /// An opening's asset is missing, no opening, or doesn't fit the opening's kind or its wall. A warning for a default asset, and
  /// when the theme has no default.
  /// </summary>
  MapOpeningAssetMisfit,
  /// <summary>An opening's margins have no room for its asset's frame beside the walls and slabs around it (a warning for a default asset).</summary>
  MapOpeningFrameUnfit,
  /// <summary>An opening's clear size differs from its asset's (a warning for a default asset).</summary>
  MapOpeningClearDiffers,
  /// <summary>An opening's frame stands out of the wall by another length than its asset's (a warning).</summary>
  MapOpeningProtrusionDiffers,
  /// <summary>An opening's frame has another width than its asset's (a warning).</summary>
  MapOpeningFrameDiffers,
  /// <summary>Joined openings differ in their asset, front or mirroring (a warning).</summary>
  MapOpeningRowMixed,
  /// <summary>A secret opening's asset isn't tagged as a disguised one (a warning).</summary>
  MapOpeningSecretUntagged,
  /// <summary>An opening's dressing is no dressing asset of the catalog, or can't dress its kind.</summary>
  MapOpeningDressingUnfit,
  /// <summary>An opening's dressing stands out of the wall by another length than the map says (a warning).</summary>
  MapOpeningDressingDepthDiffers,
  /// <summary>A face names a dominant side where no theme is (a warning).</summary>
  MapFaceDominantWithoutTheme,
  /// <summary>The faces of one opening name different dominant sides (a warning).</summary>
  MapOpeningDominantMixed,
  /// <summary>
  /// An entity's asset is a version for walls (<see cref="Theme.Assets.ThmAsset.NeedsWalls"/>), but the entity doesn't touch a wall at each side that needs one (a
  /// warning).
  /// </summary>
  MapEntityWallMissing,
  /// <summary>
  /// A held entity (<see cref="Result.Map.LilEntity.Hold"/>) isn't exactly where its support holds it or is turned another way, something else is held there
  /// already, its asset lacks the tag of what the support holds there, or an entity without a support names such a place.
  /// </summary>
  MapEntityHoldInvalid,
  /// <summary>A finish is a material with a color set, but walls and floors need one color.</summary>
  MapFinishColorSet,
  /// <summary>A finish is a material with a texture set, but walls and floors can't show single pictures.</summary>
  MapFinishTextureSet,

  #endregion

  #region Catalog: general

  /// <summary>A part of a theme catalog has a format version other than the library's.</summary>
  CatalogVersionUnsupported = 500,
  /// <summary>
  /// A key in a theme catalog is empty, not made of ASCII letters, digits, underscores and # in dotted segments, or
  /// reserved: a theme's for the shared tables, an asset's for "no threshold".
  /// </summary>
  CatalogKeyInvalid,
  /// <summary>Two themes have the same key; upper and lower case make no difference.</summary>
  CatalogThemeKeyDuplicate,
  /// <summary>A tag in theme data isn't valid, or is a structural one, which only areas carry.</summary>
  CatalogTagInvalid,
  /// <summary>Theme data names an asset, material, boundary type, theme, subtheme, zone or knob value that doesn't exist.</summary>
  CatalogReferenceMissing,
  /// <summary>Theme data names an asset of another kind than the place needs.</summary>
  CatalogAssetKindWrong,
  /// <summary>An enum value or flag in theme data is undefined.</summary>
  CatalogEnumUndefined,
  /// <summary>A weight or preference factor isn't a positive finite number (a theme's weight may be 0).</summary>
  CatalogWeightInvalid,

  #endregion

  #region Catalog: assets

  /// <summary>A boundary type of the catalog has no kind, or a thickness that isn't above 0 and below 1 m.</summary>
  CatalogBoundaryTypeInvalid = 520,
  /// <summary>An asset has no kind.</summary>
  CatalogAssetKindMissing,
  /// <summary>An asset lacks a field its kind requires.</summary>
  CatalogAssetFieldMissing,
  /// <summary>An asset sets a field that its kind doesn't use, or an occupancy that only reservations have.</summary>
  CatalogAssetFieldNotAllowed,
  /// <summary>An asset's box, inner box or clearance box is invalid.</summary>
  CatalogAssetBoxInvalid,
  /// <summary>A length of an asset (clear size, frame, depth, protrusion, relief, opening clearance) is out of range.</summary>
  CatalogAssetSizeInvalid,
  /// <summary>An asset stretches along axes its kind can't, or doesn't stretch along those its kind needs.</summary>
  CatalogAssetStretchInvalid,
  /// <summary>What an asset fits is empty or names no boundary kind.</summary>
  CatalogAssetFitsInvalid,
  /// <summary>
  /// A material slot has no name or one used twice, a fixed slot has no material, or a slot that reads the piece has a
  /// material, an index the kind doesn't have, or a kind without piece materials.
  /// </summary>
  CatalogMaterialSlotInvalid,
  /// <summary>A variant replaces the material of a slot that doesn't exist or takes its material from the piece.</summary>
  CatalogVariantInvalid,
  /// <summary>A light's color, intensity, range or offset is invalid, or a spot light lacks a direction or a valid angle.</summary>
  CatalogLightInvalid,
  /// <summary>A clearance claims nothing, isn't kept in whole cells, or overlaps the asset's own box.</summary>
  CatalogClearanceInvalid,
  /// <summary>A surface for carried entities is invalid, lies outside the asset's box, or belongs to an asset without a body.</summary>
  CatalogSurfaceInvalid,
  /// <summary>A surface can never be used: the asset itself never rests in a way that turns it up (a warning).</summary>
  CatalogSurfaceUnusable,
  /// <summary>An anchor lies outside the clear area (0 to 1).</summary>
  CatalogAnchorInvalid,
  /// <summary>
  /// An opening's own model stands through the wall, a component through the wall doesn't stretch in depth, another component
  /// closes edges, an alternative is named twice, or the threshold doesn't stretch along all axes.
  /// </summary>
  CatalogComponentInvalid,
  /// <summary>A mirrored twin differs from its asset in size, place, fit or the alternatives of its components.</summary>
  CatalogMirrorDiffers,
  /// <summary>A part of a joined opening or dressing doesn't fit the same opening kinds as its asset.</summary>
  CatalogPartKindsDiffer,
  /// <summary>The parts of a joined opening differ in place or depth, so the frame jumps at the joint (a warning).</summary>
  CatalogPartsUneven,
  /// <summary>
  /// A component, part or mirrored twin has another number of variants than its asset, though looks match by number (a warning).
  /// </summary>
  CatalogVariantCountDiffers,
  /// <summary>An opening's clear size is below the default minimum for one of its kinds (a warning).</summary>
  CatalogOpeningTooSmall,
  /// <summary>An opening names a threshold though its frame has a lower edge, so there is no gap to fill (a warning).</summary>
  CatalogThresholdUnused,
  /// <summary>A number in the technical facts (<c>meta</c>) of the catalog or of an asset isn't above 0.</summary>
  CatalogMetaInvalid,
  /// <summary>A moving part of an entity neither slides nor turns, does so by an impossible amount, or sticks out of the entity while closed.</summary>
  CatalogMovingPartInvalid,
  /// <summary>
  /// A version of an entity for walls names no wall or no base, a base that is a version itself, or the same walls as another version, or it differs from its
  /// base in its box or tags, or collides where its base does not.
  /// </summary>
  CatalogWallVersionInvalid,
  /// <summary>
  /// A place at which an entity holds another one lies outside its box or takes no valid tag, or an asset with that tag isn't an entity with a body.
  /// </summary>
  CatalogHoldInvalid,
  /// <summary>No asset has the tag of what an entity holds at some place, so nothing is ever held there (a warning).</summary>
  CatalogHoldUnused,
  /// <summary>
  /// A color set has no colors or a text that isn't <c>#rrggbb</c>, or a wall, floor or similar surface uses a material with a color set.
  /// </summary>
  CatalogColorSetInvalid,
  /// <summary>No material names a color set (a warning).</summary>
  CatalogColorSetUnused,
  /// <summary>
  /// A texture set has no pictures, an image or pictures without a size, or a picture outside its image, or a wall, floor or similar surface
  /// uses a material with a texture set.
  /// </summary>
  CatalogTextureSetInvalid,
  /// <summary>No material names a texture set (a warning).</summary>
  CatalogTextureSetUnused,
  /// <summary>A wear set lacks its loss, or has a size or number that is out of range or a text that isn't <c>#rrggbb</c>.</summary>
  CatalogWearSetInvalid,
  /// <summary>No material names a wear set (a warning).</summary>
  CatalogWearSetUnused,

  #endregion

  #region Catalog: themes

  /// <summary>A theme names no builder, or a subtheme an empty one.</summary>
  CatalogBuilderMissing = 560,
  /// <summary>No theme has a weight above 0, so none can be drawn for a config (a warning).</summary>
  CatalogNoThemeDrawable,
  /// <summary>A graph hint is out of range: node counts, relative sizes, or a suitability outside 0 to 1.</summary>
  CatalogGraphHintInvalid,
  /// <summary>An include has neither keys nor tags, or excluded tags without tags.</summary>
  CatalogIncludeInvalid,
  /// <summary>An include's tags match nothing (a warning).</summary>
  CatalogIncludeEmpty,
  /// <summary>A degeneration range has a negative or non-finite bound, or its minimum above its maximum.</summary>
  CatalogDegenerationRangeInvalid,
  /// <summary>A default doesn't fit the place it is listed under.</summary>
  CatalogDefaultMisfit,
  /// <summary>A subtheme (or a theme without any) lacks defaults that builders rely on (a warning).</summary>
  CatalogDefaultMissing,
  /// <summary>A default half panel stands out further than the frame of a default opening in the same kind of wall (a warning).</summary>
  CatalogReliefTooDeep,
  /// <summary>A knob value excludes everything an include admits (a warning).</summary>
  CatalogKnobEmptiesInclude,
  /// <summary>A default used with a knob value has a tag that the knob value excludes (a warning).</summary>
  CatalogKnobExcludesDefault,
  /// <summary>A default that nothing ever uses, such as one for holes (a warning).</summary>
  CatalogDefaultUnused,

  #endregion

  #region Catalog: degeneration

  /// <summary>
  /// The start of the degeneration curve or of the corruption of surfaces is negative or not below its end, or a bound isn't finite.
  /// </summary>
  CatalogDegenerationCurveInvalid = 580,
  /// <summary>The chance of a mismatched component lies outside 0 to 1.</summary>
  CatalogComponentMismatchInvalid,
  /// <summary>An include for every theme applies without degeneration; that content belongs in the themes.</summary>
  CatalogDegenerationIncludeTooLow,

  #endregion
}
