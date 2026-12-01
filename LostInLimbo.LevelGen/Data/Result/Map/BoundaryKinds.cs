using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>Fixed properties of each <see cref="EnBoundaryKind"/>, as extension methods.</summary>
public static class BoundaryKinds
{
  /// <summary>
  /// Whether a boundary of this kind may lie on faces of the given axis:
  /// <see cref="EnBoundaryKind.Slab"/> only on Z faces, <see cref="EnBoundaryKind.Wall"/>
  /// and <see cref="EnBoundaryKind.Railing"/> only on X/Y faces, <see cref="EnBoundaryKind.None"/> (an empty face) on any.
  /// </summary>
  /// <param name="kind">Boundary kind.</param>
  /// <param name="axis">Axis (normal) of the face.</param>
  /// <returns><see langword="true"/> when the kind fits the axis.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> or <paramref name="axis"/> is not a defined value.</exception>
  public static bool FitsAxis(this EnBoundaryKind kind, EnDimension axis)
  {
    var horizontal = KindAxes.IsHorizontal(axis);
    return kind switch
    {
      EnBoundaryKind.None => true,
      EnBoundaryKind.Slab => horizontal,
      EnBoundaryKind.Wall or EnBoundaryKind.Railing => !horizontal,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown EnBoundaryKind value."),
    };
  }
}

/// <summary>Axis check shared by the kind helpers.</summary>
internal static class KindAxes
{
  /// <summary>Whether faces of this axis are horizontal (Z: floors, ceilings) rather than vertical (X/Y: walls).</summary>
  /// <param name="axis">Face axis.</param>
  /// <returns><see langword="true"/> for Z.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="axis"/> is not a defined value.</exception>
  public static bool IsHorizontal(EnDimension axis)
  {
    return axis switch
    {
      EnDimension.Z => true,
      EnDimension.X or EnDimension.Y => false,
      _ => throw new ArgumentOutOfRangeException(nameof(axis), axis, "Unknown EnDimension value."),
    };
  }
}
