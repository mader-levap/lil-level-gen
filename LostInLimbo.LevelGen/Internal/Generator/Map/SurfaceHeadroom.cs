using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// How much room there is above one surface of a support, in metres, so builders pick only items that fit. Reads
/// geometry only (entities are left to <c>FindEntityConflicts</c>). Deterministic.
/// </summary>
/// <remarks>
/// A compartment gives its own height. An open surface is measured as drawn (moved by the support's
/// <see cref="EntityDrawOffset"/>) along the support's up axis, up to the first ceiling over each cell column under it:
/// a movement-blocking boundary (its plane minus half its thickness, toward the surface), or else an unowned, solid or
/// out-of-limits cell (at its plane). The result is the smallest over the columns, at least 0. A support whose up axis
/// isn't a grid axis (tilted) gives 0, so builders plan nothing on it.
/// </remarks>
internal static class SurfaceHeadroom
{
  /// <summary>
  /// The headroom of one surface.
  /// </summary>
  /// <param name="map">The map; references must be sound.</param>
  /// <param name="support">A live entity on the grid with a sound footprint.</param>
  /// <param name="surfaceIndex">Index into its type's <see cref="LilEntityType.Surfaces"/>; must be in range.</param>
  /// <returns>Metres, ≥ 0.</returns>
  public static float Measure(LilMap map, LilEntity support, int surfaceIndex)
  {
    var surface = map.EntityTypes[support.Type].Surfaces[surfaceIndex];
    if (!surface.IsOpenAbove) return surface.Max.Z - surface.Min.Z;
    if (!TryGridAxis(Vector3.Transform(Vector3.UnitZ, support.Rotation), out var axis, out var sign)) return 0f;

    // The surface's corners as drawn; its level along the up axis and its extent across it.
    var offset = EntityDrawOffset.Of(map, support);
    var planMin = new Vector3(float.PositiveInfinity);
    var planMax = new Vector3(float.NegativeInfinity);
    foreach (var corner in new[] { surface.Min, new Vector3(surface.Max.X, surface.Min.Y, surface.Min.Z),
      new Vector3(surface.Min.X, surface.Max.Y, surface.Min.Z), new Vector3(surface.Max.X, surface.Max.Y, surface.Min.Z) })
    {
      var world = support.Position + Vector3.Transform(corner, support.Rotation) + offset;
      planMin = Vector3.Min(planMin, world);
      planMax = Vector3.Max(planMax, world);
    }
    var level = Component(planMin, axis);
    var (u, v) = Across(axis);
    var space = map.Spaces[support.SpaceId - 1];

    var headroom = float.PositiveInfinity;
    for (var cellU = FirstCell(Component(planMin, u)); cellU < EndCell(Component(planMax, u)); cellU++)
    for (var cellV = FirstCell(Component(planMin, v)); cellV < EndCell(Component(planMax, v)); cellV++)
      headroom = MathF.Min(headroom, ColumnHeadroom(map, space, axis, sign, level, u, cellU, v, cellV));
    return float.IsPositiveInfinity(headroom) ? 0f : MathF.Max(0f, headroom);
  }

  /// <summary>Room from a level up (by <paramref name="sign"/> along <paramref name="axis"/>) to the first ceiling of one cell column.</summary>
  private static float ColumnHeadroom(LilMap map, LilSpace space, EnDimension axis, int sign, float level,
    EnDimension u, int cellU, EnDimension v, int cellV)
  {
    // The first grid plane strictly beyond the level, then on plane by plane.
    var plane = sign > 0
      ? (int)MathF.Floor(level + MapTolerances.PositionEpsilon) + 1
      : (int)MathF.Ceiling(level - MapTolerances.PositionEpsilon) - 1;
    while (true)
    {
      var faceCell = CellAt(axis, plane, u, cellU, v, cellV);
      if (!CoordinateLimits.IsCellInLimits(faceCell)) return sign * (plane - level);
      var boundary = map.BoundaryTypes[space.GetFace(new LilFaceRef(faceCell, axis)).BoundaryType];
      if ((boundary.Flags & EnBoundaryFlags.BlocksMovement) != 0) return sign * (plane - level) - boundary.Thickness / 2;

      // The cell beyond the plane: the face's own cell going up, the one below it going down.
      var beyond = sign > 0 ? faceCell : CellAt(axis, plane - 1, u, cellU, v, cellV);
      if (!CoordinateLimits.IsCellInLimits(beyond) || space.GetCell(beyond).Fill == EnCellFill.Solid || space.GetOwner(beyond) == 0)
        return sign * (plane - level);
      plane += sign;
    }
  }

  /// <summary>Whether a direction is a grid axis within <see cref="MapTolerances.RotationEpsilon"/>, and which, with its sign.</summary>
  private static bool TryGridAxis(Vector3 direction, out EnDimension axis, out int sign)
  {
    foreach (var candidate in new[] { EnDimension.X, EnDimension.Y, EnDimension.Z })
    {
      var value = Component(direction, candidate);
      if (MathF.Abs(MathF.Abs(value) - 1f) > MapTolerances.RotationEpsilon) continue;
      axis = candidate;
      sign = value > 0 ? 1 : -1;
      return true;
    }
    axis = EnDimension.Z;
    sign = 0;
    return false;
  }

  /// <summary>First cell a span starting at a coordinate overlaps by more than ε.</summary>
  private static int FirstCell(float min) => (int)MathF.Floor(min + MapTolerances.PositionEpsilon);

  /// <summary>One past the last cell a span ending at a coordinate overlaps by more than ε.</summary>
  private static int EndCell(float max) => (int)MathF.Ceiling(max - MapTolerances.PositionEpsilon);

  /// <summary>The two axes across one, in X, Y, Z order.</summary>
  private static (EnDimension U, EnDimension V) Across(EnDimension axis) => axis switch
  {
    EnDimension.X => (EnDimension.Y, EnDimension.Z),
    EnDimension.Y => (EnDimension.X, EnDimension.Z),
    _ => (EnDimension.X, EnDimension.Y),
  };

  /// <summary>A vector's component along an axis.</summary>
  private static float Component(Vector3 vector, EnDimension axis) => axis switch
  {
    EnDimension.X => vector.X,
    EnDimension.Y => vector.Y,
    _ => vector.Z,
  };

  /// <summary>The cell with given coordinates along three distinct axes.</summary>
  private static LilPoint CellAt(EnDimension axis, int along, EnDimension u, int atU, EnDimension v, int atV)
  {
    Span<int> xyz = stackalloc int[3];
    xyz[(int)axis] = along;
    xyz[(int)u] = atU;
    xyz[(int)v] = atV;
    return new LilPoint(xyz[0], xyz[1], xyz[2]);
  }
}
