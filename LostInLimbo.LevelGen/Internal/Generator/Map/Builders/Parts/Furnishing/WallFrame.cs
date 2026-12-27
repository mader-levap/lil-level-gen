using System;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Directions at a wall of a cell for things that stand or hang there: their front, local +Y, faces away from it. Exact, without the
/// rounding of a quaternion. Pure.
/// </summary>
internal static class WallFrame
{
  /// <summary>The four walls of a cell, in a fixed order.</summary>
  public static EnMount[] Walls { get; } = [EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus];

  /// <summary>The axis along a wall.</summary>
  /// <param name="wall">A wall side.</param>
  /// <returns>X or Y.</returns>
  public static EnDimension Along(EnMount wall) => DrawnFit.MountAxis(wall) == EnDimension.X ? EnDimension.Y : EnDimension.X;

  /// <summary>The turn of a thing with its back on a wall.</summary>
  /// <param name="wall">A wall side.</param>
  /// <returns>The rotation.</returns>
  /// <exception cref="ArgumentOutOfRangeException">Not a wall side.</exception>
  public static Quaternion Rotation(EnMount wall) => MapRules.YawToward(wall switch
  {
    EnMount.XMinus => EnDir.E,
    EnMount.XPlus => EnDir.W,
    EnMount.YMinus => EnDir.N,
    EnMount.YPlus => EnDir.S,
    _ => throw new ArgumentOutOfRangeException(nameof(wall), wall, "Not a wall side."),
  });

  /// <summary>Turn a vector of a thing's frame as <see cref="Rotation"/> does.</summary>
  /// <param name="wall">A wall side.</param>
  /// <param name="local">The vector.</param>
  /// <returns>The vector in the space's frame.</returns>
  public static Vector3 Turn(EnMount wall, Vector3 local)
  {
    var inward = -DrawnFit.Outward(wall);
    return new Vector3(local.X * inward.Y + local.Y * inward.X, -local.X * inward.X + local.Y * inward.Y, local.Z);
  }

  /// <summary>The plane of a cell's wall, a coordinate along the wall's axis.</summary>
  /// <param name="cell">The cell.</param>
  /// <param name="wall">A wall side.</param>
  /// <returns>The coordinate.</returns>
  public static int Plane(LilPoint cell, EnMount wall) => DrawnFit.Get(cell, DrawnFit.MountAxis(wall)) + (DrawnFit.IsPositive(wall) ? 1 : 0);

  /// <summary>A point on a wall's plane.</summary>
  /// <param name="wall">A wall side.</param>
  /// <param name="plane">The wall's plane (<see cref="Plane"/>).</param>
  /// <param name="along">Coordinate along the wall, meters.</param>
  /// <param name="height">Coordinate along Z, meters.</param>
  /// <returns>The point.</returns>
  public static Vector3 Point(EnMount wall, float plane, float along, float height) =>
    DrawnFit.MountAxis(wall) == EnDimension.X ? new Vector3(plane, along, height) : new Vector3(along, plane, height);
}
