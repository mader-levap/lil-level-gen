using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// How far an opening's frame has to stay off each edge of its rect: what perpendicular boundaries cover there
/// (<see cref="OpeningTrims"/>), and the threshold under a doorway. Pure and deterministic; shared by all builders.
/// </summary>
internal static class OpeningMargins
{
  /// <summary>Height of a doorway's threshold above floors of the same height on both sides, meters.</summary>
  public const float ThresholdLift = 0.015f;

  /// <summary>Largest difference of two floor tops still counted as the same height, meters.</summary>
  public const float FloorMatchTolerance = 0.001f;

  /// <summary>The margins of an opening to be cut; the boundaries around it must be there already.</summary>
  /// <param name="map">The map, for boundary thicknesses.</param>
  /// <param name="space">The space of the opening.</param>
  /// <param name="rect">The opening's rect; valid.</param>
  /// <param name="kind">
  /// Kind of the opening. The bottom margin of a <see cref="EnOpeningKind.Doorway"/> in a wall is its threshold
  /// (<see cref="Threshold"/>) alone, even where floors of different heights put it below the higher one.
  /// </param>
  /// <returns>The margins, meters.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> or <paramref name="space"/> is null.</exception>
  public static LilInset Of(LilMap map, LilSpace space, LilFaceRect rect, EnOpeningKind kind)
  {
    var trim = OpeningTrims.Of(map, space, rect);
    var bottom = kind == EnOpeningKind.Doorway && rect.Axis != EnDimension.Z ? Threshold(map, space, rect) : trim.MinV;
    return new LilInset(trim.MinU, bottom, trim.MaxU, trim.MaxV);
  }

  /// <summary>
  /// Threshold height of a doorway in a wall, from the floors of the cells in front of and behind its bottom row. Both
  /// floors at the same height (within <see cref="FloorMatchTolerance"/>): <see cref="ThresholdLift"/> above them.
  /// Different heights: halfway between them. One side without a floor: that side is ignored. No floor on either side: 0.
  /// </summary>
  /// <remarks>
  /// A floor is the boundary on a cell's floor face; its top is its plane plus half its thickness (slabs are centered
  /// on their plane). A side's height is its highest floor top along the bottom row.
  /// </remarks>
  /// <param name="map">The map, for boundary thicknesses.</param>
  /// <param name="space">The space of the doorway.</param>
  /// <param name="rect">The doorway's rect on a wall (axis X or Y; V is Z).</param>
  /// <returns>The height above the rect's bottom edge, meters; never negative.</returns>
  public static float Threshold(LilMap map, LilSpace space, LilFaceRect rect)
  {
    var sideA = FloorTop(map, space, rect.GetCells(EnFaceSide.A), rect.MinV);
    var sideB = FloorTop(map, space, rect.GetCells(EnFaceSide.B), rect.MinV);
    float height;
    if (sideA is { } a && sideB is { } b)
      height = MathF.Abs(a - b) <= FloorMatchTolerance ? MathF.Max(a, b) + ThresholdLift : (a + b) / 2;
    else if ((sideA ?? sideB) is { } only)
      height = only + ThresholdLift;
    else
      return 0f;
    return MathF.Max(0f, height);
  }

  /// <summary>
  /// Highest floor top of the cells of a box on row <paramref name="z"/>, relative to <paramref name="z"/>; null when
  /// none of them has a floor.
  /// </summary>
  private static float? FloorTop(LilMap map, LilSpace space, LilBox cells, int z)
  {
    float? top = null;
    foreach (var cell in cells.Cells())
    {
      if (cell.Z != z) continue;
      var face = space.GetFace(FaceAddressing.FaceOf(cell, EnMount.Floor).Face);
      if (face.BoundaryType == 0) continue;
      var height = map.BoundaryTypes[face.BoundaryType].Thickness / 2;
      top = top is { } best ? MathF.Max(best, height) : height;
    }
    return top;
  }
}
