using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;

/// <summary>
/// Puts up dividing walls inside a large room: straight ones, most of them starting at a wall of the room, some of them lower than it. They
/// never part the floor or its lanes. Deterministic for the same map and random sequence.
/// </summary>
internal static class DividerWriter
{
  /// <summary>A straight stretch across the floor where a wall may stand.</summary>
  /// <param name="Axis">The axis across the wall.</param>
  /// <param name="Plane">Its coordinate along that axis.</param>
  /// <param name="Cells">The cells on its high side, one after the other.</param>
  private sealed record Stretch(EnDimension Axis, int Plane, IReadOnlyList<LilPoint> Cells);

  /// <summary>Write the walls. Themes without a boundary type for inner walls get none.</summary>
  /// <param name="planner">Planner of the room; it doesn't know the new walls afterwards.</param>
  /// <param name="patches">The patches of the room, which name good places; null for a room without any, where every line will do that isn't
  /// close to a parallel wall.</param>
  /// <param name="random">Draws places, lengths and heights.</param>
  /// <returns>The walls, as rects of faces.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> or <paramref name="random"/> is null.</exception>
  public static IReadOnlyList<LilFaceRect> Write(PlacementPlanner planner, RoomPatches? patches, SeededRandom random)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    if (random is null) throw new ArgumentNullException(nameof(random));
    var (path, tuning, context) = (planner.Brief.Path, planner.Tuning.Large, planner.Context);
    if (ThemeBorders.BorderBoundaryType(path, path, EnBoundaryRole.InteriorWall) is not { } key) return [];

    var walls = new List<LilFaceRect>();
    var added = new HashSet<LilFaceRef>();
    HashSet<LilPoint> lanes = patches is null ? [] : [.. patches.Lanes];
    var stretches = StretchesOf(planner, patches?.DividerPlanes ?? AllPlanes(planner.Room));
    random.Shuffle(stretches);
    var type = CatalogEntries.AddBoundaryType(context.Editor, context.Catalog, key);
    var wanted = (planner.Room.Floor.Count + tuning.CellsPerDivider - 1) / tuning.CellsPerDivider;
    foreach (var stretch in stretches)
    {
      if (walls.Count == wanted) break;
      var longest = Math.Max(tuning.LeastDividerLength, (int)(stretch.Cells.Count * tuning.LongestDivider));
      var length = random.NextIntInclusive(tuning.LeastDividerLength, longest);
      var starts = random.NextBool(tuning.AttachedChance) ? AttachedStarts(planner, stretch, length) : LooseStarts(stretch, length);
      if (starts.Count == 0) continue;
      var (start, step) = random.Pick(starts);

      for (; length >= tuning.LeastDividerLength; length--)
      {
        var cells = Enumerable.Range(0, length).Select(index => stretch.Cells[start + index * step]).ToList();
        var trial = cells.Select(cell => new LilFaceRef(cell, stretch.Axis)).ToList();
        if (!StaysWhole(planner.Room, lanes, added, trial)) continue;
        added.UnionWith(trial);
        walls.Add(WriteWall(planner, stretch, cells, type, random));
        break;
      }
    }
    return walls;
  }

  #region Places

  /// <summary>All lines across the box around a room that leave at least two cells on both sides.</summary>
  private static IReadOnlyList<(EnDimension Axis, int Plane)> AllPlanes(LayoutRoom room)
  {
    var planes = new List<(EnDimension, int)>();
    if (room.Floor.Count == 0) return planes;
    foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
    {
      var last = room.Floor.Max(cell => DrawnFit.Get(cell, axis)) - 1;
      for (var plane = room.Floor.Min(cell => DrawnFit.Get(cell, axis)) + 2; plane <= last; plane++) planes.Add((axis, plane));
    }
    return planes;
  }

  /// <summary>All stretches along the good lines of a room, cut where something is in the way.</summary>
  private static List<Stretch> StretchesOf(PlacementPlanner planner, IReadOnlyList<(EnDimension Axis, int Plane)> planes)
  {
    var room = planner.Room;
    var holders = HoldersOf(planner);
    var stretches = new List<Stretch>();
    foreach (var (axis, plane) in planes)
    {
      var along = axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
      var cells = new List<LilPoint>();
      foreach (var cell in room.Floor.Where(cell => DrawnFit.Get(cell, axis) == plane).OrderBy(cell => cell.Z).ThenBy(cell => DrawnFit.Get(cell, along)))
      {
        if (cells.Count > 0 && (cell != cells[^1].Move(along, 1) || room.WallDepth(cell, Low(along)) is not null
          || room.WallDepth(cell.Move(axis, -1), Low(along)) is not null)) Close();
        if (IsOpen(cell, axis)) cells.Add(cell);
        else Close();
      }
      Close();

      void Close()
      {
        if (cells.Count >= planner.Tuning.Large.LeastDividerLength) stretches.Add(new Stretch(axis, plane, [.. cells]));
        cells.Clear();
      }
    }
    return stretches;

    // Floor on both sides, no wall yet, and nothing that lies across.
    bool IsOpen(LilPoint cell, EnDimension axis)
    {
      var beside = cell.Move(axis, -1);
      return room.IsFloor(beside) && room.WallDepth(cell, Low(axis)) is null && !room.Held.Contains(cell) && !room.Held.Contains(beside)
        && !(holders.TryGetValue(cell, out var here) && holders.TryGetValue(beside, out var there) && here.Overlaps(there));
    }
  }

  /// <summary>What covers each floor cell of the room, such as the space a door keeps clear.</summary>
  private static Dictionary<LilPoint, HashSet<int>> HoldersOf(PlacementPlanner planner)
  {
    var holders = new Dictionary<LilPoint, HashSet<int>>();
    foreach (var entity in planner.LiveEntities())
      foreach (var cell in planner.FloorCellsOf(entity))
      {
        if (!holders.TryGetValue(cell, out var ids)) holders.Add(cell, ids = []);
        ids.Add(entity.Id);
      }
    return holders;
  }

  /// <summary>Where a wall of a length can start at a wall of the room, with the direction it goes on.</summary>
  private static IReadOnlyList<(int Start, int Step)> AttachedStarts(PlacementPlanner planner, Stretch stretch, int length)
  {
    var starts = new List<(int, int)>();
    // At least one cell stays open at the other end.
    if (length >= stretch.Cells.Count) return starts;
    var along = stretch.Axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
    if (IsWhole(stretch.Cells[0], Low(along))) starts.Add((0, 1));
    if (IsWhole(stretch.Cells[^1], High(along))) starts.Add((stretch.Cells.Count - 1, -1));
    return starts;

    // A wall on both sides of the line, without a door or window up to the ceiling.
    bool IsWhole(LilPoint cell, EnMount side)
    {
      var space = planner.Context.Map.Spaces[planner.SpaceId - 1];
      foreach (var at in new[] { cell, cell.Move(stretch.Axis, -1) })
      {
        if (planner.Room.WallDepth(at, side) is null) return false;
        for (var z = at.Z; z <= planner.TopCell(at).Z; z++)
          if (space.GetFace(FaceAddressing.FaceOf(at with { Z = z }, side).Face).Opening != 0) return false;
      }
      return true;
    }
  }

  /// <summary>Where a wall of a length can stand alone, with a free cell at both ends.</summary>
  private static IReadOnlyList<(int Start, int Step)> LooseStarts(Stretch stretch, int length) =>
    Enumerable.Range(1, Math.Max(0, stretch.Cells.Count - length - 1)).Select(start => (start, 1)).ToArray();

  /// <summary>
  /// Whether one more wall parts neither the floor nor its lanes: all cells along both of its sides have to stay joined. Going from its
  /// last cell, each is joined to one before it by a short way if at all, so this rarely looks at the whole room.
  /// </summary>
  private static bool StaysWhole(LayoutRoom room, HashSet<LilPoint> lanes, HashSet<LilFaceRef> added, IReadOnlyList<LilFaceRef> trial)
  {
    var walls = trial.ToHashSet();
    var sides = trial.Reverse().Select(wall => (Cell: wall.Cell, Beside: wall.Cell.Move(wall.Axis, -1))).ToList();
    return IsWhole(at => room.IsFloor(at) && !room.Held.Contains(at)) && IsWhole(lanes.Contains);

    bool IsWhole(Func<LilPoint, bool> isFree)
    {
      var (lastCell, lastBeside) = ((LilPoint?)null, (LilPoint?)null);
      foreach (var (cell, beside) in sides)
      {
        var (hasCell, hasBeside) = (isFree(cell), isFree(beside));
        if (hasCell && (lastCell ?? lastBeside) is { } nearCell && !IsJoined(nearCell, cell, isFree)) return false;
        if (hasCell) lastCell = cell;
        if (hasBeside && (lastBeside ?? lastCell) is { } nearBeside && !IsJoined(nearBeside, beside, isFree)) return false;
        if (hasBeside) lastBeside = beside;
      }
      return true;
    }

    // From both ends in turn, so where there is no way the search ends with the smaller side.
    bool IsJoined(LilPoint from, LilPoint to, Func<LilPoint, bool> isFree)
    {
      if (from == to) return true;
      var (seen, seenThere) = (new HashSet<LilPoint> { from }, new HashSet<LilPoint> { to });
      var (open, openThere) = (new Queue<LilPoint>(seen), new Queue<LilPoint>(seenThere));
      while (open.Count > 0)
      {
        var at = open.Dequeue();
        foreach (var side in WallFrame.Walls)
        {
          var next = LayoutRoom.Beside(at, side);
          if (room.WallDepth(at, side) is not null || !isFree(next) || seen.Contains(next)) continue;
          if (FaceAddressing.FaceOf(at, side).Face is var face && (added.Contains(face) || walls.Contains(face))) continue;
          if (seenThere.Contains(next)) return true;
          seen.Add(next);
          open.Enqueue(next);
        }
        (seen, seenThere, open, openThere) = (seenThere, seen, openThere, open);
      }
      return false;
    }
  }

  #endregion

  /// <summary>Write one wall, up to the ceiling or lower.</summary>
  private static LilFaceRect WriteWall(PlacementPlanner planner, Stretch stretch, IReadOnlyList<LilPoint> cells, ushort type, SeededRandom random)
  {
    var tuning = planner.Tuning.Large;
    var isX = stretch.Axis == EnDimension.X;
    var floor = cells[0].Z;
    // Where the ceiling differs, the lowest one counts.
    var height = cells.Min(cell => Math.Min(planner.TopCell(cell).Z, planner.TopCell(cell.Move(stretch.Axis, -1)).Z)) + 1 - floor;
    var (least, most) = (tuning.LowDividerHeight.Least, Math.Min(tuning.LowDividerHeight.Most, height - 1));
    if (!random.NextBool(tuning.FullHeightChance) && most >= least) height = random.NextIntInclusive(least, most);

    var from = cells.Min(cell => isX ? cell.Y : cell.X);
    var wall = new LilFaceRect(stretch.Axis, stretch.Plane, from, floor, cells.Count, height);
    planner.Editor.FillFaces(planner.SpaceId, wall, new LilFace(type, 0, 0, 0));
    return wall;
  }

  /// <summary>The low side of a cell along an axis.</summary>
  private static EnMount Low(EnDimension axis) => axis == EnDimension.X ? EnMount.XMinus : EnMount.YMinus;

  /// <summary>The high side of a cell along an axis.</summary>
  private static EnMount High(EnDimension axis) => axis == EnDimension.X ? EnMount.XPlus : EnMount.YPlus;
}
