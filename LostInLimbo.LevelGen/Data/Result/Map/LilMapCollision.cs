using System.Numerics;
using System.Text.Json.Serialization;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// A map collision box of an entity type: space other entities and features leave free, in the type's local frame (Z up, +Y
/// forward), in meters, relative to the pivot. Only for editing and checking a map: a game must not use it as the collision of the
/// model. Two boxes that share space collide unless both are <see cref="Clear"/>. Immutable; compares by value. In JSON both corners
/// are required.
/// </summary>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner.</param>
/// <param name="Clear">
/// Whether it is space to keep clear, such as room for a person, instead of something solid. Clear boxes may overlap each other.
/// </param>
public sealed record LilMapCollision([property: JsonRequired] Vector3 Min, [property: JsonRequired] Vector3 Max, bool Clear = false)
{
  /// <summary>Both corners and whether it is clear, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text, <c>min..max</c>, followed by <c> clear</c> for a clear box.</returns>
  public override string ToString() => Invariant($"{Min}..{Max}{(Clear ? " clear" : "")}");
}
