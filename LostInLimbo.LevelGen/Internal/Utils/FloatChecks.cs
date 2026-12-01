using System.Numerics;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Utils;

/// <summary>Finite-value checks of composite float values: no component is NaN or an infinity. Pure.</summary>
internal static class FloatChecks
{
  /// <summary>Whether every component of a vector is finite.</summary>
  /// <param name="value">The vector.</param>
  /// <returns><see langword="true"/> when X, Y and Z are finite.</returns>
  public static bool IsFinite(Vector3 value) =>
    float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z);

  /// <summary>Whether every component of a quaternion is finite.</summary>
  /// <param name="value">The quaternion.</param>
  /// <returns><see langword="true"/> when X, Y, Z and W are finite.</returns>
  public static bool IsFinite(Quaternion value) =>
    float.IsFinite(value.X) && float.IsFinite(value.Y) && float.IsFinite(value.Z) && float.IsFinite(value.W);

  /// <summary>Whether every margin of an inset is finite.</summary>
  /// <param name="inset">The inset.</param>
  /// <returns><see langword="true"/> when MinU, MinV, MaxU and MaxV are finite.</returns>
  public static bool IsFinite(LilInset inset) =>
    float.IsFinite(inset.MinU) && float.IsFinite(inset.MinV) && float.IsFinite(inset.MaxU) && float.IsFinite(inset.MaxV);
}
