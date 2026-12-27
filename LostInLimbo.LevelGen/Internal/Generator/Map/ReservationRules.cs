using System;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// The test of a reservation (<see cref="EnEntityKind.Reserve"/>) against a drawn box,
/// shared by the map editor, the validator and <c>PathKeeper</c>. Pure and deterministic.
/// </summary>
/// <remarks>
/// <para>
/// A reservation keeps its box clear. Inside a drawn thing's own cells (an entity's footprint, a feature's box) the slot
/// rule decides (<see cref="SlotOccupancy"/>); this test looks only at its <b>spill cells</b>, the drawn cells outside
/// them (<see cref="EntityPlacementRules.DrawnCells"/>). In each spill cell the reservation's footprint covers, the drawn
/// axis-aligned box clipped to the cell may not overlap the reservation's box by more than
/// <see cref="MapTolerances.PositionEpsilon"/> on every axis. Reservations are never shifted, so their box is their
/// logical box, and an inset box tolerates spills up to its inset.
/// </para>
/// <para>
/// An exact reservation (<see cref="EnOccupancy.Exact"/>) keeps only its box, so an entity's body is tested against it in the entity's own
/// cells too, and the slot rule doesn't apply. What claims only a surface, such as a rug before a door, is free of it in its own cells.
/// </para>
/// <para>
/// A flat reservation (<see cref="EnOccupancy.Surface"/> only, flat along its mount's axis: a bare wall) has no volume:
/// the clipped box hits it when it overlaps its rectangle in its plane by more than the position epsilon and comes
/// within <see cref="MapTolerances.WallContactDistance"/> of its plane, as for an opening.
/// </para>
/// </remarks>
internal static class ReservationRules
{
  /// <summary>A box kept clear, as the spill test sees it.</summary>
  /// <param name="Cells">The cells it keeps (a reservation's footprint).</param>
  /// <param name="Min">Minimum corner of its world box, meters.</param>
  /// <param name="Max">Maximum corner of its world box, meters.</param>
  /// <param name="Flat">The plane it lies flat in, or null for a volume.</param>
  /// <param name="IsExact">Whether it keeps only its box clear, also in a body's own cells.</param>
  internal readonly record struct Keep(LilBox Cells, Vector3 Min, Vector3 Max, (EnDimension Axis, float Level)? Flat, bool IsExact = false);

  /// <summary>
  /// A reservation as a kept box, or null when the entity isn't a reservation, its type claims nothing, or its footprint
  /// leaves the coordinate limits.
  /// </summary>
  /// <param name="entity">The entity; its footprint can be computed.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>The kept box, or null.</returns>
  public static Keep? Of(LilEntity entity, LilEntityType type)
  {
    if (entity.Kind != EnEntityKind.Reserve || (type.Occupancy & (EnOccupancy.Body | EnOccupancy.Surface)) == 0) return null;
    var cells = EntityFootprint.Cells(entity, type);
    if (!cells.Cells().All(CoordinateLimits.IsCellInLimits)) return null;
    var (min, max) = EntityFootprint.WorldBox(entity, type);
    return new Keep(cells, min, max, DrawnOverlapRules.FlatPlane(entity, type, min, max), (type.Occupancy & EnOccupancy.Exact) != 0);
  }

  /// <summary>A volume kept clear that belongs to no entity (a probe, e.g. a path box not added yet).</summary>
  /// <param name="cells">Its cells.</param>
  /// <param name="min">Minimum corner of its world box, meters.</param>
  /// <param name="max">Maximum corner of its world box, meters.</param>
  /// <returns>The kept box.</returns>
  public static Keep Of(LilBox cells, Vector3 min, Vector3 max) => new(cells, min, max, null);

  /// <summary>The cells to look for drawn things spilling into a kept box: its cells grown by one cell (a spill reaches at most one cell).</summary>
  /// <param name="keep">The kept box.</param>
  /// <returns>The cells.</returns>
  public static LilBox SearchCells(Keep keep) => EntityPlacementRules.GrowByOne(keep.Cells);

  /// <summary>
  /// The first spill cell, in (Z, Y, X) order, where a drawn box hits a kept box (see the remarks of
  /// <see cref="ReservationRules"/>), or null.
  /// </summary>
  /// <param name="keep">The kept box.</param>
  /// <param name="ownCells">The drawn thing's own cells: an entity's footprint, a feature's box.</param>
  /// <param name="drawnMin">Minimum corner of its drawn axis-aligned box, meters.</param>
  /// <param name="drawnMax">Maximum corner of its drawn axis-aligned box, meters.</param>
  /// <returns>The cell, or null.</returns>
  public static LilPoint? SpillHit(Keep keep, LilBox ownCells, Vector3 drawnMin, Vector3 drawnMax) =>
    FindHit(keep, ownCells, drawnMin, drawnMax, withOwn: false);

  /// <summary>
  /// The first cell, in (Z, Y, X) order, where an entity's drawn box hits a kept box: a spill cell, or for a body and an exact
  /// reservation any cell; null when none.
  /// </summary>
  /// <param name="keep">The kept box.</param>
  /// <param name="entity">The entity.</param>
  /// <returns>The cell, or null.</returns>
  public static LilPoint? Hit(Keep keep, DrawnOverlapRules.Participant entity) => FindHit(keep, entity.Cells, entity.DrawnMin, entity.DrawnMax,
    withOwn: keep.IsExact && (entity.Type.Occupancy & EnOccupancy.Body) != 0);

  /// <summary>The first cell where a drawn box hits a kept box, its own cells included or not; null when none.</summary>
  private static LilPoint? FindHit(Keep keep, LilBox ownCells, Vector3 drawnMin, Vector3 drawnMax, bool withOwn)
  {
    var drawnCells = EntityPlacementRules.DrawnCells(ownCells, drawnMin, drawnMax);
    if (!drawnCells.Intersects(keep.Cells)) return null;
    foreach (var cell in keep.Cells.Cells())
    {
      if (!drawnCells.Contains(cell) || (!withOwn && ownCells.Contains(cell))) continue;
      var corner = new Vector3(cell.X, cell.Y, cell.Z);
      var (clipMin, clipMax) = (Vector3.Max(drawnMin, corner), Vector3.Min(drawnMax, corner + Vector3.One));
      if (Hits(keep, clipMin, clipMax)) return cell;
    }
    return null;
  }

  /// <summary>Whether a box (already clipped to one cell) hits a kept box.</summary>
  private static bool Hits(Keep keep, Vector3 min, Vector3 max)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var overlap = Vector3.Min(max, keep.Max) - Vector3.Max(min, keep.Min);
    if (keep.Flat is not { } flat) return overlap.X > epsilon && overlap.Y > epsilon && overlap.Z > epsilon;

    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
      if (axis != flat.Axis && DrawnFit.Get(overlap, axis) <= epsilon) return false;
    var gap = MathF.Max(flat.Level - DrawnFit.Get(max, flat.Axis), DrawnFit.Get(min, flat.Axis) - flat.Level);
    return MapRules.IsInWallContact(gap);
  }
}
