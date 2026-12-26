using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Text forms of grid values for editor and validator messages, so both describe cells, faces and boxes the
/// same way. Pure.
/// </summary>
internal static class MapText
{
  /// <summary>Formats a point as <c>(x, y, z)</c>.</summary>
  /// <param name="point">The point (cell coordinates).</param>
  /// <returns>The text.</returns>
  public static string Format(LilPoint point) => Invariant($"({point.X}, {point.Y}, {point.Z})");

  /// <summary>Formats a rotation as <c>{X:x Y:y Z:z W:w}</c>. Its own text always follows the system's culture, even in an invariant string.</summary>
  /// <param name="rotation">The rotation; may be not finite.</param>
  /// <returns>The text.</returns>
  public static string Format(Quaternion rotation) =>
    Invariant($"{{X:{rotation.X} Y:{rotation.Y} Z:{rotation.Z} W:{rotation.W}}}");

  /// <summary>Describes a face as <c>((x, y, z), Axis)</c>: its owning cell and axis.</summary>
  /// <param name="face">The face.</param>
  /// <returns>The text.</returns>
  public static string Describe(LilFaceRef face) => $"({Format(face.Cell)}, {face.Axis})";

  /// <summary>Describes a feature's outer box and what it must satisfy, for messages about an invalid one.</summary>
  /// <param name="feature">The feature.</param>
  /// <returns>The text.</returns>
  public static string DescribeOuter(LilFeature feature) =>
    Invariant($"outer box {feature.OuterMin}..{feature.OuterMax}: corners must be finite, min below max on every axis, ") +
    Invariant($"within [0, {Format(feature.Box.Size)}], ") +
    "filling the box in height, along the direction of stairs and ramps and wholly for a Spiral, and touching a wall-mounted ladder's wall side";

  /// <summary>Describes optional bounds as <c>(x, y, z) size (x, y, z)</c>, or <c>null</c>.</summary>
  /// <param name="box">The box (min inclusive, size in cells), or <see langword="null"/>.</param>
  /// <returns>The text.</returns>
  public static string Describe(LilBox? box) =>
    box is { } value ? $"{Format(value.Min)} size {Format(value.Size)}" : "null";
}
