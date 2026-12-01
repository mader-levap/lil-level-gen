using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Map rules applied both by the map editor (refusing a write) and by the map validator (reporting a
/// broken map), kept in one place so the two never drift apart. Pure and deterministic.
/// </summary>
internal static class MapRules
{
  /// <summary>
  /// Whether a rect lies within a box: its plane in [min, max] (faces on the max edge count as inside), its U
  /// and V ranges inside.
  /// </summary>
  /// <param name="rect">Rect to test.</param>
  /// <param name="bounds">Box (min inclusive, max exclusive in cells).</param>
  /// <returns><see langword="true"/> when the rect lies within the box.</returns>
  public static bool IsRectInBounds(LilFaceRect rect, LilBox bounds)
  {
    var (minPlane, minU, minV) = FaceAddressing.FromPoint(rect.Axis, bounds.Min);
    var (maxPlane, maxU, maxV) = FaceAddressing.FromPoint(rect.Axis, bounds.Max);
    return rect.Plane >= minPlane && rect.Plane <= maxPlane
      && rect.MinU >= minU && rect.MaxU <= maxU
      && rect.MinV >= minV && rect.MaxV <= maxV;
  }

  /// <summary>
  /// Whether a mount of a cell has support: <see cref="EnMount.Floor"/> needs a movement-blocking boundary or
  /// a solid cell below; walls and <see cref="EnMount.Ceiling"/> need a mountable boundary or a solid cell
  /// behind. A cell beyond the coordinate limits is never solid. Openings are not considered.
  /// </summary>
  /// <param name="map">Map holding the boundary types.</param>
  /// <param name="space">Space of the cell.</param>
  /// <param name="cell">The mounted cell.</param>
  /// <param name="mount">Face of the cell; not <see cref="EnMount.None"/>.</param>
  /// <returns><see langword="true"/> when the face holds the mount.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> names no face.</exception>
  public static bool HasSupport(LilMap map, LilSpace space, LilPoint cell, EnMount mount)
  {
    var (face, side) = FaceAddressing.FaceOf(cell, mount);
    var needed = mount == EnMount.Floor ? EnBoundaryFlags.BlocksMovement : EnBoundaryFlags.Mountable;
    if ((map.BoundaryTypes[space.GetFace(face).BoundaryType].Flags & needed) != 0) return true;

    var behind = face.GetCell(side.Opposite());
    return CoordinateLimits.IsCellInLimits(behind) && space.GetCell(behind).Fill == EnCellFill.Solid;
  }

  /// <summary>
  /// The cells of a feature box that need support for a mount: the one-cell layer next to the named face
  /// (e.g. the top layer for <see cref="EnMount.Ceiling"/>, the whole column side for a wall mount).
  /// </summary>
  /// <param name="box">Feature box.</param>
  /// <param name="mount">Face; not <see cref="EnMount.None"/>.</param>
  /// <returns>The layer.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="mount"/> names no face.</exception>
  public static LilBox MountedLayer(LilBox box, EnMount mount)
  {
    var min = box.Min;
    var size = box.Size;
    return mount switch
    {
      EnMount.XMinus => new LilBox(min, size with { X = 1 }),
      EnMount.XPlus => new LilBox(min with { X = box.Max.X - 1 }, size with { X = 1 }),
      EnMount.YMinus => new LilBox(min, size with { Y = 1 }),
      EnMount.YPlus => new LilBox(min with { Y = box.Max.Y - 1 }, size with { Y = 1 }),
      EnMount.Floor => new LilBox(min, size with { Z = 1 }),
      EnMount.Ceiling => new LilBox(min with { Z = box.Max.Z - 1 }, size with { Z = 1 }),
      _ => throw new ArgumentOutOfRangeException(nameof(mount), mount, "Mount must name one of the six faces."),
    };
  }

  /// <summary>Order of opening locks: by <see cref="LilCondition.Type"/>, then <see cref="LilCondition.RequiresPoi"/>.</summary>
  /// <param name="left">First lock.</param>
  /// <param name="right">Second lock.</param>
  /// <returns>Negative, zero or positive, as <see cref="IComparable{T}.CompareTo"/>.</returns>
  public static int CompareLocks(LilCondition left, LilCondition right) =>
    left.Type != right.Type ? left.Type.CompareTo(right.Type) : left.RequiresPoi.CompareTo(right.RequiresPoi);

  /// <summary>Whether a position lies in the closed box of a cell, within <see cref="MapTolerances.PositionEpsilon"/>.</summary>
  /// <param name="position">Position in metres.</param>
  /// <param name="anchor">Anchor cell.</param>
  /// <returns><see langword="true"/> when the position lies in <c>[x, x+1] × [y, y+1] × [z, z+1]</c> (with the epsilon).</returns>
  public static bool IsInAnchorBox(Vector3 position, LilPoint anchor) =>
    IsInRange(position.X, anchor.X) && IsInRange(position.Y, anchor.Y) && IsInRange(position.Z, anchor.Z);

  /// <summary>Whether a coordinate lies in <c>[cell, cell + 1]</c> within <see cref="MapTolerances.PositionEpsilon"/>.</summary>
  private static bool IsInRange(float value, int cell) =>
    value >= cell - MapTolerances.PositionEpsilon && value <= cell + 1 + MapTolerances.PositionEpsilon;
}
