using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>Divides facades into bays, and finds the cells a window takes in one. Deterministic.</summary>
internal static class FacadeBays
{
  /// <summary>Rows of a window, except for a small or a high one.</summary>
  private const int WindowRows = 2;

  /// <summary>Row above the floor in which a window starts when the room is high enough.</summary>
  private const int WindowRow = 1;

  /// <summary>The same for a small or a high window.</summary>
  private const int HighWindowRow = 2;

  /// <summary>Divide a wall into bays at random.</summary>
  /// <param name="length">Length of the wall in cells; at least 1.</param>
  /// <param name="random">Random sequence; one draw per bay, except for the last 4 cells or fewer.</param>
  /// <returns>
  /// Widths along the wall, each <see cref="MapRules.MinBayWidth"/> or <see cref="MapRules.MaxBayWidth"/>, together its length;
  /// empty for a wall too short for a bay.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="random"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="length"/> is below 1.</exception>
  public static IReadOnlyList<int> Pattern(int length, SeededRandom random)
  {
    if (random is null) throw new ArgumentNullException(nameof(random));
    if (length < 1) throw new ArgumentOutOfRangeException(nameof(length), length, "A wall is at least 1 cell long.");

    var bays = new List<int>();
    var left = length;
    while (left >= MapRules.MinBayWidth)
    {
      // Widths after which the rest can still be divided; with 5 cells left or more, both can.
      var isNarrow = CanEndAfter(left - MapRules.MinBayWidth);
      var isWide = CanEndAfter(left - MapRules.MaxBayWidth);
      var isWideTaken = isWide && (!isNarrow || random.NextInt(2) == 1);
      bays.Add(isWideTaken ? MapRules.MaxBayWidth : MapRules.MinBayWidth);
      left -= bays[^1];
    }
    return bays;

    static bool CanEndAfter(int rest) => rest == 0 || rest >= MapRules.MinBayWidth;
  }

  /// <summary>The bays of a facade that have an area behind them.</summary>
  /// <param name="facade">The facade.</param>
  /// <param name="cells">Cells of the area, in the facade's space.</param>
  /// <returns>The bays along U that have the area behind at least one of their columns; empty for a facade without bays.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static IReadOnlyList<RoomBay> InFrontOf(LilFacade facade, CellMask cells)
  {
    if (facade is null) throw new ArgumentNullException(nameof(facade));
    if (cells is null) throw new ArgumentNullException(nameof(cells));

    var result = new List<RoomBay>();
    var minU = facade.Rect.MinU;
    foreach (var width in facade.Bays)
    {
      var columns = Enumerable.Range(minU, width).Select(u => RowsOf(facade, cells, u)).ToArray();
      if (columns.Any(column => column.Height > 0)) result.Add(new RoomBay(facade, minU, columns));
      minU += width;
    }
    return result;
  }

  /// <summary>
  /// The faces of a window in a bay, so that it stands in the middle of the bay. A window starts one row above the area's floor, a
  /// small or a high one two rows; all lower where the area isn't high enough.
  /// </summary>
  /// <param name="bay">The bay.</param>
  /// <param name="shape">What it takes of the bay.</param>
  /// <returns>
  /// One rect, or one per window of a row along U; empty when a cell it needs isn't in the area, the area's floor differs between
  /// them, or the area isn't high enough.
  /// </returns>
  /// <exception cref="ArgumentNullException"><paramref name="bay"/> is null.</exception>
  public static IReadOnlyList<LilFaceRect> Window(RoomBay bay, EnWindowShape shape)
  {
    if (bay is null) throw new ArgumentNullException(nameof(bay));

    // The middle of 3 cells is one cell; that of 2 lies between them, so a window there needs both.
    var isWholeBay = shape is EnWindowShape.Large or EnWindowShape.Row or EnWindowShape.High || bay.Columns.Count % 2 == 0;
    var (first, count) = isWholeBay ? (0, bay.Columns.Count) : (bay.Columns.Count / 2, 1);
    var (rows, row) = shape is EnWindowShape.Small or EnWindowShape.High ? (1, HighWindowRow) : (WindowRows, WindowRow);
    var columns = bay.Columns.Skip(first).Take(count).ToList();
    var (floor, height) = (columns[0].Floor, columns.Min(column => column.Height));
    if (height < rows || columns.Any(column => column.Floor != floor)) return [];

    var wall = bay.Facade.Rect;
    var whole = new LilFaceRect(wall.Axis, wall.Plane, bay.MinU + first, floor + Math.Min(row, height - rows), count, rows);
    return shape == EnWindowShape.Row ? Enumerable.Range(whole.MinU, count).Select(u => whole with { MinU = u, SizeU = 1 }).ToArray() : [whole];
  }

  /// <summary>The rows of a facade's column that have the area behind them, from the lowest one on up to the first gap.</summary>
  private static (int Floor, int Height) RowsOf(LilFacade facade, CellMask cells, int u)
  {
    var (rect, inside) = (facade.Rect, facade.Front.Opposite());
    var floor = rect.MinV;
    while (floor < rect.MaxV && !IsBehind(floor)) floor++;
    var top = floor;
    while (top < rect.MaxV && IsBehind(top)) top++;
    return (floor, top - floor);

    bool IsBehind(int v) => cells.Contains(rect.GetFace(u, v).GetCell(inside));
  }
}
