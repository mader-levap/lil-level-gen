using System.Numerics;
using System.Text.Json.Serialization;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Box in the local frame of a thing (Z up, +Y forward), in meters, relative to its pivot. Not to be confused with
/// <see cref="LilBox"/>, a box of cells. Immutable; compares by value; plain data: any corners are accepted. In JSON both corners
/// are required.
/// </summary>
/// <param name="Min">Minimum corner.</param>
/// <param name="Max">Maximum corner; at least <paramref name="Min"/> on every axis in a valid box.</param>
public sealed record LilLocalBox([property: JsonRequired] Vector3 Min, [property: JsonRequired] Vector3 Max)
{
  /// <summary>The box that is only the pivot itself.</summary>
  public static LilLocalBox Zero { get; } = new(Vector3.Zero, Vector3.Zero);

  /// <summary>Both corners, with numbers written the same in every culture (this text goes into messages).</summary>
  /// <returns>The text, <c>min..max</c>.</returns>
  public override string ToString() => Invariant($"{Min}..{Max}");
}
