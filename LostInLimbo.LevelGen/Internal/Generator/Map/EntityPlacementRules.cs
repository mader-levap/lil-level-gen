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

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Entity-versus-geometry rules of entity collision, shared by the map editor and the validator: the
/// footprint fits the space, crosses no movement-blocking face, is not drawn into one, and claims no face cut by an
/// opening.
/// Overlap between entities is not checked here (it needs the slot holders: <see cref="SlotOccupancy"/>).
/// </summary>
internal static class EntityPlacementRules
{
  /// <summary>
  /// Report the placement problems of an entity: at most one issue per code, the first problem found, in
  /// the order footprint (<see cref="EnIssueCode.MapEntityFootprintInvalid"/>), crossing
  /// (<see cref="EnIssueCode.MapEntityCrossesBoundary"/>), boundary volume (<see cref="EnIssueCode.MapEntityHitsBoundary"/>,
  /// only without a crossing), opening (<see cref="EnIssueCode.MapEntityBlocksOpening"/>).
  /// </summary>
  /// <remarks>
  /// Footprint: a <see cref="EnOccupancy.Surface"/> entity without a mount, then the anchor not covered (not for a
  /// carried entity, whose anchor is a footprint cell of its support), then
  /// the first cell in (Z, Y, X) order outside the coordinate limits, solid or unowned (feature cells are
  /// fine). Crossing: the first face strictly inside the footprint (axis X, Y, Z, then plane, then cell in
  /// (Z, Y, X) order) whose boundary type has <see cref="EnBoundaryFlags.BlocksMovement"/>, whatever opening
  /// cuts it. Boundary volume, for a <see cref="EnOccupancy.Body"/> entity that is not a <see cref="EnEntityKind.Reserve"/>:
  /// the first movement-blocking face of the footprint grown by one cell (axis X, Y, Z, then plane, then cell in
  /// (Z, Y, X) order; faces whose cell lies outside the limits skipped) whose volume (its unit rectangle, half its
  /// thickness on each side of the plane; openings don't remove volume) overlaps the drawn box
  /// (<see cref="EntityDrawOffset.DrawnBox"/>) by more than <see cref="MapTolerances.PositionEpsilon"/> on every axis.
  /// Opening: the first claimed face slot whose face has an opening. With a footprint cell outside the limits,
  /// crossing, boundary volume and opening are not checked. Deterministic.
  /// </remarks>
  /// <param name="map">The map; its references must be sound (boundary type indices in range).</param>
  /// <param name="space">The entity's live space.</param>
  /// <param name="entity">The entity; <see cref="EntityFootprint.CanCompute"/> must hold.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">The entity on the grid at the bottom of its chain, whose offset it is drawn with: itself when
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
    var allInLimits = cells.Cells().All(CoordinateLimits.IsCellInLimits);
    CheckFootprint(space, entity, type, cells, name, issues, entitySubjects);
    if (!allInLimits) return;
    if (!CheckCrossing(map, space, cells, name, issues, entitySubjects))
      CheckBoundaryVolume(map, space, entity, type, root, cells, name, issues, entitySubjects);
    CheckOpenings(space, slots, name, issues, entitySubjects);
  }

  /// <summary>Surface without mount, anchor not covered, first bad cell: one issue, first problem.</summary>
  private static void CheckFootprint(LilSpace space, LilEntity entity, LilEntityType type, LilBox cells, string name,
    IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    if ((type.Occupancy & EnOccupancy.Surface) != 0 && entity.Mount == EnMount.None)
    {
      issues.Error(EnIssueCode.MapEntityFootprintInvalid, $"{name} claims a surface but has no mount.", entitySubjects);
      return;
    }
    // A carried entity's anchor is a footprint cell of its support instead (a stacking rule): an item on a surface
    // lying on a grid plane, such as the top of a 1 m dresser, covers only the cell above.
    if (entity.Support == 0 && !cells.Contains(entity.Anchor))
    {
      issues.Error(EnIssueCode.MapEntityFootprintInvalid,
        $"{name} footprint {Describe(cells)} does not cover its anchor cell {Format(entity.Anchor)}; check its rotation.",
        With(entitySubjects, LilIssueSubject.Cell(entity.SpaceId, entity.Anchor)));
      return;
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
      return;
    }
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

  /// <summary>First movement-blocking boundary volume the drawn box of a body reaches into (see <see cref="CheckPlacement"/>).</summary>
  private static void CheckBoundaryVolume(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, LilEntity root,
    LilBox cells, string name, IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    if ((type.Occupancy & EnOccupancy.Body) == 0 || entity.Kind == EnEntityKind.Reserve) return;
    var (drawnMin, drawnMax) = EntityDrawOffset.DrawnBox(map, entity, type, root);
    // An offset is at most half a boundary, so faces of the footprint grown by one cell are all it can reach.
    var grown = new LilBox(new LilPoint(cells.Min.X - 1, cells.Min.Y - 1, cells.Min.Z - 1),
      new LilPoint(cells.Size.X + 2, cells.Size.Y + 2, cells.Size.Z + 2));
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      // Faces on every plane of the grown box along the axis, the far one included.
      foreach (var cell in new LilBox(grown.Min, grown.Size.Move(axis, 1)).Cells())
      {
        if (!CoordinateLimits.IsCellInLimits(cell)) continue;
        var face = new LilFaceRef(cell, axis);
        var boundary = map.BoundaryTypes[space.GetFace(face).BoundaryType];
        if ((boundary.Flags & EnBoundaryFlags.BlocksMovement) == 0) continue;
        var (volumeMin, volumeMax) = Volume(cell, axis, boundary.Thickness);
        var depth = Depth(drawnMin, drawnMax, volumeMin, volumeMax);
        if (depth <= MapTolerances.PositionEpsilon) continue;
        issues.Error(EnIssueCode.MapEntityHitsBoundary,
          $"{name} would be drawn {depth:0.###} m into the movement-blocking face {Describe(face)} (thickness {boundary.Thickness:0.###} m).",
          With(entitySubjects, LilIssueSubject.Face(space.Id, face)));
        return;
      }
    }
  }

  /// <summary>Volume of a boundary: the face's unit rectangle, half the thickness on each side of its plane.</summary>
  private static (Vector3 Min, Vector3 Max) Volume(LilPoint cell, EnDimension axis, float thickness)
  {
    var min = new Vector3(cell.X, cell.Y, cell.Z);
    var max = min + Vector3.One;
    var half = thickness / 2;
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

  /// <summary>First claimed face slot cut by an opening.</summary>
  private static void CheckOpenings(LilSpace space, IReadOnlyList<LilSlotRef> slots, string name, IssueCollector issues,
    LilIssueSubject[] entitySubjects)
  {
    foreach (var slot in slots)
    {
      if (slot.Slot == EnMount.None) continue;
      var (face, _) = FaceAddressing.FaceOf(slot.Cell, slot.Slot);
      var opening = space.GetFace(face).Opening;
      if (opening == 0) continue;
      issues.Error(EnIssueCode.MapEntityBlocksOpening, $"{name} covers opening {opening} at face {Describe(face)}.",
        With(entitySubjects, LilIssueSubject.Opening(opening), LilIssueSubject.Face(space.Id, face)));
      return;
    }
  }

  /// <summary>The entity subjects followed by more.</summary>
  private static LilIssueSubject[] With(LilIssueSubject[] entitySubjects, params LilIssueSubject[] more) =>
    entitySubjects.Concat(more).ToArray();
}
