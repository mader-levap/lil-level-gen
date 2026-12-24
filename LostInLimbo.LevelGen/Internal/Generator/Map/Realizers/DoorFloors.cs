using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// The floors on both sides of an opening in a wall, column by column, for what lies below a door: wall fill on a side without
/// a floor, and the threshold. Solid ground counts as a floor. Pure and deterministic.
/// </summary>
internal static class DoorFloors
{
  /// <summary>
  /// Cells of everything realization reads for an opening: <see cref="OpeningTrims.DependencyCells"/>, for one in a wall with the
  /// row below, which may be solid ground.
  /// </summary>
  /// <param name="rect">The opening's rect.</param>
  /// <returns>The box of cells.</returns>
  public static LilBox DependencyCells(LilFaceRect rect)
  {
    var cells = OpeningTrims.DependencyCells(rect);
    return rect.Axis == EnDimension.Z ? cells : new LilBox(cells.Min.Move(EnDimension.Z, -1), cells.Size.Move(EnDimension.Z, 1));
  }

  /// <summary>Height of the floor beside the bottom row of an opening in a column: a slab's top or a solid cell's.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="rect">Rect of an opening in a wall.</param>
  /// <param name="side">The side of the wall.</param>
  /// <param name="column">Coordinate of the column along U.</param>
  /// <returns>The height, meters; null without a floor.</returns>
  public static float? TopAt(LilMap map, ref SpaceAccessor faces, LilFaceRect rect, EnFaceSide side, int column)
  {
    var cell = CellAt(rect, side, column);
    var half = NotchFillers.PanelHalf(map, faces.GetFace(new LilFaceRef(cell, EnDimension.Z)));
    if (half >= MapTolerances.PositionEpsilon) return rect.MinV + half;
    return faces.GetCell(cell.Move(EnDimension.Z, -1)).Fill == EnCellFill.Solid ? rect.MinV : null;
  }

  /// <summary>Height of the lowest floor on either side of an opening's bottom row.</summary>
  /// <param name="map">The map (boundary types, openings).</param>
  /// <param name="faces">Reader of the space.</param>
  /// <param name="rect">Rect of an opening in a wall.</param>
  /// <returns>The height, meters; null without any floor.</returns>
  public static float? LowestTop(LilMap map, ref SpaceAccessor faces, LilFaceRect rect)
  {
    float? lowest = null;
    for (var column = rect.MinU; column < rect.MaxU; column++)
    {
      if (TopAt(map, ref faces, rect, EnFaceSide.A, column) is { } a) lowest = MathF.Min(lowest ?? a, a);
      if (TopAt(map, ref faces, rect, EnFaceSide.B, column) is { } b) lowest = MathF.Min(lowest ?? b, b);
    }
    return lowest;
  }

  /// <summary>The cell beside the bottom row of an opening in a column.</summary>
  /// <param name="rect">Rect of an opening in a wall.</param>
  /// <param name="side">The side of the wall.</param>
  /// <param name="column">Coordinate of the column along U.</param>
  /// <returns>The cell.</returns>
  public static LilPoint CellAt(LilFaceRect rect, EnFaceSide side, int column) =>
    FaceAddressing.ToPoint(rect.Axis, side == EnFaceSide.A ? rect.Plane - 1 : rect.Plane, column, rect.MinV);
}
