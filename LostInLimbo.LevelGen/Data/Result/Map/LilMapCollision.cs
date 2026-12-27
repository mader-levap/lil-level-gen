using System.Numerics;
using System.Text.Json.Serialization;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A map collision box of an entity type: space other entities and features leave free, in the type's local frame (Z up, +Y
/// forward), in meters, relative to the pivot. Only for editing and checking a map: a game must not use it as the collision of the
/// model. Immutable; compares by value. In JSON both corners are required.
/// </summary>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
public sealed record LilMapCollision([property: JsonRequired] Vector3 Min, [property: JsonRequired] Vector3 Max)
{
  /// <summary>Both corners, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text, <c>min..max</c>.</returns>
  public override string ToString() => Invariant($"{Min}..{Max}");
}
