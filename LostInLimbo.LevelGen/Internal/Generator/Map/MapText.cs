using LostInLimbo.LevelGen.Data.Utils.Geometry;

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
  public static string Format(LilPoint point) => $"({point.X}, {point.Y}, {point.Z})";

  /// <summary>Describes a face as <c>((x, y, z), Axis)</c>: its owning cell and axis.</summary>
  /// <param name="face">The face.</param>
  /// <returns>The text.</returns>
  public static string Describe(LilFaceRef face) => $"({Format(face.Cell)}, {face.Axis})";

  /// <summary>Describes optional bounds as <c>(x, y, z) size (x, y, z)</c>, or <c>null</c>.</summary>
  /// <param name="box">The box (min inclusive, size in cells), or <see langword="null"/>.</param>
  /// <returns>The text.</returns>
  public static string Describe(LilBox? box) =>
    box is { } value ? $"{Format(value.Min)} size {Format(value.Size)}" : "null";
}
