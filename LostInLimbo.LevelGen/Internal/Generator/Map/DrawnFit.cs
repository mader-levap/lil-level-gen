using System;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Where a thing is drawn: its logical box shifted off the walls and slabs around its footprint, since logical positions
/// lie on the grid planes while boundaries are centered on them. Shared by the map editor, the validator and the
/// realizers, so what is checked is exactly what is drawn. Reads only boundaries and cells, never other entities or
/// features. Deterministic.
/// </summary>
/// <remarks>
/// <para>
/// <b>Limits.</b> Per axis, for each side of the footprint: a side whose layer has a movement-blocking face is
/// <i>walled</i>: its hard limit is the plane (the drawn box may not cross it, so nothing shows on the far side), its
/// soft limit the furthest surface of such a face: the plane moved inward by half its thickness, and by how far the frame
/// of an opening in it stands out (<see cref="HalfDepth"/>). Otherwise, a side with a cell beyond it that can't
/// be used (solid, unowned or outside the coordinate limits) has both limits at the plane. Otherwise the hard limit is
/// one cell further, and the soft limit that plane's wall surface (frames included) if a face there blocks movement, else the hard limit.
/// </para>
/// <para>
/// <b>Fit</b> on a free axis, of the outer box (what is drawn) and the inner box (how far it may clip into walls): an
/// outer box that fits between the soft limits moves the minimal distance into them; one that doesn't is centered
/// between them, then clamped so the outer box stays within the hard limits and the inner box within the soft limits;
/// when no position does both, the fit is infeasible. On a mounted entity's mount axis the shift is fixed, flush on its
/// mount (half the thickest boundary of the mount layer, without frames), and only checked; so an entity reaching over an
/// opening in its own mount whose frame stands out is refused. A ladder isn't: the gap behind it is part of its depth.
/// Comparisons allow <see cref="MapTolerances.PositionEpsilon"/>, so a box exactly at a limit fits.
/// </para>
/// <para>
/// <b>What is fitted:</b> an entity on the grid that has a <see cref="EnOccupancy.Body"/>, or a
/// <see cref="EnOccupancy.Surface"/> and a mount (a picture, a carpet), and is not a <see cref="EnEntityKind.Reserve"/>
/// (<see cref="IsFitted"/>), on every axis; a staircase, across its direction; a wall-mounted ladder, on the horizontal
/// axes its outer box doesn't fill. Any other entity only moves off its mount, a reservation and any other feature not
/// at all. A carried entity is drawn with its root's shift.
/// </para>
/// </remarks>
internal static class DrawnFit
{
  /// <summary>The six cell faces, in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] Directions =
    [EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  #region Types

  /// <summary>The limits of one side of a footprint along an axis (see the remarks of <see cref="DrawnFit"/>).</summary>
  /// <param name="Hard">Coordinate the outer box may not pass, meters.</param>
  /// <param name="Soft">Coordinate the inner box may not pass, and where an outer box that fits stops, meters.</param>
  /// <param name="Surface">As <paramref name="Soft"/>, but the bare wall's surface, without opening frames, meters.</param>
  /// <param name="Face">A face of the side, named by issues: its first movement-blocking face when walled, else its first face.</param>
  /// <param name="Walled">Whether the side's layer has a movement-blocking face.</param>
  internal readonly record struct SideLimits(float Hard, float Soft, float Surface, LilFaceRef Face, bool Walled);

  /// <summary>The limits of both sides of a footprint along one axis.</summary>
  /// <param name="Min">The minimum side.</param>
  /// <param name="Max">The maximum side.</param>
  internal readonly record struct AxisLimits(SideLimits Min, SideLimits Max);

  /// <summary>Where a thing is drawn.</summary>
  /// <param name="Shift">The shift from its logical box to its drawn box, meters.</param>
  /// <param name="Feasible">Whether every axis fits; when not, <see cref="Shift"/> is a fallback (centered, clamped).</param>
  /// <param name="LimitingFace">
  /// The face of the limiting side when infeasible (the first axis that fails, in X, Y, Z order): on a mount axis the
  /// side away from the mount, or the mount's own side where a frame stands out of it; otherwise a walled side, the minimum side first; null when feasible.
  /// </param>
  /// <param name="X">Limits along X; null when the axis was not fitted.</param>
  /// <param name="Y">Limits along Y; null when the axis was not fitted.</param>
  /// <param name="Z">Limits along Z; null when the axis was not fitted.</param>
  internal readonly record struct Fit(Vector3 Shift, bool Feasible, LilFaceRef? LimitingFace, AxisLimits? X, AxisLimits? Y, AxisLimits? Z)
  {
    /// <summary>The limits along an axis; null when the axis was not fitted.</summary>
    /// <param name="axis">The axis.</param>
    /// <returns>Its limits.</returns>
    public AxisLimits? Along(EnDimension axis) => axis switch { EnDimension.X => X, EnDimension.Y => Y, _ => Z };
  }

  /// <summary>Result of fitting one axis.</summary>
  /// <param name="Shift">Shift along the axis, meters.</param>
  /// <param name="Feasible">Whether a position keeps both boxes within their limits.</param>
  internal readonly record struct AxisFit(float Shift, bool Feasible);

  #endregion

  #region Entities

  /// <summary>
  /// Where an entity on the grid is drawn (see the remarks of <see cref="DrawnFit"/>); for a carried entity, pass its root.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="entity">An entity on the grid with a sound footprint, in a live space; need not be in the map yet.</param>
  /// <returns>Its fit.</returns>
  public static Fit Of(LilMap map, LilEntity entity) => Of(map, entity, map.EntityTypes[entity.Type]);

  /// <summary>As <see cref="Of(LilMap, LilEntity)"/>, with its type given.</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="entity">An entity on the grid with a sound footprint, in a live space.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>Its fit.</returns>
  public static Fit Of(LilMap map, LilEntity entity, LilEntityType type)
  {
    var space = map.Spaces[entity.SpaceId - 1];
    var faces = space.CreateAccessor();
    var ((outerMin, outerMax), cells) = EntityFootprint.WorldBoxAndCells(entity, type);
    var mountShift = MountShift(map, faces, entity.Mount, cells);
    if (!IsFitted(entity, type))
      return new Fit(entity.Kind == EnEntityKind.Reserve ? Vector3.Zero : mountShift, true, null, null, null, null);

    var (innerLocalMin, innerLocalMax) = StackingRules.TurnedBounds(type.InnerMin, type.InnerMax, entity.Rotation);
    var (innerMin, innerMax) = (innerLocalMin + entity.Position, innerLocalMax + entity.Position);
    var shift = Vector3.Zero;
    var feasible = true;
    LilFaceRef? limiting = null;
    var limits = new AxisLimits[3];
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      var index = (int)axis;
      limits[index] = Limits(map, faces, cells, axis);
      var (outerLow, outerHigh, innerLow, innerHigh) = (Get(outerMin, axis), Get(outerMax, axis), Get(innerMin, axis), Get(innerMax, axis));
      var onMount = entity.Mount != EnMount.None && MountAxis(entity.Mount) == axis;
      var axisFit = onMount
        ? CheckFixed(Get(mountShift, axis), outerLow, outerHigh, innerLow, innerHigh, limits[index])
        : FitAxis(outerLow, outerHigh, innerLow, innerHigh, limits[index]);
      shift = With(shift, axis, axisFit.Shift);
      if (axisFit.Feasible || !feasible) continue;
      feasible = false;
      // On the mount axis the far side limits, or a frame standing out of the mount.
      limiting = !onMount ? LimitingFace(limits[index])
        : IsPositive(entity.Mount) == ReachesIntoMount(entity.Mount, innerLow + axisFit.Shift, innerHigh + axisFit.Shift, limits[index]) ? limits[index].Max.Face
        : limits[index].Min.Face;
    }
    return new Fit(shift, feasible, limiting, limits[0], limits[1], limits[2]);
  }

  /// <summary>
  /// Whether an entity on the grid is fitted between the boundaries around it (see the remarks of <see cref="DrawnFit"/>).
  /// </summary>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <returns>False for a reservation, for a type that claims nothing, and for a surface without a mount (invalid anyway).</returns>
  public static bool IsFitted(LilEntity entity, LilEntityType type) =>
    entity.Kind != EnEntityKind.Reserve
    && ((type.Occupancy & EnOccupancy.Body) != 0 || ((type.Occupancy & EnOccupancy.Surface) != 0 && entity.Mount != EnMount.None));

  /// <summary>
  /// The world box an entity is drawn with: its logical world box (<see cref="EntityFootprint.WorldBox"/>) moved by its
  /// root's shift.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="entity">The entity.</param>
  /// <param name="type">Its entity type.</param>
  /// <param name="root">The entity on the grid at the bottom of its chain: itself when it isn't carried.</param>
  /// <returns>Minimum and maximum corner, meters.</returns>
  public static (Vector3 Min, Vector3 Max) DrawnBox(LilMap map, LilEntity entity, LilEntityType type, LilEntity root)
  {
    var shift = entity.Support == 0 ? Of(map, entity, type).Shift : Of(map, root).Shift;
    var (min, max) = EntityFootprint.WorldBox(entity, type);
    return (min + shift, max + shift);
  }

  /// <summary>The shift off a mount: half the thickest boundary of the footprint's mount layer, away from it; zero without a mount.</summary>
  private static Vector3 MountShift(LilMap map, SpaceAccessor faces, EnMount mount, LilBox cells)
  {
    if (mount == EnMount.None) return Vector3.Zero;
    var thickest = 0f;
    foreach (var cell in MapRules.MountedLayer(cells, mount).Cells())
    {
      if (!CoordinateLimits.IsCellInLimits(cell)) continue;
      var (face, _) = FaceAddressing.FaceOf(cell, mount);
      thickest = MathF.Max(thickest, map.BoundaryTypes[faces.GetFace(face).BoundaryType].Thickness);
    }
    return -Outward(mount) * (thickest / 2);
  }

  #endregion

  #region Features

  /// <summary>
  /// Where a feature is drawn: a staircase with a cardinal direction and a shape is fitted across its direction, with
  /// its outer and inner box on that axis. A wall-mounted ladder moves off its mount and is fitted along the wall, each
  /// only when its outer box is smaller than its box there (one that fills its box has no size of its own, so it stays).
  /// Any other feature is drawn as its outer box.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">A feature with a box within the limits, in a live space; need not be in the map yet.</param>
  /// <returns>Its fit.</returns>
  public static Fit OfFeature(LilMap map, LilFeature feature)
  {
    var isSizedLadder = feature.Kind == EnFeatureKind.Ladder && feature.Mount.IsWall()
      && !(feature.FillsBox(EnDimension.X) && feature.FillsBox(EnDimension.Y));
    var stairsAxis = FittedAxis(feature);
    if (stairsAxis is null && !isSizedLadder) return new Fit(Vector3.Zero, true, null, null, null, null);

    var faces = map.Spaces[feature.SpaceId - 1].CreateAccessor();
    var corner = ToVector(feature.Box.Min);
    var (outerMin, outerMax) = (corner + feature.OuterMin, corner + feature.OuterMax);
    var (innerMin, innerMax) = (corner + feature.InnerMin, corner + feature.InnerMax);
    var shift = Vector3.Zero;
    LilFaceRef? limiting = null;
    AxisLimits? x = null, y = null;
    for (var axis = EnDimension.X; axis <= EnDimension.Y; axis++)
    {
      if (isSizedLadder ? feature.FillsBox(axis) : axis != stairsAxis) continue;
      var limits = Limits(map, faces, feature.Box, axis);
      var (outerLow, outerHigh, innerLow, innerHigh) = (Get(outerMin, axis), Get(outerMax, axis), Get(innerMin, axis), Get(innerMax, axis));
      var onMount = isSizedLadder && MountAxis(feature.Mount) == axis;
      var axisFit = onMount
        ? CheckFixed(Get(MountShift(map, faces, feature.Mount, feature.Box), axis), outerLow, outerHigh, innerLow, innerHigh, WithoutFrames(limits, feature.Mount))
        : FitAxis(outerLow, outerHigh, innerLow, innerHigh, limits);
      shift = With(shift, axis, axisFit.Shift);
      if (axis == EnDimension.X) x = limits;
      else y = limits;
      // On the mount axis only the far side can limit.
      if (!axisFit.Feasible) limiting ??= !onMount ? LimitingFace(limits) : IsPositive(feature.Mount) ? limits.Min.Face : limits.Max.Face;
    }
    return new Fit(shift, limiting is null, limiting, x, y, null);
  }

  /// <summary>The shift of a feature's drawn piece off its mount: half the thickest boundary of its mounted side; zero without a mount.</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">A feature with a box within the limits, in a live space.</param>
  /// <returns>The shift, meters.</returns>
  public static Vector3 MountShift(LilMap map, LilFeature feature) =>
    MountShift(map, map.Spaces[feature.SpaceId - 1].CreateAccessor(), feature.Mount, feature.Box);

  /// <summary>The world box a feature is drawn with: its outer box moved by its shift (<see cref="OfFeature"/>).</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="feature">A feature with a box within the limits, in a live space.</param>
  /// <returns>Minimum and maximum corner, meters.</returns>
  public static (Vector3 Min, Vector3 Max) DrawnBox(LilMap map, LilFeature feature) => DrawnBox(feature, OfFeature(map, feature));

  /// <summary>As <see cref="DrawnBox(LilMap, LilFeature)"/>, with the feature's fit given.</summary>
  /// <param name="feature">The feature.</param>
  /// <param name="fit">Its fit (<see cref="OfFeature"/>).</param>
  /// <returns>Minimum and maximum corner, meters.</returns>
  public static (Vector3 Min, Vector3 Max) DrawnBox(LilFeature feature, Fit fit)
  {
    var corner = ToVector(feature.Box.Min) + fit.Shift;
    return (corner + feature.OuterMin, corner + feature.OuterMax);
  }

  /// <summary>
  /// The width of one flight of a staircase that shows between the walls beside it: its drawn width less what lies
  /// within the walls' thickness, halved for a <see cref="EnFeatureShape.UTurn"/> and a
  /// <see cref="EnFeatureShape.Spiral"/> (two flights side by side).
  /// </summary>
  /// <param name="feature">The feature.</param>
  /// <param name="fit">Its fit (<see cref="OfFeature"/>).</param>
  /// <returns>The width in meters, or null when the feature isn't a fitted staircase.</returns>
  public static float? VisibleFlightWidth(LilFeature feature, Fit fit)
  {
    if (FittedAxis(feature) is not { } axis || fit.Along(axis) is not { } limits) return null;
    var (min, max) = DrawnBox(feature, fit);
    var width = MathF.Min(Get(max, axis), limits.Max.Soft) - MathF.Max(Get(min, axis), limits.Min.Soft);
    return feature.Shape == EnFeatureShape.Straight ? width : width / 2;
  }

  /// <summary>The axis a staircase is fitted along: across its direction; null for anything else.</summary>
  /// <param name="feature">The feature.</param>
  /// <returns>The axis, or null.</returns>
  public static EnDimension? FittedAxis(LilFeature feature)
  {
    if (feature.Kind != EnFeatureKind.Stairs || feature.Shape == EnFeatureShape.None || feature.Direction is not { } direction || !direction.IsCardinal())
      return null;
    var (dx, _) = direction.GetOffset();
    return dx != 0 ? EnDimension.Y : EnDimension.X;
  }

  #endregion

  #region Limits and fit

  /// <summary>The limits of both sides of a box of cells along an axis (see the remarks of <see cref="DrawnFit"/>).</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="faces">Accessor of the space.</param>
  /// <param name="cells">The footprint (or a feature's box), all cells within the coordinate limits.</param>
  /// <param name="axis">The axis.</param>
  /// <returns>The limits.</returns>
  internal static AxisLimits Limits(LilMap map, SpaceAccessor faces, LilBox cells, EnDimension axis)
  {
    var (minSide, maxSide) = Sides(axis);
    return new AxisLimits(Side(map, faces, cells, minSide), Side(map, faces, cells, maxSide));
  }

  /// <summary>
  /// Cells owning everything a fit reads around a box of cells: a change outside them can't move what is drawn. On each
  /// axis one cell toward minus, and two toward plus: each side reads the cell beyond it and the face on that cell's
  /// far side, and a face belongs to the cell on its plus side. Holds the box itself.
  /// </summary>
  /// <param name="cells">The footprint (or a feature's box).</param>
  /// <returns>The box of cells; may reach past the coordinate limits.</returns>
  public static LilBox DependencyCells(LilBox cells) =>
    new(new LilPoint(cells.Min.X - 1, cells.Min.Y - 1, cells.Min.Z - 1), new LilPoint(cells.Size.X + 3, cells.Size.Y + 3, cells.Size.Z + 3));

  /// <summary>
  /// How far a face's boundary reaches from its plane on each side, meters: half its thickness, plus how far the frame of
  /// an opening in it stands out (<see cref="LilOpening.FrameProtrusion"/>). An unknown or removed opening and an invalid
  /// protrusion count as no frame, so a broken map can be judged.
  /// </summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="face">The face.</param>
  /// <returns>The half depth.</returns>
  public static float HalfDepth(LilMap map, LilFace face)
  {
    var half = map.BoundaryTypes[face.BoundaryType].Thickness / 2;
    if (face.Opening <= 0 || face.Opening > map.Openings.Count) return half;
    var opening = map.Openings[face.Opening - 1];
    return !opening.Removed && MapRules.IsValidFrameProtrusion(opening.FrameProtrusion) ? half + opening.FrameProtrusion : half;
  }

  /// <summary>The limits of one side of a box of cells.</summary>
  private static SideLimits Side(LilMap map, SpaceAccessor faces, LilBox cells, EnMount side)
  {
    var axis = MountAxis(side);
    var sign = IsPositive(side) ? 1 : -1;
    float plane = sign > 0 ? Get(cells.Max, axis) : Get(cells.Min, axis);
    var layer = MapRules.MountedLayer(cells, side);

    // Walled: a movement-blocking face on the side's own plane.
    var (thickest, deepest, walledFace, firstFace) = (0f, 0f, (LilFaceRef?)null, (LilFaceRef?)null);
    var unusable = false;
    foreach (var cell in layer.Cells())
    {
      var (face, _) = FaceAddressing.FaceOf(cell, side);
      firstFace ??= face;
      var value = faces.GetFace(face);
      var boundary = map.BoundaryTypes[value.BoundaryType];
      if ((boundary.Flags & EnBoundaryFlags.BlocksMovement) != 0)
      {
        walledFace ??= face;
        thickest = MathF.Max(thickest, boundary.Thickness);
        deepest = MathF.Max(deepest, HalfDepth(map, value));
      }
      var beyond = cell.Move(axis, sign);
      unusable |= !CoordinateLimits.IsCellInLimits(beyond) || faces.GetCell(beyond).Fill == EnCellFill.Solid || faces.GetOwner(beyond) == 0;
    }
    if (walledFace is { } wall) return new SideLimits(plane, plane - sign * deepest, plane - sign * thickest / 2, wall, true);
    if (unusable) return new SideLimits(plane, plane, plane, firstFace!.Value, false);

    // Free: one cell further, less the wall surface there.
    var (farThickest, farDeepest) = (0f, 0f);
    foreach (var cell in layer.Cells())
    {
      var beyond = cell.Move(axis, sign);
      var (face, _) = FaceAddressing.FaceOf(beyond, side);
      var value = faces.GetFace(face);
      var boundary = map.BoundaryTypes[value.BoundaryType];
      if ((boundary.Flags & EnBoundaryFlags.BlocksMovement) == 0) continue;
      farThickest = MathF.Max(farThickest, boundary.Thickness);
      farDeepest = MathF.Max(farDeepest, HalfDepth(map, value));
    }
    var hard = plane + sign;
    return new SideLimits(hard, hard - sign * farDeepest, hard - sign * farThickest / 2, firstFace!.Value, false);
  }

  /// <summary>
  /// Fit one free axis (see the remarks of <see cref="DrawnFit"/>): the minimal shift into the soft limits when the
  /// outer box fits between them; else centered, then clamped; infeasible when no position keeps the outer box within the
  /// hard limits and the inner box within the soft limits (the shift is then the centered one, clamped to the hard limits).
  /// </summary>
  /// <param name="outerMin">Outer box minimum along the axis, meters.</param>
  /// <param name="outerMax">Outer box maximum.</param>
  /// <param name="innerMin">Inner box minimum.</param>
  /// <param name="innerMax">Inner box maximum.</param>
  /// <param name="limits">The axis's limits.</param>
  /// <returns>The shift and whether it is feasible.</returns>
  internal static AxisFit FitAxis(float outerMin, float outerMax, float innerMin, float innerMax, AxisLimits limits)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var (softMin, softMax) = (limits.Min.Soft, limits.Max.Soft);
    if (outerMax - outerMin <= softMax - softMin + epsilon)
    {
      var shift = outerMin < softMin ? softMin - outerMin : outerMax > softMax ? softMax - outerMax : 0f;
      return new AxisFit(shift, true);
    }

    var centered = (softMin + softMax) / 2 - (outerMin + outerMax) / 2;
    var low = MathF.Max(limits.Min.Hard - outerMin, softMin - innerMin);
    var high = MathF.Min(limits.Max.Hard - outerMax, softMax - innerMax);
    if (low <= high + epsilon) return new AxisFit(Math.Clamp(centered, MathF.Min(low, high), high), true);

    // Infeasible: centered, clamped to the hard limits when they allow it.
    var hardLow = limits.Min.Hard - outerMin;
    var hardHigh = limits.Max.Hard - outerMax;
    return new AxisFit(hardLow <= hardHigh ? Math.Clamp(centered, hardLow, hardHigh) : centered, false);
  }

  /// <summary>Check a fixed shift (a mount axis): the outer box within the hard limits, the inner box within the soft limits.</summary>
  internal static AxisFit CheckFixed(float shift, float outerMin, float outerMax, float innerMin, float innerMax, AxisLimits limits)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var feasible = outerMin + shift >= limits.Min.Hard - epsilon && outerMax + shift <= limits.Max.Hard + epsilon
      && innerMin + shift >= limits.Min.Soft - epsilon && innerMax + shift <= limits.Max.Soft + epsilon;
    return new AxisFit(shift, feasible);
  }

  /// <summary>The limits of a mount's axis with the mount's own side at its bare surface, whatever frames stand out of it.</summary>
  private static AxisLimits WithoutFrames(AxisLimits limits, EnMount mount) => IsPositive(mount)
    ? limits with { Max = limits.Max with { Soft = limits.Max.Surface } }
    : limits with { Min = limits.Min with { Soft = limits.Min.Surface } };

  /// <summary>Whether a box as drawn reaches past its mount's surface, into a frame standing out of it.</summary>
  private static bool ReachesIntoMount(EnMount mount, float low, float high, AxisLimits limits) => IsPositive(mount)
    ? high > limits.Max.Soft + MapTolerances.PositionEpsilon
    : low < limits.Min.Soft - MapTolerances.PositionEpsilon;

  /// <summary>The face an infeasible axis names: a walled side's face, the minimum side first.</summary>
  private static LilFaceRef LimitingFace(AxisLimits limits) =>
    limits.Min.Walled || !limits.Max.Walled ? limits.Min.Face : limits.Max.Face;

  #endregion

  #region Axes

  /// <summary>Unit outward normal of a cell face.</summary>
  /// <param name="direction">A cell face (not <see cref="EnMount.None"/>).</param>
  /// <returns>The normal.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="direction"/> names no face.</exception>
  public static Vector3 Outward(EnMount direction) => direction switch
  {
    EnMount.Floor => -Vector3.UnitZ,
    EnMount.Ceiling => Vector3.UnitZ,
    EnMount.XMinus => -Vector3.UnitX,
    EnMount.XPlus => Vector3.UnitX,
    EnMount.YMinus => -Vector3.UnitY,
    EnMount.YPlus => Vector3.UnitY,
    _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, "Not a cell face."),
  };

  /// <summary>The axis of a cell face's normal.</summary>
  /// <param name="face">A cell face (not <see cref="EnMount.None"/>).</param>
  /// <returns>The axis.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="face"/> names no face.</exception>
  public static EnDimension MountAxis(EnMount face) => face switch
  {
    EnMount.Floor or EnMount.Ceiling => EnDimension.Z,
    EnMount.XMinus or EnMount.XPlus => EnDimension.X,
    EnMount.YMinus or EnMount.YPlus => EnDimension.Y,
    _ => throw new ArgumentOutOfRangeException(nameof(face), face, "Not a cell face."),
  };

  /// <summary>Whether a cell face's outward normal points toward plus.</summary>
  /// <param name="face">A cell face.</param>
  /// <returns>True for ceiling, X plus and Y plus.</returns>
  public static bool IsPositive(EnMount face) => face is EnMount.Ceiling or EnMount.XPlus or EnMount.YPlus;

  /// <summary>The two cell faces across an axis: minimum side, then maximum side.</summary>
  private static (EnMount Min, EnMount Max) Sides(EnDimension axis) => axis switch
  {
    EnDimension.X => (EnMount.XMinus, EnMount.XPlus),
    EnDimension.Y => (EnMount.YMinus, EnMount.YPlus),
    _ => (EnMount.Floor, EnMount.Ceiling),
  };

  /// <summary>Component of a vector along an axis.</summary>
  /// <param name="value">The vector.</param>
  /// <param name="axis">The axis.</param>
  /// <returns>The component.</returns>
  public static float Get(Vector3 value, EnDimension axis) => axis switch { EnDimension.X => value.X, EnDimension.Y => value.Y, _ => value.Z };

  /// <summary>Component of a point along an axis.</summary>
  /// <param name="value">The point.</param>
  /// <param name="axis">The axis.</param>
  /// <returns>The component.</returns>
  public static int Get(LilPoint value, EnDimension axis) => axis switch { EnDimension.X => value.X, EnDimension.Y => value.Y, _ => value.Z };

  /// <summary>A vector with one component replaced.</summary>
  /// <param name="value">The vector.</param>
  /// <param name="axis">The axis of the component.</param>
  /// <param name="component">Its new value.</param>
  /// <returns>The changed vector.</returns>
  public static Vector3 With(Vector3 value, EnDimension axis, float component) => axis switch
  {
    EnDimension.X => value with { X = component },
    EnDimension.Y => value with { Y = component },
    _ => value with { Z = component },
  };

  /// <summary>A grid point as a vector.</summary>
  /// <param name="point">The point.</param>
  /// <returns>The vector, meters.</returns>
  public static Vector3 ToVector(LilPoint point) => new(point.X, point.Y, point.Z);

  #endregion
}
