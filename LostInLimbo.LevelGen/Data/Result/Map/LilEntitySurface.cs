using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A place where carried entities may stand on an entity type (<see cref="LilEntityType.Surfaces"/>), offered while the
/// type rests on <see cref="Face"/>: a box in the type's local frame (Z up, meters, relative to the pivot). Up is
/// opposite the face's outward normal; carried entities stand on the box's side toward the face (for
/// <see cref="EnRestFaces.Bottom"/>, at <c>Min.Z</c>, the surface height) and must fit inside it. A box flat along the
/// face's axis is open above: the type sets no height limit (a table top, the top of a bookcase); a deeper box is a
/// compartment that caps what stands in it. Immutable; compares by value.
/// </summary>
/// <param name="Min">Minimum corner; at most <paramref name="Max"/> on every axis, with a non-empty standing area across the face's axis.</param>
/// <param name="Max">Maximum corner.</param>
/// <param name="Face">The face the type rests on while the surface holds things: exactly one face; default <see cref="EnRestFaces.Bottom"/>.</param>
public readonly record struct LilEntitySurface(Vector3 Min, Vector3 Max, EnRestFaces Face = EnRestFaces.Bottom)
{
  /// <summary>
  /// Whether the surface is open above: its box is flat along the face's axis (Z for <see cref="EnRestFaces.Bottom"/>,
  /// <see cref="EnRestFaces.Top"/> or a value that is not a single face).
  /// </summary>
  public bool IsOpenAbove => Face switch
  {
    EnRestFaces.XMinus or EnRestFaces.XPlus => Max.X == Min.X,
    EnRestFaces.YMinus or EnRestFaces.YPlus => Max.Y == Min.Y,
    _ => Max.Z == Min.Z,
  };
}
