using System;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// The overlap test between two entities as drawn (<see cref="DrawnFit"/>), shared by the map editor and the validator;
/// it decides overlap between all entities that take part, wherever their boxes lie. Pure and deterministic.
/// </summary>
/// <remarks>
/// <para>
/// <b>Who takes part:</b> an entity that is not a <see cref="EnEntityKind.Reserve"/> (reservations conflict by slot,
/// <see cref="SlotOccupancy"/>), whose type has <see cref="EnOccupancy.Body"/> or <see cref="EnOccupancy.Surface"/>, and
/// whose fit (its root's, when carried) is feasible.
/// </para>
/// <para>
/// <b>Flat pair:</b> two <see cref="EnOccupancy.Surface"/> entities without a body, both flat along the axis of their
/// mount (drawn extent at most <see cref="MapTolerances.FlatThickness"/>), are tested as rectangles in the plane when they
/// have the same mount on the same plane (the anchor faces' plane), since in 3D they would only touch; else they never
/// overlap. A type with a larger map collision box is flat only when that box is: a mirror that needs room in front of it
/// isn't. Their drawn heights don't count: boundaries of different thickness under them lift them differently. A carpet,
/// a flat picture.
/// </para>
/// <para>
/// <b>Flat under a body:</b> such a flat entity and a body with the same mount on the same plane (the anchor faces'
/// plane) never overlap: a carpet under a table, a flat picture behind a wall cabinet.
/// </para>
/// <para>
/// <b>Map collision box:</b> a type may need more space than it is drawn with (<see cref="LilEntityType.MapCollisionMin"/>), such
/// as room to open a lid. That larger box, shifted as the entity is drawn, stands for its drawn box here and against features;
/// reservations and boundaries go by the drawn box alone. It ends at the hard limits of the entity's own cells
/// (<see cref="DrawnFit.SideLimits.Hard"/>), so it neither reaches through a wall nor further than a cell past its footprint; one
/// cut there is an axis-aligned box.
/// </para>
/// <para>
/// <b>Otherwise</b> their drawn boxes are tested exactly (<see cref="StackingRules.BoxesOverlap(OrientedBox, OrientedBox)"/>),
/// a body on the grid first grown toward every walled side (<see cref="DrawnFit.SideLimits.Walled"/>) whose soft limit
/// (the wall surface, or an opening's frame standing out of it) it comes within
/// <see cref="MapTolerances.WallContactDistance"/> of: up to the bare wall's surface (<see cref="DrawnFit.SideLimits.Surface"/>)
/// and the contact distance into the wall, but not past the wall's plane (what lies beyond it is on the other side), and
/// never to less than it is drawn. So nothing, not even a flat picture, hides behind a wardrobe near a wall. The side of its own
/// mount is not grown toward (what lies there flat is covered by the rule above), so a turned table on the floor keeps
/// its turned box. A grown box is the drawn axis-aligned box (exact at quarter turns, larger at other turns).
/// </para>
/// <para>Touching is allowed within <see cref="MapTolerances.PositionEpsilon"/>, as for stacked items.</para>
/// </remarks>
internal static class DrawnOverlapRules
{
  /// <summary>An entity as the overlap test sees it.</summary>
  /// <param name="Entity">The entity.</param>
  /// <param name="Type">Its entity type.</param>
  /// <param name="Taken">The space it takes from others: its drawn box, or its larger map collision box, moved by its shift.</param>
  /// <param name="Box">The box it is tested with against entities: <see cref="Taken"/>, grown when a body on the grid nears a wall.</param>
  /// <param name="Min">Minimum corner of <see cref="Box"/>'s axis-aligned box, meters.</param>
  /// <param name="Max">Maximum corner of <see cref="Box"/>'s axis-aligned box, meters.</param>
  /// <param name="Flat">The plane it lies flat in (see the remarks of <see cref="DrawnOverlapRules"/>), or null.</param>
  /// <param name="RootCells">The footprint of its root (itself when it isn't carried): the cells its chain uses.</param>
  /// <param name="Cells">Its own footprint.</param>
  /// <param name="DrawnMin">Minimum corner of the axis-aligned box it is drawn in (never grown), meters.</param>
  /// <param name="DrawnMax">Maximum corner of the axis-aligned box it is drawn in (never grown), meters.</param>
  internal sealed record Participant(LilEntity Entity, LilEntityType Type, OrientedBox Taken, OrientedBox Box, Vector3 Min, Vector3 Max,
    (EnDimension Axis, float Level)? Flat, LilBox RootCells, LilBox Cells, Vector3 DrawnMin, Vector3 DrawnMax);

  /// <summary>
  /// An entity as the overlap test sees it, or null when it takes no part (see the remarks of
  /// <see cref="DrawnOverlapRules"/>) or its root's footprint leaves the coordinate limits.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="entity">The entity, in a live space; its footprint can be computed and lies within the limits.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">The entity on the grid at the bottom of its chain: itself when it isn't carried.</param>
  /// <returns>The participant, or null.</returns>
  public static Participant? Of(LilMap map, LilEntity entity, LilEntityType type, LilEntity root)
  {
    if (entity.Kind == EnEntityKind.Reserve || (type.Occupancy & (EnOccupancy.Body | EnOccupancy.Surface)) == 0) return null;
    var rootType = map.EntityTypes[root.Type];
    var rootCells = EntityFootprint.Cells(root, rootType);
    if (!rootCells.Cells().All(CoordinateLimits.IsCellInLimits)) return null;
    var fit = entity.Support == 0 ? DrawnFit.Of(map, entity, type) : DrawnFit.Of(map, root, rootType);
    if (!fit.Feasible) return null;

    var (worldMin, worldMax) = EntityFootprint.WorldBox(entity, type);
    var (min, max) = (worldMin + fit.Shift, worldMax + fit.Shift);
    var drawn = OrientedBox.Of(entity, type);
    var taken = new OrientedBox(drawn.Center + fit.Shift, drawn.Axes, drawn.Half);
    var cells = EntityFootprint.Cells(entity, type);
    var (drawnMin, drawnMax) = (min, max);
    if (MapRules.MapCollisionBoxOf(type) is { IsLarger: true } collision) taken = Widen(map, entity, collision, cells, fit.Shift, ref min, ref max);
    var box = taken;
    if (entity.Support == 0 && (type.Occupancy & EnOccupancy.Body) != 0 && Grow(fit, entity.Mount, drawnMin, drawnMax, ref min, ref max))
      box = OrientedBox.AxisAligned(min, max);
    return new Participant(entity, type, taken, box, min, max, FlatPlane(entity, type, min, max), rootCells, cells, drawnMin, drawnMax);
  }

  /// <summary>
  /// An entity's map collision box where it is drawn, cut at the hard limits around its own cells but never to less than it is drawn.
  /// Sets the corners of its axis-aligned box, which are those of the drawn box before.
  /// </summary>
  private static OrientedBox Widen(LilMap map, LilEntity entity, (Vector3 Min, Vector3 Max, bool IsLarger) collision, LilBox cells, Vector3 shift,
    ref Vector3 min, ref Vector3 max)
  {
    var local = StackingRules.TurnedBounds(collision.Min, collision.Max, entity.Rotation);
    var (wideMin, wideMax) = (local.Min + entity.Position + shift, local.Max + entity.Position + shift);
    var (cutMin, cutMax) = (wideMin, wideMax);
    var faces = map.Spaces[entity.SpaceId - 1].CreateAccessor();
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      var limits = DrawnFit.Limits(map, faces, cells, axis);
      cutMin = DrawnFit.With(cutMin, axis, MathF.Min(DrawnFit.Get(min, axis), MathF.Max(DrawnFit.Get(cutMin, axis), limits.Min.Hard)));
      cutMax = DrawnFit.With(cutMax, axis, MathF.Max(DrawnFit.Get(max, axis), MathF.Min(DrawnFit.Get(cutMax, axis), limits.Max.Hard)));
    }
    (min, max) = (cutMin, cutMax);
    if (cutMin != wideMin || cutMax != wideMax) return OrientedBox.AxisAligned(cutMin, cutMax);
    var box = OrientedBox.OfMapCollision(entity, map.EntityTypes[entity.Type]);
    return new OrientedBox(box.Center + shift, box.Axes, box.Half);
  }

  /// <summary>
  /// Whether two participants in one space overlap (see the remarks of <see cref="DrawnOverlapRules"/>), and where: the
  /// cell holding the center of their axis-aligned boxes' intersection.
  /// </summary>
  /// <param name="first">One participant.</param>
  /// <param name="second">The other, in the same space.</param>
  /// <returns>The overlap cell, or null when they don't overlap.</returns>
  public static LilPoint? Overlap(Participant first, Participant second)
  {
    if (first.Flat is { } flat && second.Flat is not null)
      return OnSameMountPlane(first.Entity, second.Entity) && FlatOverlap(first.Box, second.Box, flat.Axis) ? OverlapCell(first, second) : null;
    if (IsFlatUnderBody(first, second) || IsFlatUnderBody(second, first)) return null;
    return StackingRules.BoxesOverlap(first.Box, second.Box) ? OverlapCell(first, second) : null;
  }

  /// <summary>
  /// The cells to look for a participant's overlaps in: its footprint and the cells its tested box covers
  /// (<see cref="EntityPlacementRules.DrawnCells"/>), grown by one cell, since another entity's drawn box reaches at most
  /// one cell past its own footprint.
  /// </summary>
  /// <param name="participant">The participant.</param>
  /// <returns>The cells.</returns>
  public static LilBox SearchCells(Participant participant)
  {
    var cells = EntityPlacementRules.DrawnCells(participant.Cells, participant.Min, participant.Max);
    return EntityPlacementRules.GrowByOne(cells);
  }

  /// <summary>The cell holding the center of two participants' axis-aligned boxes' intersection.</summary>
  private static LilPoint OverlapCell(Participant first, Participant second)
  {
    var center = (Vector3.Max(first.Min, second.Min) + Vector3.Min(first.Max, second.Max)) / 2;
    return new LilPoint((int)MathF.Floor(center.X), (int)MathF.Floor(center.Y), (int)MathF.Floor(center.Z));
  }

  /// <summary>
  /// Grow a body's drawn box toward every walled side, except its mount's, whose soft limit it comes within the contact
  /// distance of, into the bare wall by that distance but not past its plane; whether it grew. The tested box, perhaps larger
  /// than the drawn one, grows with it.
  /// </summary>
  private static bool Grow(DrawnFit.Fit fit, EnMount mount, Vector3 drawnMin, Vector3 drawnMax, ref Vector3 min, ref Vector3 max)
  {
    var grown = false;
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      if (fit.Along(axis) is not { } limits) continue;
      var onMount = mount != EnMount.None && DrawnFit.MountAxis(mount) == axis;
      var (growMin, growMax) = (!onMount || DrawnFit.IsPositive(mount), !onMount || !DrawnFit.IsPositive(mount));
      if (growMin && limits.Min.Walled && MapRules.IsInWallContact(DrawnFit.Get(drawnMin, axis) - limits.Min.Soft))
      {
        // The hard limit is the wall's plane; a box that clips into the wall may already be drawn deeper.
        var into = MathF.Max(limits.Min.Surface - MapTolerances.WallContactDistance, limits.Min.Hard);
        min = DrawnFit.With(min, axis, MathF.Min(DrawnFit.Get(min, axis), into));
        grown = true;
      }
      if (growMax && limits.Max.Walled && MapRules.IsInWallContact(limits.Max.Soft - DrawnFit.Get(drawnMax, axis)))
      {
        var into = MathF.Min(limits.Max.Surface + MapTolerances.WallContactDistance, limits.Max.Hard);
        max = DrawnFit.With(max, axis, MathF.Max(DrawnFit.Get(max, axis), into));
        grown = true;
      }
    }
    return grown;
  }

  /// <summary>Whether a flat entity lies under a body: the body has the same mount and the same anchor-face plane.</summary>
  private static bool IsFlatUnderBody(Participant flat, Participant body) =>
    flat.Flat is not null && (body.Type.Occupancy & EnOccupancy.Body) != 0 && OnSameMountPlane(flat.Entity, body.Entity);

  /// <summary>Whether two entities, the first one mounted, have the same mount and the same anchor-face plane.</summary>
  private static bool OnSameMountPlane(LilEntity first, LilEntity second)
  {
    if (first.Mount != second.Mount) return false;
    var axis = DrawnFit.MountAxis(first.Mount);
    return FacePlane(first, axis) == FacePlane(second, axis);
  }

  /// <summary>The plane coordinate of an entity's anchor face along its mount's axis.</summary>
  private static int FacePlane(LilEntity entity, EnDimension axis) =>
    DrawnFit.Get(FaceAddressing.FaceOf(entity.Anchor, entity.Mount).Face.Cell, axis);

  #region Flat

  /// <summary>The plane a flat surface entity lies in (its mount's axis and drawn coordinate), or null when it isn't flat.</summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="min">Minimum corner of its (drawn) axis-aligned box, meters.</param>
  /// <param name="max">Maximum corner of its (drawn) axis-aligned box, meters.</param>
  /// <returns>The plane, or null.</returns>
  internal static (EnDimension Axis, float Level)? FlatPlane(LilEntity entity, LilEntityType type, Vector3 min, Vector3 max)
  {
    if ((type.Occupancy & EnOccupancy.Body) != 0 || (type.Occupancy & EnOccupancy.Surface) == 0 || entity.Mount == EnMount.None) return null;
    var axis = DrawnFit.MountAxis(entity.Mount);
    var thickness = DrawnFit.Get(max, axis) - DrawnFit.Get(min, axis);
    return thickness <= MapTolerances.FlatThickness + MapTolerances.PositionEpsilon ? (axis, DrawnFit.Get(min, axis)) : null;
  }

  /// <summary>
  /// Whether two flat boxes on a plane overlap in it: a separating-axis test of their rectangles, each spanned by the
  /// two local axes that lie most in the plane. Overlap of at most the position epsilon counts as touching.
  /// </summary>
  private static bool FlatOverlap(OrientedBox a, OrientedBox b, EnDimension normal)
  {
    var (aCenter, aAxes, aHalves) = InPlane(a, normal);
    var (bCenter, bAxes, bHalves) = InPlane(b, normal);
    var offset = bCenter - aCenter;
    foreach (var axis in new[] { aAxes[0], aAxes[1], bAxes[0], bAxes[1] })
    {
      var length = axis.Length();
      if (length < MapTolerances.RotationEpsilon) continue;
      var unit = axis / length;
      var overlap = Radius(aAxes, aHalves, unit) + Radius(bAxes, bHalves, unit) - MathF.Abs(Vector2.Dot(offset, unit));
      if (overlap <= MapTolerances.PositionEpsilon) return false;
    }
    return true;
  }

  /// <summary>A flat box as a rectangle in the plane: its center, its two in-plane axes and their half extents.</summary>
  private static (Vector2 Center, Vector2[] Axes, float[] Halves) InPlane(OrientedBox box, EnDimension normal)
  {
    // Drop the local axis most along the normal; the other two span the rectangle.
    var halves = new[] { box.Half.X, box.Half.Y, box.Half.Z };
    var dropped = 0;
    for (var index = 1; index < 3; index++)
    {
      if (MathF.Abs(DrawnFit.Get(box.Axes[index], normal)) > MathF.Abs(DrawnFit.Get(box.Axes[dropped], normal))) dropped = index;
    }
    var (first, second) = ((dropped + 1) % 3, (dropped + 2) % 3);
    return (Project(box.Center, normal), [Project(box.Axes[first], normal), Project(box.Axes[second], normal)], [halves[first], halves[second]]);
  }

  /// <summary>Half the length of a rectangle's projection on a unit axis of the plane.</summary>
  private static float Radius(Vector2[] axes, float[] halves, Vector2 unit) =>
    halves[0] * MathF.Abs(Vector2.Dot(axes[0], unit)) + halves[1] * MathF.Abs(Vector2.Dot(axes[1], unit));

  /// <summary>A vector without its component along an axis, as the other two in (X, Y, Z) order.</summary>
  private static Vector2 Project(Vector3 value, EnDimension axis) => axis switch
  {
    EnDimension.X => new Vector2(value.Y, value.Z),
    EnDimension.Y => new Vector2(value.X, value.Z),
    _ => new Vector2(value.X, value.Y),
  };

  #endregion
}
