using System.Collections.Generic;
using System.Linq;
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
/// footprint fits the space, crosses no movement-blocking face and claims no face cut by an opening.
/// Overlap between entities is not checked here (it needs the slot holders).
/// </summary>
internal static class EntityPlacementRules
{
  /// <summary>
  /// Report the placement problems of an entity: at most one issue per code, the first problem found, in
  /// the order footprint (<see cref="EnIssueCode.MapEntityFootprintInvalid"/>), crossing
  /// (<see cref="EnIssueCode.MapEntityCrossesBoundary"/>), opening (<see cref="EnIssueCode.MapEntityBlocksOpening"/>).
  /// </summary>
  /// <remarks>
  /// Footprint: a <see cref="EnOccupancy.Surface"/> entity without a mount, then the anchor not covered, then
  /// the first cell in (Z, Y, X) order outside the coordinate limits, solid or unowned (feature cells are
  /// fine). Crossing: the first face strictly inside the footprint (axis X, Y, Z, then plane, then cell in
  /// (Z, Y, X) order) whose boundary type has <see cref="EnBoundaryFlags.BlocksMovement"/>, whatever opening
  /// cuts it. Opening: the first claimed face slot whose face has an opening. With a footprint cell outside
  /// the limits, crossing and opening are not checked. Deterministic.
  /// </remarks>
  /// <param name="map">The map; its references must be sound (boundary type indices in range).</param>
  /// <param name="space">The entity's live space.</param>
  /// <param name="entity">The entity; <see cref="EntityFootprint.CanCompute"/> must hold.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="name">How messages name the entity, e.g. "Entity 3".</param>
  /// <param name="issues">Collector the errors go to.</param>
  /// <param name="entitySubjects">Subjects put first in every issue (the entity, when it has an id).</param>
  public static void CheckPlacement(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, string name,
    IssueCollector issues, params LilIssueSubject[] entitySubjects)
  {
    var cells = EntityFootprint.Cells(entity, type);
    var allInLimits = cells.Cells().All(CoordinateLimits.IsCellInLimits);
    CheckFootprint(space, entity, type, cells, name, issues, entitySubjects);
    if (!allInLimits) return;
    CheckCrossing(map, space, cells, name, issues, entitySubjects);
    CheckOpenings(space, EntityFootprint.Slots(entity, type), name, issues, entitySubjects);
  }

  /// <summary>
  /// Find the entities already holding slots an entity claims, each with the first shared cell (in slot order).
  /// </summary>
  /// <param name="slots">The entity's claimed slots, as <see cref="EntityFootprint.Slots"/> lists them.</param>
  /// <param name="holders">Slot → id of the entity holding it.</param>
  /// <returns>Holder id → first shared cell, in ascending holder id order; empty when nothing is shared.</returns>
  public static SortedDictionary<int, LilPoint> FindOverlaps(IReadOnlyList<LilSlotRef> slots, IReadOnlyDictionary<LilSlotRef, int> holders)
  {
    var firstShared = new SortedDictionary<int, LilPoint>();
    foreach (var slot in slots)
      if (holders.TryGetValue(slot, out var holder) && !firstShared.ContainsKey(holder))
        firstShared.Add(holder, slot.Cell);
    return firstShared;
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
    if (!cells.Contains(entity.Anchor))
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

  /// <summary>First movement-blocking face strictly inside the footprint.</summary>
  private static void CheckCrossing(LilMap map, LilSpace space, LilBox cells, string name, IssueCollector issues,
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
        return;
      }
    }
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
