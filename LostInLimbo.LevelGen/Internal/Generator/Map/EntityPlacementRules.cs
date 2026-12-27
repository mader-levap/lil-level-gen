using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Validation;
using static LostInLimbo.LevelGen.Internal.Generator.Map.MapText;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Entity-versus-geometry rules of entity collision, shared by the map editor and the validator: the footprint fits
/// the space, crosses no movement-blocking face, its drawn box (<see cref="DrawnFit"/>) fits between the boundaries
/// and the cells it spills into, covers no opening, and a mounted entity rests on enough of its mount.
/// Overlap between entities is not checked here (<see cref="DrawnOverlapRules"/>, <see cref="SlotOccupancy"/>).
/// </summary>
internal static class EntityPlacementRules
{
  /// <summary>The six cell faces, in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] Directions =
    [EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>
  /// Report the placement problems of an entity: at most one issue per code, the first problem found, in the order
  /// footprint (<see cref="EnIssueCode.MapEntityFootprintInvalid"/>), crossing
  /// (<see cref="EnIssueCode.MapEntityCrossesBoundary"/>), fit and final check (<see cref="EnIssueCode.MapEntityHitsBoundary"/>,
  /// only without a crossing), spill cells (<see cref="EnIssueCode.MapEntityFootprintInvalid"/>, only without a footprint
  /// problem and with a feasible fit), opening (<see cref="EnIssueCode.MapEntityBlocksOpening"/>), mount contact
  /// (<see cref="EnIssueCode.MapEntityMountContactLow"/>, only without a footprint, spill or opening problem and with a
  /// feasible fit).
  /// </summary>
  /// <remarks>
  /// <para>
  /// Footprint: a <see cref="EnOccupancy.Surface"/> entity without a mount, then the anchor not covered (not for a
  /// carried entity, whose anchor is a footprint cell of its support), then the first cell in (Z, Y, X) order outside
  /// the coordinate limits, solid or unowned (feature cells are fine). Crossing: the first face strictly inside the
  /// footprint (axis X, Y, Z, then plane, then cell in (Z, Y, X) order) whose boundary type has
  /// <see cref="EnBoundaryFlags.BlocksMovement"/>, whatever opening cuts it.
  /// </para>
  /// <para>
  /// The drawn box is the logical world box moved by the shift of <see cref="DrawnFit"/> (for a carried entity, its
  /// root's); its drawn cells are the footprint and the cells the drawn box covers by more than
  /// <see cref="MapTolerances.PositionEpsilon"/> (the spill cells: those outside the footprint). Fit and final check,
  /// for a fitted entity (<see cref="DrawnFit.IsFitted"/>) and a carried <see cref="EnOccupancy.Body"/>: an entity on
  /// the grid whose fit is infeasible is reported at the face of the limiting side
  /// (<see cref="DrawnFit.Fit.LimitingFace"/>); otherwise the first movement-blocking face of the drawn cells grown by
  /// one cell (axis X, Y, Z, then plane, then cell in (Z, Y, X) order; faces whose cell lies outside the limits skipped)
  /// whose plane the drawn box crosses, or whose volume (its unit rectangle with half its thickness on each side of the
  /// plane, and <see cref="DrawnFit.HalfDepth"/> where an opening's frame stands out of it, <see cref="OpeningOutline"/>;
  /// openings don't remove volume) the drawn inner box overlaps, by more than <see
  /// cref="MapTolerances.PositionEpsilon"/> on every axis. Spill cells: the first in
  /// (Z, Y, X) order outside the limits, solid or unowned. Opening: the first claimed face slot whose face has an
  /// opening it covers a part of, then (with a feasible fit) the first
  /// face of a drawn cell (cell in (Z, Y, X) order, then faces in
  /// <see cref="EnMount"/> order) with an opening whose surface (the wall's, or that of the frame or of the dressing on the
  /// entity's side, whichever stands out most) the drawn box comes within <see cref="MapTolerances.WallContactDistance"/> of,
  /// over the part of the face the opening takes. In the footprint this counts only for a
  /// <see cref="EnOccupancy.Body"/> that is no reservation, on the footprint's outer faces, and under what
  /// stands on a floor only where something stands out of it: it may reach over the edge of a hole. Mount contact, for an entity on the grid
  /// with a mount whose anchor face has support (<see cref="MapRules.HasSupport"/>; otherwise
  /// <see cref="EnIssueCode.MapEntityMountUnsupported"/> is the cause): the face of its drawn box turned most toward the
  /// mount, projected onto the mount plane, must lie at least <see cref="StackingRules.MinContactFraction"/> over the
  /// faces of the drawn cells' layer next to the mount that have support, less what openings take of them; its subject is the
  /// first face of that layer (in (Z, Y, X) order) where the projection overlaps something else.
  /// </para>
  /// <para>
  /// With a footprint cell outside the limits, nothing after the footprint is checked; with a root footprint cell
  /// outside them, nothing drawn is. Deterministic.
  /// </para>
  /// </remarks>
  /// <param name="map">The map; its references must be sound (boundary type indices in range).</param>
  /// <param name="space">The entity's live space.</param>
  /// <param name="entity">The entity; <see cref="EntityFootprint.CanCompute"/> must hold.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">The entity on the grid at the bottom of its chain, whose shift it is drawn with: itself when
  /// it isn't carried.</param>
  /// <param name="slots">Its claimed slots, as <see cref="EntityFootprint.Slots(LilEntity, LilEntityType)"/> or, for a
  /// carried entity, the overload with its root lists them.</param>
  /// <param name="name">How messages name the entity, e.g. "Entity 3".</param>
  /// <param name="issues">Collector the errors go to.</param>
  /// <param name="entitySubjects">Subjects put first in every issue (the entity, when it has an id).</param>
  public static void CheckPlacement(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, LilEntity root,
    IReadOnlyList<LilSlotRef> slots, string name, IssueCollector issues, params LilIssueSubject[] entitySubjects)
  {
    var cells = EntityFootprint.Cells(entity, type);
    var footprintFits = CheckFootprint(space, entity, type, cells, name, issues, entitySubjects);
    if (!cells.Cells().All(CoordinateLimits.IsCellInLimits)) return;
    var crosses = CheckCrossing(map, space, cells, name, issues, entitySubjects);
    if (entity.Support != 0 && !EntityFootprint.Cells(root, map.EntityTypes[root.Type]).Cells().All(CoordinateLimits.IsCellInLimits))
    {
      CheckOpenings(map, space, slots, drawn: null, name, issues, entitySubjects);
      return;
    }

    var fit = entity.Support == 0 ? DrawnFit.Of(map, entity, type) : DrawnFit.Of(map, root);
    var drawn = Drawn.Of(entity, type, cells, fit.Shift);
    if (!crosses) CheckBoundary(map, space, entity, type, cells, fit, drawn, name, issues, entitySubjects);
    // An infeasible fit's position is only a fallback: its spill is not judged.
    if (footprintFits && fit.Feasible) footprintFits = CheckSpillCells(space, entity, cells, drawn, name, issues, entitySubjects);
    var blocksOpening = CheckOpenings(map, space, slots, drawn, name, issues, entitySubjects)
      || (footprintFits && fit.Feasible && CheckDrawnOpenings(map, space, entity, type, cells, drawn, name, issues, entitySubjects));
    if (footprintFits && !blocksOpening && fit.Feasible) CheckMountContact(map, space, entity, type, drawn, name, issues, entitySubjects);
  }

  /// <summary>An entity's drawn box and drawn cells.</summary>
  /// <param name="Shift">The shift from the logical box, meters.</param>
  /// <param name="Min">Minimum corner of the drawn (outer) box, meters.</param>
  /// <param name="Max">Maximum corner of the drawn (outer) box, meters.</param>
  /// <param name="InnerMin">Minimum corner of the drawn inner box's axis-aligned box, meters.</param>
  /// <param name="InnerMax">Maximum corner of the drawn inner box's axis-aligned box, meters.</param>
  /// <param name="Cells">The drawn cells: the smallest box holding the footprint and the cells the drawn box covers.</param>
  private readonly record struct Drawn(Vector3 Shift, Vector3 Min, Vector3 Max, Vector3 InnerMin, Vector3 InnerMax, LilBox Cells)
  {
    /// <summary>The drawn box of an entity with a known shift.</summary>
    public static Drawn Of(LilEntity entity, LilEntityType type, LilBox footprint, Vector3 shift)
    {
      var (min, max) = EntityFootprint.WorldBox(entity, type);
      var (innerMin, innerMax) = StackingRules.TurnedBounds(type.InnerMin, type.InnerMax, entity.Rotation);
      var (drawnMin, drawnMax) = (min + shift, max + shift);
      return new Drawn(shift, drawnMin, drawnMax, innerMin + entity.Position + shift, innerMax + entity.Position + shift,
        DrawnCells(footprint, drawnMin, drawnMax));
    }
  }

  /// <summary>
  /// The smallest box of cells holding a footprint and every cell a box covers by more than
  /// <see cref="MapTolerances.PositionEpsilon"/> on each axis.
  /// </summary>
  /// <param name="footprint">The footprint.</param>
  /// <param name="min">Minimum corner of the box, meters.</param>
  /// <param name="max">Maximum corner of the box, meters.</param>
  /// <returns>The cells.</returns>
  internal static LilBox DrawnCells(LilBox footprint, Vector3 min, Vector3 max)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var low = new LilPoint((int)MathF.Floor(min.X + epsilon), (int)MathF.Floor(min.Y + epsilon), (int)MathF.Floor(min.Z + epsilon));
    var high = new LilPoint((int)MathF.Ceiling(max.X - epsilon), (int)MathF.Ceiling(max.Y - epsilon), (int)MathF.Ceiling(max.Z - epsilon));
    var first = new LilPoint(Math.Min(low.X, footprint.Min.X), Math.Min(low.Y, footprint.Min.Y), Math.Min(low.Z, footprint.Min.Z));
    var end = new LilPoint(Math.Max(high.X, footprint.Max.X), Math.Max(high.Y, footprint.Max.Y), Math.Max(high.Z, footprint.Max.Z));
    return new LilBox(first, new LilPoint(end.X - first.X, end.Y - first.Y, end.Z - first.Z));
  }

  /// <summary>A box of cells grown by one cell on every side.</summary>
  /// <param name="cells">The cells.</param>
  /// <returns>The grown box; may reach past the coordinate limits.</returns>
  internal static LilBox GrowByOne(LilBox cells) =>
    new(new LilPoint(cells.Min.X - 1, cells.Min.Y - 1, cells.Min.Z - 1), new LilPoint(cells.Size.X + 2, cells.Size.Y + 2, cells.Size.Z + 2));

  /// <summary>Surface without mount, anchor not covered, first bad cell: one issue, first problem; whether none was found.</summary>
  private static bool CheckFootprint(LilSpace space, LilEntity entity, LilEntityType type, LilBox cells, string name,
    IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    if ((type.Occupancy & EnOccupancy.Surface) != 0 && entity.Mount == EnMount.None)
    {
      issues.Error(EnIssueCode.MapEntityFootprintInvalid, $"{name} claims a surface but has no mount.", entitySubjects);
      return false;
    }
    // A carried entity's anchor is a footprint cell of its support instead (a stacking rule): an item on a surface
    // lying on a grid plane, such as the top of a 1 m dresser, covers only the cell above.
    if (entity.Support == 0 && !cells.Contains(entity.Anchor))
    {
      issues.Error(EnIssueCode.MapEntityFootprintInvalid,
        $"{name} footprint {Describe(cells)} does not cover its anchor cell {Format(entity.Anchor)}; check its rotation.",
        With(entitySubjects, LilIssueSubject.Cell(entity.SpaceId, entity.Anchor)));
      return false;
    }
    foreach (var cell in cells.Cells())
    {
      var problem = !CoordinateLimits.IsCellInLimits(cell) ? "lies outside the coordinate limits"
        : space.GetCell(cell).Fill == EnCellFill.Solid ? "is solid"
        : space.GetOwner(cell) == 0 ? "is not owned"
        : null;
      if (problem is null) continue;
      issues.Error(EnIssueCode.MapEntityFootprintInvalid, $"{name} footprint cell {Format(cell)} {problem}.",
        With(entitySubjects, LilIssueSubject.Cell(entity.SpaceId, cell)));
      return false;
    }
    return true;
  }

  /// <summary>First movement-blocking face strictly inside the footprint; whether one was reported.</summary>
  private static bool CheckCrossing(LilMap map, LilSpace space, LilBox cells, string name, IssueCollector issues,
    LilIssueSubject[] entitySubjects)
  {
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      // Faces on the planes after the first layer along the axis: each lies between two footprint cells.
      var inner = new LilBox(cells.Min.Move(axis, 1), cells.Size.Move(axis, -1));
      foreach (var cell in inner.Cells())
      {
        var face = new LilFaceRef(cell, axis);
        var boundary = space.GetFace(face).BoundaryType;
        if ((map.BoundaryTypes[boundary].Flags & EnBoundaryFlags.BlocksMovement) == 0) continue;
        issues.Error(EnIssueCode.MapEntityCrossesBoundary, $"{name} crosses the movement-blocking face {Describe(face)}.",
          With(entitySubjects, LilIssueSubject.Face(space.Id, face)));
        return true;
      }
    }
    return false;
  }

  /// <summary>Fit and final check of a fitted or carried entity's drawn box (see <see cref="CheckPlacement"/>).</summary>
  private static void CheckBoundary(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, LilBox footprint,
    DrawnFit.Fit fit, Drawn drawn, string name, IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    var isChecked = entity.Support == 0
      ? DrawnFit.IsFitted(entity, type)
      : (type.Occupancy & EnOccupancy.Body) != 0 && entity.Kind != EnEntityKind.Reserve;
    if (!isChecked) return;
    if (!fit.Feasible)
    {
      // A carried entity is drawn with its root's shift: the root reports a fit that fails.
      if (entity.Support != 0 || fit.LimitingFace is not { } limiting) return;
      issues.Error(EnIssueCode.MapEntityHitsBoundary,
        $"{name} doesn't fit at face {Describe(limiting)}: no position keeps it off the far side of the boundaries and its inner box out of them.",
        With(entitySubjects, LilIssueSubject.Face(space.Id, limiting)));
      return;
    }
    // A feasible fit is clear of every boundary on its footprint's sides, and no other reaches into the footprint, so
    // only a spill can still hit one.
    if (entity.Support == 0 && drawn.Cells == footprint) return;
    if (FindDrawnHit(map, space, drawn) is not { } hit) return;
    var message = hit.Crosses
      ? $"{name} would be drawn across the movement-blocking face {Describe(hit.Face)}."
      : Invariant($"{name} would be drawn {hit.Depth:0.###} m into the movement-blocking face {Describe(hit.Face)}, or a frame standing out of it ") +
        Invariant($"(thickness {hit.Thickness:0.###} m) beyond its inner box.");
    issues.Error(EnIssueCode.MapEntityHitsBoundary, message, With(entitySubjects, LilIssueSubject.Face(space.Id, hit.Face)));
  }

  /// <summary>
  /// The first movement-blocking face of the drawn cells grown by one cell whose plane the drawn box crosses or whose
  /// volume the drawn inner box reaches into, in the order of <see cref="CheckPlacement"/>; null when none.
  /// </summary>
  private static (LilFaceRef Face, float Thickness, bool Crosses, float Depth)? FindDrawnHit(LilMap map, LilSpace space, Drawn drawn)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var faces = space.CreateAccessor();
    var grown = GrowByOne(drawn.Cells);
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      // Faces on every plane of the grown box along the axis, the far one included.
      foreach (var cell in new LilBox(grown.Min, grown.Size.Move(axis, 1)).Cells())
      {
        if (!CoordinateLimits.IsCellInLimits(cell)) continue;
        var face = new LilFaceRef(cell, axis);
        var value = faces.GetFace(face);
        var boundary = map.BoundaryTypes[value.BoundaryType];
        if ((boundary.Flags & EnBoundaryFlags.BlocksMovement) == 0) continue;

        // Across the plane: the box reaches both sides of it, over the face's unit rectangle.
        var plane = DrawnFit.Get(cell, axis);
        var (faceMin, faceMax) = Volume(cell, axis, 0f);
        var spans = DrawnFit.Get(drawn.Min, axis) < plane - epsilon && DrawnFit.Get(drawn.Max, axis) > plane + epsilon;
        if (spans && InPlaneOverlap(drawn.Min, drawn.Max, faceMin, faceMax, axis) > epsilon)
          return (face, boundary.Thickness, true, 0f);

        // The wall over the whole face, and an opening's frame where it stands.
        var (volumeMin, volumeMax) = Volume(cell, axis, boundary.Thickness / 2);
        var depth = Depth(drawn.InnerMin, drawn.InnerMax, volumeMin, volumeMax);
        if (value.Opening != 0 && OpeningOutline.InFace(map, face, value.Opening, side: null) is { } frame)
        {
          var (frameMin, frameMax) = OpeningOutline.Box(face, frame, DrawnFit.HalfDepth(map, value));
          depth = MathF.Max(depth, Depth(drawn.InnerMin, drawn.InnerMax, frameMin, frameMax));
        }
        if (depth > epsilon) return (face, boundary.Thickness, false, depth);
      }
    }
    return null;
  }

  /// <summary>Spill cells outside the limits, solid or unowned: one issue, first problem; whether none was found.</summary>
  private static bool CheckSpillCells(LilSpace space, LilEntity entity, LilBox footprint, Drawn drawn, string name,
    IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    foreach (var cell in drawn.Cells.Cells())
    {
      if (footprint.Contains(cell)) continue;
      var problem = !CoordinateLimits.IsCellInLimits(cell) ? "lies outside the coordinate limits"
        : space.GetCell(cell).Fill == EnCellFill.Solid ? "is solid"
        : space.GetOwner(cell) == 0 ? "is not owned"
        : null;
      if (problem is null) continue;
      issues.Error(EnIssueCode.MapEntityFootprintInvalid, $"{name} is drawn into cell {Format(cell)}, which {problem}.",
        With(entitySubjects, LilIssueSubject.Cell(entity.SpaceId, cell)));
      return false;
    }
    return true;
  }

  /// <summary>
  /// First claimed face slot with an opening the entity covers a part of; whether one was reported. When it isn't known where it is
  /// drawn, any opening in the face counts.
  /// </summary>
  private static bool CheckOpenings(LilMap map, LilSpace space, IReadOnlyList<LilSlotRef> slots, Drawn? drawn, string name, IssueCollector issues,
    LilIssueSubject[] entitySubjects)
  {
    foreach (var slot in slots)
    {
      if (slot.Slot == EnMount.None) continue;
      var (face, side) = FaceAddressing.FaceOf(slot.Cell, slot.Slot);
      var opening = space.GetFace(face).Opening;
      if (opening == 0 || (drawn is { } box && !IsOver(map, face, opening, side, box))) continue;
      ReportOpening(space, opening, face, name, issues, entitySubjects);
      return true;
    }
    return false;
  }

  /// <summary>Whether a drawn box lies over the part of a face an opening takes, whatever its distance from the wall.</summary>
  private static bool IsOver(LilMap map, LilFaceRef face, int opening, EnFaceSide side, Drawn drawn)
  {
    if (OpeningOutline.InFace(map, face, opening, side) is not { } taken) return false;
    var (min, max) = OpeningOutline.Box(face, taken, 0f);
    return InPlaneOverlap(drawn.Min, drawn.Max, min, max, face.Axis) > MapTolerances.PositionEpsilon;
  }

  /// <summary>
  /// How far an opening reaches from its wall's plane on one side, meters: as far as the wall and its frame
  /// (<see cref="DrawnFit.HalfDepth"/>), or as the dressing on that side when it stands out more. An unknown or removed opening
  /// and an invalid depth count as no dressing, so a broken map can be judged.
  /// </summary>
  private static float OpeningDepth(LilMap map, LilFace face, EnFaceSide side)
  {
    var depth = DrawnFit.HalfDepth(map, face);
    if (face.Opening <= 0 || face.Opening > map.Openings.Count) return depth;
    var opening = map.Openings[face.Opening - 1];
    var (dressing, dressingDepth) = side == opening.Front
      ? (opening.DressingFront, opening.DressingFrontDepth)
      : (opening.DressingBack, opening.DressingBackDepth);
    if (opening.Removed || dressing == 0 || !MapRules.IsValidDressingDepth(dressingDepth, hasDressing: true)) return depth;
    return MathF.Max(depth, map.BoundaryTypes[face.BoundaryType].Thickness / 2 + dressingDepth);
  }

  /// <summary>
  /// First face of a drawn cell with an opening that the drawn box covers a part of (<see cref="OpeningOutline"/>), within
  /// <see cref="MapTolerances.WallContactDistance"/> of its surface (frame and dressing included); whether one was
  /// reported. In the footprint only a body's outer
  /// faces count (<see cref="IsOuter"/>), and what it stands on only where something stands out of the floor. Drawn cells are known to
  /// be in limits.
  /// </summary>
  private static bool CheckDrawnOpenings(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, LilBox footprint,
    Drawn drawn, string name, IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    // A reservation keeps the space before an opening clear, and what is flat covers only what it hangs on.
    var isBody = (type.Occupancy & EnOccupancy.Body) != 0 && entity.Kind != EnEntityKind.Reserve;
    foreach (var cell in drawn.Cells.Cells())
    {
      var isOwn = footprint.Contains(cell);
      if (isOwn && !isBody) continue;
      foreach (var direction in Directions)
      {
        if (isOwn && !IsOuter(footprint, cell, direction)) continue;
        var (face, side) = FaceAddressing.FaceOf(cell, direction);
        var state = space.GetFace(face);
        if (state.Opening == 0) continue;
        if (OpeningOutline.InFace(map, face, state.Opening, side) is not { } taken) continue;
        var depth = OpeningDepth(map, state, side);
        var standsOver = isOwn && direction == EnMount.Floor && entity.Mount == EnMount.Floor;
        if (standsOver && depth <= map.BoundaryTypes[state.BoundaryType].Thickness / 2) continue; // its contact decides
        var (volumeMin, volumeMax) = OpeningOutline.Box(face, taken, depth);
        if (InPlaneOverlap(drawn.Min, drawn.Max, volumeMin, volumeMax, face.Axis) <= MapTolerances.PositionEpsilon) continue;
        var gap = MathF.Max(DrawnFit.Get(volumeMin, face.Axis) - DrawnFit.Get(drawn.Max, face.Axis),
          DrawnFit.Get(drawn.Min, face.Axis) - DrawnFit.Get(volumeMax, face.Axis));
        if (!MapRules.IsInWallContact(gap)) continue;
        ReportOpening(space, state.Opening, face, name, issues, entitySubjects);
        return true;
      }
    }
    return false;
  }

  /// <summary>Whether a face of a footprint cell is an outer face of the footprint; a wall inside it is a crossing.</summary>
  private static bool IsOuter(LilBox footprint, LilPoint cell, EnMount direction) =>
    !footprint.Contains(cell.Move(DrawnFit.MountAxis(direction), DrawnFit.IsPositive(direction) ? 1 : -1));

  /// <summary>Report <see cref="EnIssueCode.MapEntityBlocksOpening"/>.</summary>
  private static void ReportOpening(LilSpace space, int opening, LilFaceRef face, string name, IssueCollector issues,
    LilIssueSubject[] entitySubjects) =>
    issues.Error(EnIssueCode.MapEntityBlocksOpening, Invariant($"{name} covers opening {opening} at face {Describe(face)}."),
      With(entitySubjects, LilIssueSubject.Opening(opening), LilIssueSubject.Face(space.Id, face)));

  /// <summary>Report a mounted entity on the grid that rests on too little of its mount, as drawn (see <see cref="CheckPlacement"/>).</summary>
  private static void CheckMountContact(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, Drawn drawn, string name,
    IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    if (entity.Support != 0 || entity.Mount == EnMount.None || !MapRules.HasSupport(map, space, entity.Anchor, entity.Mount)) return;
    var axis = FaceAddressing.FaceOf(entity.Anchor, entity.Mount).Face.Axis;
    var contact = ContactFace(entity, type, DrawnFit.Outward(entity.Mount), axis, drawn.Shift);
    var supported = new List<(Vector2 Min, Vector2 Max)>();
    var taken = new List<(Vector2 Min, Vector2 Max)>();
    var unsupported = new List<(LilFaceRef Face, Vector2 Min, Vector2 Max)>();
    foreach (var cell in MapRules.MountedLayer(drawn.Cells, entity.Mount).Cells())
    {
      var (face, side) = FaceAddressing.FaceOf(cell, entity.Mount);
      var (min, max) = (Project(new Vector3(cell.X, cell.Y, cell.Z), axis), Project(new Vector3(cell.X + 1, cell.Y + 1, cell.Z + 1), axis));
      if (!MapRules.HasSupport(map, space, cell, entity.Mount))
      {
        unsupported.Add((face, min, max));
        continue;
      }
      supported.Add((min, max));
      var opening = space.GetFace(face).Opening;
      if (opening == 0 || OpeningOutline.InFace(map, face, opening, side) is not { } part) continue;
      var (takenMin, takenMax) = OpeningOutline.Box(face, part, 0f);
      taken.Add((Project(takenMin, axis), Project(takenMax, axis)));
      unsupported.Add((face, Project(takenMin, axis), Project(takenMax, axis)));
    }
    var fraction = StackingRules.ContactFraction(contact, supported) - StackingRules.ContactFraction(contact, taken);
    if (StackingRules.IsEnoughContact(fraction)) return;
    var first = unsupported.FirstOrDefault(entry => StackingRules.ContactFraction(contact, entry.Min, entry.Max) > 0f);
    var faceSubjects = unsupported.Count == 0 ? [] : new[] { LilIssueSubject.Face(space.Id, (first == default ? unsupported[0] : first).Face) };
    issues.Error(EnIssueCode.MapEntityMountContactLow,
      Invariant($"{name} rests on {fraction:P0} of its face toward mount {entity.Mount}; at least {StackingRules.MinContactFraction:P0} must lie on supported ") +
        "faces, outside their openings.",
      With(entitySubjects, faceSubjects));
  }

  /// <summary>
  /// The face of an entity's box whose turned outward normal points most along a direction (toward its mount), moved by
  /// a shift, as its 4 corners projected onto the plane across an axis, in order around the face.
  /// </summary>
  private static Vector2[] ContactFace(LilEntity entity, LilEntityType type, Vector3 toward, EnDimension axis, Vector3 shift)
  {
    var (bestNormal, bestDot) = (Vector3.Zero, float.NegativeInfinity);
    foreach (var normal in LocalNormals)
    {
      var dot = Vector3.Dot(Vector3.Transform(normal, entity.Rotation), toward);
      if (dot > bestDot) (bestNormal, bestDot) = (normal, dot);
    }

    // The face's plane on its local axis, then its rectangle walked around on the other two.
    var (min, max) = (type.BoxMin, type.BoxMax);
    var local = bestNormal.X != 0 ? 0 : bestNormal.Y != 0 ? 1 : 2;
    var level = Component(bestNormal, local) < 0 ? Component(min, local) : Component(max, local);
    var (first, second) = ((local + 1) % 3, (local + 2) % 3);
    var walk = new[] { (false, false), (true, false), (true, true), (false, true) };
    var corners = new Vector2[4];
    for (var index = 0; index < 4; index++)
    {
      var (atFirstMax, atSecondMax) = walk[index];
      var coordinates = new float[3];
      coordinates[local] = level;
      coordinates[first] = atFirstMax ? Component(max, first) : Component(min, first);
      coordinates[second] = atSecondMax ? Component(max, second) : Component(min, second);
      var world = Vector3.Transform(new Vector3(coordinates[0], coordinates[1], coordinates[2]), entity.Rotation) + entity.Position + shift;
      corners[index] = Project(world, axis);
    }
    return corners;
  }

  /// <summary>Volume of a boundary: the face's unit rectangle, half its depth on each side of its plane.</summary>
  private static (Vector3 Min, Vector3 Max) Volume(LilPoint cell, EnDimension axis, float half)
  {
    var min = new Vector3(cell.X, cell.Y, cell.Z);
    var max = min + Vector3.One;
    return axis switch
    {
      EnDimension.X => (min with { X = cell.X - half }, max with { X = cell.X + half }),
      EnDimension.Y => (min with { Y = cell.Y - half }, max with { Y = cell.Y + half }),
      _ => (min with { Z = cell.Z - half }, max with { Z = cell.Z + half }),
    };
  }

  /// <summary>How far two boxes overlap: the smallest overlap over the axes; ≤ 0 when apart or touching.</summary>
  private static float Depth(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax)
  {
    var overlap = Vector3.Min(aMax, bMax) - Vector3.Max(aMin, bMin);
    return MathF.Min(overlap.X, MathF.Min(overlap.Y, overlap.Z));
  }

  /// <summary>How far two boxes overlap on the two axes other than one: the smaller overlap; ≤ 0 when apart or touching.</summary>
  private static float InPlaneOverlap(Vector3 aMin, Vector3 aMax, Vector3 bMin, Vector3 bMax, EnDimension axis)
  {
    var overlap = Vector3.Min(aMax, bMax) - Vector3.Max(aMin, bMin);
    return axis switch
    {
      EnDimension.X => MathF.Min(overlap.Y, overlap.Z),
      EnDimension.Y => MathF.Min(overlap.X, overlap.Z),
      _ => MathF.Min(overlap.X, overlap.Y),
    };
  }

  /// <summary>The outward normals of a box's six faces in its local frame.</summary>
  private static readonly Vector3[] LocalNormals =
    [-Vector3.UnitZ, Vector3.UnitZ, -Vector3.UnitX, Vector3.UnitX, -Vector3.UnitY, Vector3.UnitY];

  /// <summary>A vector without its component along an axis, as the other two in (X, Y, Z) order.</summary>
  private static Vector2 Project(Vector3 value, EnDimension axis) => axis switch
  {
    EnDimension.X => new Vector2(value.Y, value.Z),
    EnDimension.Y => new Vector2(value.X, value.Z),
    _ => new Vector2(value.X, value.Y),
  };

  /// <summary>Component of a vector by axis index (0 = X, 1 = Y, 2 = Z).</summary>
  private static float Component(Vector3 value, int axis) => axis switch { 0 => value.X, 1 => value.Y, _ => value.Z };

  /// <summary>The entity subjects followed by more.</summary>
  private static LilIssueSubject[] With(LilIssueSubject[] entitySubjects, params LilIssueSubject[] more) =>
    entitySubjects.Concat(more).ToArray();
}
