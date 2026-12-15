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
/// footprint fits the space, crosses no movement-blocking face, is not drawn into one, claims no face cut by an
/// opening, and a mounted entity rests on enough of its mount.
/// Overlap between entities is not checked here (it needs the slot holders: <see cref="SlotOccupancy"/>).
/// </summary>
internal static class EntityPlacementRules
{
  /// <summary>
  /// Report the placement problems of an entity: at most one issue per code, the first problem found, in
  /// the order footprint (<see cref="EnIssueCode.MapEntityFootprintInvalid"/>), crossing
  /// (<see cref="EnIssueCode.MapEntityCrossesBoundary"/>), boundary volume (<see cref="EnIssueCode.MapEntityHitsBoundary"/>,
  /// only without a crossing), opening (<see cref="EnIssueCode.MapEntityBlocksOpening"/>), mount contact
  /// (<see cref="EnIssueCode.MapEntityMountContactLow"/>, only without a footprint or opening problem).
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
  /// Opening: the first claimed face slot whose face has an opening. Mount contact, for an entity on the grid with a
  /// mount whose anchor face has support (<see cref="MapRules.HasSupport"/>; otherwise
  /// <see cref="EnIssueCode.MapEntityMountUnsupported"/> is the cause): the face of its box turned most toward the mount,
  /// projected onto the mount plane, must lie at least <see cref="StackingRules.MinContactFraction"/> over the faces of
  /// the footprint's layer next to the mount that have support and no opening; its subject is the first other face of
  /// that layer (in (Z, Y, X) order) the projection overlaps. With a footprint cell outside the limits, crossing,
  /// boundary volume, opening and contact are not checked. Deterministic.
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
    var footprintFits = CheckFootprint(space, entity, type, cells, name, issues, entitySubjects);
    if (!allInLimits) return;
    if (!CheckCrossing(map, space, cells, name, issues, entitySubjects))
      CheckBoundaryVolume(map, space, entity, type, root, cells, name, issues, entitySubjects);
    var blocksOpening = CheckOpenings(space, slots, name, issues, entitySubjects);
    if (footprintFits && !blocksOpening) CheckMountContact(map, space, entity, type, cells, name, issues, entitySubjects);
  }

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

  /// <summary>First movement-blocking boundary volume the drawn box of a body reaches into (see <see cref="CheckPlacement"/>).</summary>
  private static void CheckBoundaryVolume(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, LilEntity root,
    LilBox cells, string name, IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    if (FindBoundaryHit(map, space, entity, type, root, cells) is not { } hit) return;
    issues.Error(EnIssueCode.MapEntityHitsBoundary,
      $"{name} would be drawn {hit.Depth:0.###} m into the movement-blocking face {Describe(hit.Face)} (thickness {hit.Thickness:0.###} m).",
      With(entitySubjects, LilIssueSubject.Face(space.Id, hit.Face)));
  }

  /// <summary>
  /// The first movement-blocking boundary volume the drawn box of a body (not a <see cref="EnEntityKind.Reserve"/>)
  /// reaches into by more than <see cref="MapTolerances.PositionEpsilon"/>, in the order of <see cref="CheckPlacement"/>;
  /// null when none, or when the entity has no body. Crossings are not considered.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="space">The entity's live space.</param>
  /// <param name="entity">The entity; its footprint can be computed.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">Its root (itself when it isn't carried).</param>
  /// <param name="cells">Its footprint, all cells within the coordinate limits.</param>
  /// <returns>
  /// The face, its boundary's thickness, the depth (the smallest overlap over the axes, metres) and the overlap along
  /// the face's own axis (how far the box must move off it), or null.
  /// </returns>
  internal static (LilFaceRef Face, float Thickness, float Depth, float AxisDepth)? FindBoundaryHit(LilMap map, LilSpace space, LilEntity entity,
    LilEntityType type, LilEntity root, LilBox cells)
  {
    if ((type.Occupancy & EnOccupancy.Body) == 0 || entity.Kind == EnEntityKind.Reserve) return null;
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
        var overlap = Vector3.Min(drawnMax, volumeMax) - Vector3.Max(drawnMin, volumeMin);
        var axisDepth = axis switch { EnDimension.X => overlap.X, EnDimension.Y => overlap.Y, _ => overlap.Z };
        return (face, boundary.Thickness, depth, axisDepth);
      }
    }
    return null;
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

  /// <summary>First claimed face slot cut by an opening; whether one was reported.</summary>
  private static bool CheckOpenings(LilSpace space, IReadOnlyList<LilSlotRef> slots, string name, IssueCollector issues,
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
      return true;
    }
    return false;
  }

  /// <summary>Whether a mounted entity on the grid rests on enough of its mount (see <see cref="CheckPlacement"/>).</summary>
  private static void CheckMountContact(LilMap map, LilSpace space, LilEntity entity, LilEntityType type, LilBox cells, string name,
    IssueCollector issues, LilIssueSubject[] entitySubjects)
  {
    if (entity.Support != 0 || entity.Mount == EnMount.None || !MapRules.HasSupport(map, space, entity.Anchor, entity.Mount)) return;
    var axis = FaceAddressing.FaceOf(entity.Anchor, entity.Mount).Face.Axis;
    var contact = ContactFace(entity, type, EntityDrawOffset.Outward(entity.Mount), axis);
    var supported = new List<(Vector2 Min, Vector2 Max)>();
    var unsupported = new List<(LilFaceRef Face, Vector2 Min, Vector2 Max)>();
    foreach (var cell in MapRules.MountedLayer(cells, entity.Mount).Cells())
    {
      var (face, _) = FaceAddressing.FaceOf(cell, entity.Mount);
      var (min, max) = (Project(new Vector3(cell.X, cell.Y, cell.Z), axis), Project(new Vector3(cell.X + 1, cell.Y + 1, cell.Z + 1), axis));
      if (MapRules.HasSupport(map, space, cell, entity.Mount) && space.GetFace(face).Opening == 0) supported.Add((min, max));
      else unsupported.Add((face, min, max));
    }
    var fraction = StackingRules.ContactFraction(contact, supported);
    if (StackingRules.IsEnoughContact(fraction)) return;
    var first = unsupported.FirstOrDefault(entry => StackingRules.ContactFraction(contact, entry.Min, entry.Max) > 0f);
    var faceSubjects = unsupported.Count == 0 ? [] : new[] { LilIssueSubject.Face(space.Id, (first == default ? unsupported[0] : first).Face) };
    issues.Error(EnIssueCode.MapEntityMountContactLow,
      $"{name} rests on {fraction:P0} of its face toward mount {entity.Mount}; at least {StackingRules.MinContactFraction:P0} must lie on supported faces without an opening.",
      With(entitySubjects, faceSubjects));
  }

  /// <summary>
  /// The face of an entity's box whose turned outward normal points most along a direction (toward its mount), as its
  /// 4 corners projected onto the plane across an axis, in order around the face.
  /// </summary>
  private static Vector2[] ContactFace(LilEntity entity, LilEntityType type, Vector3 toward, EnDimension axis)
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
      var world = Vector3.Transform(new Vector3(coordinates[0], coordinates[1], coordinates[2]), entity.Rotation) + entity.Position;
      corners[index] = Project(world, axis);
    }
    return corners;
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
