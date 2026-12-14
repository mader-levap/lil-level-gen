using System.Numerics;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A place where carried entities may stand on an entity type (<see cref="LilEntityType.Surfaces"/>): a box in the
/// type's local frame (Z up, metres, relative to the pivot). Carried entities stand on its bottom (<c>Min.Z</c>, the
/// surface height) and must fit inside it. A flat box (<c>Max.Z == Min.Z</c>) is open above: the type sets no height
/// limit (a table top, the top of a bookcase); a taller box is a compartment that caps what stands in it.
/// Immutable; compares by value.
/// </summary>
/// <param name="Min">Minimum corner; at most <paramref name="Max"/> on every axis, with a non-empty standing area in X and Y.</param>
/// <param name="Max">Maximum corner.</param>
public readonly record struct LilEntitySurface(Vector3 Min, Vector3 Max)
{
  /// <summary>Whether the surface is open above (flat box).</summary>
  public bool IsOpenAbove => Max.Z == Min.Z;
}
