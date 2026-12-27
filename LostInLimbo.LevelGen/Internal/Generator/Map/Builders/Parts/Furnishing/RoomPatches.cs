using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>A part of a large room that is furnished like a small room of its own.</summary>
/// <param name="Row">Its row, from 0.</param>
/// <param name="Column">Its place in the row, from 0.</param>
/// <param name="Block">The floor cells things may stand on.</param>
/// <param name="Lanes">The cells around it that stay free; at least one.</param>
/// <param name="Middle">The line along the row through its middle, for things without a wall behind them.</param>
internal sealed record RoomPatch(int Row, int Column, IReadOnlyList<LilPoint> Block, IReadOnlyList<LilPoint> Lanes, FreeLine Middle);

/// <summary>
/// Cuts the floor of a large room into patches of about the usual size, in rows, with free lanes between them. The lanes are joined, so
/// every patch can be furnished without a look at the others. Pure.
/// </summary>
/// <remarks>
/// The patches at the ends of a row touch the walls there, and so do the first and the last row; what is left over widens the lanes. A room
/// of any shape is cut as the box around it. Lanes that something cuts off from the others don't count, and neither do patches that only
/// touch such lanes.
/// </remarks>
internal sealed class RoomPatches
{
  /// <summary>The patches, row by row.</summary>
  public IReadOnlyList<RoomPatch> Patches { get; }

  /// <summary>All cells that stay free.</summary>
  public IReadOnlyCollection<LilPoint> Lanes { get; }

  /// <summary>Number of patches the floor has place for, whatever stands there; <see cref="Patches"/> may be fewer.</summary>
  public int Places { get; }

  /// <summary>Number of rows.</summary>
  public int Rows { get; }

  /// <summary>Number of patches a row can have.</summary>
  public int Columns { get; }

  /// <summary>Good places for dividing walls: along the middle of rows, and along the ends of patches. Never close to a parallel wall.</summary>
  public IReadOnlyList<(EnDimension Axis, int Plane)> DividerPlanes { get; }

  /// <summary>Cut a room.</summary>
  /// <param name="room">The room.</param>
  /// <param name="usual">Usual size of such a room in cells.</param>
  /// <param name="isTurned">Whether the rows run along Y instead of X.</param>
  /// <exception cref="ArgumentNullException"><paramref name="room"/> is null.</exception>
  public RoomPatches(LayoutRoom room, LilPoint usual, bool isTurned)
  {
    if (room is null) throw new ArgumentNullException(nameof(room));
    (Patches, Lanes, DividerPlanes) = ([], [], []);
    if (room.Floor.Count == 0) return;

    var (along, across) = isTurned ? (EnDimension.Y, EnDimension.X) : (EnDimension.X, EnDimension.Y);
    var (length, depth) = PatchSize(usual);
    var (columns, rows) = (Cut(room.Floor, along, length), Cut(room.Floor, across, depth));
    (Rows, Columns) = (rows.Count, columns.Count);

    var (columnOf, rowOf) = (IndexOf(columns), IndexOf(rows));
    var lanes = LargestPart(room, room.Floor.Where(cell => !IsInBlock(cell)).ToList());
    Lanes = lanes;
    var blocks = room.Floor.Where(IsInBlock).ToLookup(cell => (rowOf[DrawnFit.Get(cell, across)], columnOf[DrawnFit.Get(cell, along)]));
    Places = blocks.Count;
    var patches = new List<RoomPatch>();
    for (var row = 0; row < rows.Count; row++)
      for (var column = 0; column < columns.Count; column++)
      {
        var block = blocks[(row, column)].ToList();
        var around = block.SelectMany(Around).Where(lanes.Contains).Distinct().ToList();
        if (around.Count > 0) patches.Add(new RoomPatch(row, column, block, around, new FreeLine(across, MiddleOf(rows[row]))));
      }
    Patches = patches;

    var (low, high) = (rows[0].From, room.Floor.Max(cell => DrawnFit.Get(cell, across)) + 1);
    var (first, last) = (columns[0].From, room.Floor.Max(cell => DrawnFit.Get(cell, along)) + 1);
    DividerPlanes =
    [
      .. rows.Select(MiddleOf).Where(plane => plane - low >= 2 && high - plane >= 2).Select(plane => (across, plane)),
      .. columns.SelectMany(part => new[] { part.From, part.To }).Distinct()
        .Where(plane => plane - first >= 2 && last - plane >= 2).Select(plane => (along, plane)),
    ];

    bool IsInBlock(LilPoint cell) => columnOf.ContainsKey(DrawnFit.Get(cell, along)) && rowOf.ContainsKey(DrawnFit.Get(cell, across));
  }

  /// <summary>Size of a patch along its row and across it: as the usual room, but deep enough for things back to back.</summary>
  private static (int Length, int Depth) PatchSize(LilPoint usual)
  {
    var (small, large) = (Math.Min(usual.X, usual.Y), Math.Max(usual.X, usual.Y));
    return (Math.Max(large, 2), Math.Max(small + small % 2, 2));
  }

  /// <summary>
  /// Cut one side of the box around a room into parts of a size with at least one free cell between them. A side too short for two parts
  /// has one, and a free cell beside it.
  /// </summary>
  private static IReadOnlyList<(int From, int To)> Cut(IReadOnlyList<LilPoint> floor, EnDimension axis, int size)
  {
    var from = floor.Min(cell => DrawnFit.Get(cell, axis));
    var length = floor.Max(cell => DrawnFit.Get(cell, axis)) + 1 - from;
    var count = (length + 1) / (size + 1);
    if (count < 2) return [(from, from + Math.Min(size, length - 1))];

    var spare = length - count * size;
    var parts = new List<(int, int)>();
    for (var index = 0; index < count; index++)
    {
      var start = from + index * size + spare * index / (count - 1);
      parts.Add((start, start + size));
    }
    return parts;
  }

  /// <summary>The part each coordinate lies in; none for those between.</summary>
  private static Dictionary<int, int> IndexOf(IReadOnlyList<(int From, int To)> parts)
  {
    var indices = new Dictionary<int, int>();
    for (var index = 0; index < parts.Count; index++)
      for (var at = parts[index].From; at < parts[index].To; at++) indices.Add(at, index);
    return indices;
  }

  /// <summary>The middle of a part.</summary>
  private static int MiddleOf((int From, int To) part) => (part.From + part.To) / 2;

  /// <summary>The cells around a cell, over corners too.</summary>
  private static IEnumerable<LilPoint> Around(LilPoint cell)
  {
    for (var y = -1; y <= 1; y++)
      for (var x = -1; x <= 1; x++)
        if (x != 0 || y != 0) yield return new LilPoint(cell.X + x, cell.Y + y, cell.Z);
  }

  /// <summary>The largest group of cells one can walk between without leaving them; the first of several.</summary>
  /// <param name="room">The room, with its walls and what stands there.</param>
  /// <param name="cells">Some of its cells, in a fixed order.</param>
  /// <returns>The cells of the group.</returns>
  public static HashSet<LilPoint> LargestPart(LayoutRoom room, IReadOnlyList<LilPoint> cells)
  {
    var left = cells.Where(cell => !room.Held.Contains(cell)).ToHashSet();
    var largest = new HashSet<LilPoint>();
    foreach (var cell in cells)
    {
      if (!left.Remove(cell)) continue;
      var part = new HashSet<LilPoint> { cell };
      var open = new Queue<LilPoint>(part);
      while (open.Count > 0)
      {
        var at = open.Dequeue();
        foreach (var side in WallFrame.Walls)
          if (room.WallDepth(at, side) is null && left.Remove(LayoutRoom.Beside(at, side)))
          {
            part.Add(LayoutRoom.Beside(at, side));
            open.Enqueue(LayoutRoom.Beside(at, side));
          }
      }
      if (part.Count > largest.Count) largest = part;
    }
    return largest;
  }
}
