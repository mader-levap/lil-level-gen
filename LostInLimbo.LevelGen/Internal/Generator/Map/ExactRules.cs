using System;
using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// The exact test between two entities on the grid whose types both have <see cref="EnOccupancy.Exact"/> and that share
/// a slot (<see cref="SlotOccupancy.FindExactCandidates"/>), shared by the map editor and the validator. Pure and
/// deterministic.
/// </summary>
/// <remarks>
/// <para>
/// <b>Flat pair:</b> two <see cref="EnOccupancy.Surface"/> entities without a body, both flat along the axis of their
/// mount (extent at most <see cref="MapTolerances.PositionEpsilon"/>) and on the same plane, are tested as rectangles in
/// that plane, since in 3D they would only touch. A carpet, a flat picture.
/// </para>
/// <para>
/// <b>Otherwise</b> their boxes are tested exactly (<see cref="StackingRules.BoxesOverlap(OrientedBox, OrientedBox)"/>),
/// a body's box first grown toward every outer face of its footprint that it comes within
/// <see cref="MapTolerances.WallContactDistance"/> of and where some face of that layer blocks movement: up to the plane
/// and the contact distance beyond it, so nothing, not even a flat picture, hides behind a wardrobe near a wall. A grown
/// box is the entity's world axis-aligned box (exact at quarter turns, larger at other turns).
/// </para>
/// <para>Touching is allowed within <see cref="MapTolerances.PositionEpsilon"/>, as for stacked items.</para>
/// </remarks>
internal static class ExactRules
{
  /// <summary>The six cell faces, in <see cref="EnMount"/> order.</summary>
  private static readonly EnMount[] Directions =
    [EnMount.Floor, EnMount.Ceiling, EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>Whether two exact entities in one space overlap (see the remarks of <see cref="ExactRules"/>).</summary>
  /// <param name="map">The map; boundary type indices must be sound.</param>
  /// <param name="space">The entities' space.</param>
  /// <param name="first">One entity on the grid; its footprint can be computed.</param>
  /// <param name="firstType">Its entity type.</param>
  /// <param name="second">The other entity, in the same space.</param>
  /// <param name="secondType">Its entity type.</param>
  /// <returns><see langword="true"/> when they overlap.</returns>
  public static bool Overlaps(LilMap map, LilSpace space, LilEntity first, LilEntityType firstType, LilEntity second, LilEntityType secondType)
  {
    if (FlatPlane(first, firstType) is { } a && FlatPlane(second, secondType) is { } b && a.Axis == b.Axis
        && MathF.Abs(a.Level - b.Level) <= MapTolerances.PositionEpsilon)
      return FlatOverlap(OrientedBox.Of(first, firstType), OrientedBox.Of(second, secondType), a.Axis);
    return StackingRules.BoxesOverlap(Grown(map, space, first, firstType), Grown(map, space, second, secondType));
  }

  #region Flat

  /// <summary>The plane a flat surface entity lies in (its mount's axis and coordinate), or null when it isn't flat.</summary>
  private static (EnDimension Axis, float Level)? FlatPlane(LilEntity entity, LilEntityType type)
  {
    if ((type.Occupancy & EnOccupancy.Body) != 0 || (type.Occupancy & EnOccupancy.Surface) == 0 || entity.Mount == EnMount.None) return null;
    var (min, max) = EntityFootprint.WorldBox(entity, type);
    var axis = AxisOf(entity.Mount);
    return Component(max, axis) - Component(min, axis) <= MapTolerances.PositionEpsilon ? (axis, Component(min, axis)) : null;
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

  /// <summary>A flat box as a rectangle in the plane: its centre, its two in-plane axes and their half extents.</summary>
  private static (Vector2 Center, Vector2[] Axes, float[] Halves) InPlane(OrientedBox box, EnDimension normal)
  {
    // Drop the local axis most along the normal; the other two span the rectangle.
    var halves = new[] { box.Half.X, box.Half.Y, box.Half.Z };
    var dropped = 0;
    for (var index = 1; index < 3; index++)
    {
      if (MathF.Abs(Component(box.Axes[index], normal)) > MathF.Abs(Component(box.Axes[dropped], normal))) dropped = index;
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

  #region Grown

  /// <summary>
  /// The box an entity is tested with: a body's world box grown to every movement-blocking outer face of its footprint
  /// it comes within the contact distance of, and the contact distance beyond; otherwise its exact box.
  /// </summary>
  private static OrientedBox Grown(LilMap map, LilSpace space, LilEntity entity, LilEntityType type)
  {
    if ((type.Occupancy & EnOccupancy.Body) == 0) return OrientedBox.Of(entity, type);
    var ((min, max), cells) = EntityFootprint.WorldBoxAndCells(entity, type);
    var grown = false;
    foreach (var direction in Directions)
    {
      var axis = AxisOf(direction);
      var positive = IsPositive(direction);
      var plane = positive ? Component(cells.Max, axis) : Component(cells.Min, axis);
      var gap = positive ? plane - Component(max, axis) : Component(min, axis) - plane;
      if (gap > MapTolerances.WallContactDistance || !HasBlockingFace(map, space, cells, direction)) continue;
      grown = true;
      if (positive) max = With(max, axis, plane + MapTolerances.WallContactDistance);
      else min = With(min, axis, plane - MapTolerances.WallContactDistance);
    }
    return grown ? OrientedBox.AxisAligned(min, max) : OrientedBox.Of(entity, type);
  }

  /// <summary>Whether a face of the footprint's outer layer in a direction blocks movement (cells outside the limits skipped).</summary>
  private static bool HasBlockingFace(LilMap map, LilSpace space, LilBox cells, EnMount direction)
  {
    foreach (var cell in MapRules.MountedLayer(cells, direction).Cells())
    {
      if (!CoordinateLimits.IsCellInLimits(cell)) continue;
      var (face, _) = FaceAddressing.FaceOf(cell, direction);
      if ((map.BoundaryTypes[space.GetFace(face).BoundaryType].Flags & EnBoundaryFlags.BlocksMovement) != 0) return true;
    }
    return false;
  }

  #endregion

  #region Axes

  /// <summary>The axis of a cell face's normal.</summary>
  private static EnDimension AxisOf(EnMount face) => face switch
  {
    EnMount.Floor or EnMount.Ceiling => EnDimension.Z,
    EnMount.XMinus or EnMount.XPlus => EnDimension.X,
    EnMount.YMinus or EnMount.YPlus => EnDimension.Y,
    _ => throw new ArgumentOutOfRangeException(nameof(face), face, "Not a cell face."),
  };

  /// <summary>Whether a cell face's outward normal points toward plus.</summary>
  private static bool IsPositive(EnMount face) => face is EnMount.Ceiling or EnMount.XPlus or EnMount.YPlus;

  /// <summary>Component of a vector along an axis.</summary>
  private static float Component(Vector3 value, EnDimension axis) =>
    axis switch { EnDimension.X => value.X, EnDimension.Y => value.Y, _ => value.Z };

  /// <summary>Component of a point along an axis.</summary>
  private static int Component(LilPoint value, EnDimension axis) =>
    axis switch { EnDimension.X => value.X, EnDimension.Y => value.Y, _ => value.Z };

  /// <summary>A vector with one component replaced.</summary>
  private static Vector3 With(Vector3 value, EnDimension axis, float component) => axis switch
  {
    EnDimension.X => value with { X = component },
    EnDimension.Y => value with { Y = component },
    _ => value with { Z = component },
  };

  #endregion
}
