using System.Numerics;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Coordinate limits of map spaces, per axis. They come from <c>float</c> precision of world-space
/// positions (spacing stays ≤ ~1 mm up to <see cref="MaxCoordinate"/>), not from integer overflow.
/// Primitives accept any values; the map editor and validator call these checks.
/// </summary>
public static class CoordinateLimits
{
  /// <summary>Limit of every axis: 2¹³ = 8192 cells (metres), about ±8 km.</summary>
  public const int MaxCoordinate = 1 << 13;

  /// <summary>Lowest valid cell coordinate (inclusive), −<see cref="MaxCoordinate"/>.</summary>
  public const int MinCell = -MaxCoordinate;

  /// <summary>Highest valid cell coordinate (inclusive), <see cref="MaxCoordinate"/> − 1.</summary>
  public const int MaxCell = MaxCoordinate - 1;

  /// <summary>
  /// Whether a single cell coordinate lies in [<see cref="MinCell"/>, <see cref="MaxCell"/>].
  /// </summary>
  /// <param name="coordinate">Cell coordinate along one axis.</param>
  /// <returns><see langword="true"/> when within the limits.</returns>
  public static bool IsCellCoordinateInLimits(int coordinate)
  {
    return coordinate >= MinCell && coordinate <= MaxCell;
  }

  /// <summary>
  /// Whether every axis of a cell lies in [<see cref="MinCell"/>, <see cref="MaxCell"/>].
  /// </summary>
  /// <param name="cell">Cell coordinates.</param>
  /// <returns><see langword="true"/> when within the limits.</returns>
  public static bool IsCellInLimits(LilPoint cell)
  {
    return IsCellCoordinateInLimits(cell.X) && IsCellCoordinateInLimits(cell.Y) && IsCellCoordinateInLimits(cell.Z);
  }

  /// <summary>
  /// Whether a face plane lies in [−<see cref="MaxCoordinate"/>, <see cref="MaxCoordinate"/>]. Plane
  /// <see cref="MaxCoordinate"/> holds the max-edge faces of the outermost valid cells.
  /// </summary>
  /// <param name="plane">Plane coordinate along the face axis.</param>
  /// <returns><see langword="true"/> when within the limits.</returns>
  public static bool IsPlaneInLimits(int plane)
  {
    return plane >= -MaxCoordinate && plane <= MaxCoordinate;
  }

  /// <summary>
  /// Whether a world-space position (metres) lies in the closed range
  /// [−<see cref="MaxCoordinate"/>, <see cref="MaxCoordinate"/>] on every axis. NaN and infinities fail.
  /// </summary>
  /// <param name="position">Position in the frame of its space, in metres.</param>
  /// <returns><see langword="true"/> when within the limits.</returns>
  public static bool IsPositionInLimits(Vector3 position)
  {
    return IsPositionComponentInLimits(position.X)
      && IsPositionComponentInLimits(position.Y)
      && IsPositionComponentInLimits(position.Z);
  }

  /// <summary>Closed-range check of one position component; false for NaN.</summary>
  private static bool IsPositionComponentInLimits(float value)
  {
    return value >= -MaxCoordinate && value <= MaxCoordinate;
  }
}
