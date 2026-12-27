using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Hangs the lamps of an area: ceiling lamps spread over its floor, all alike, or one on a wall where no ceiling takes any. Some rooms have
/// many small spotlights instead of ceiling lamps, where the look has them. In a tall room lamps hang on the walls as well, since those at
/// the ceiling are too far from the floor. Deterministic for the same map and random sequence.
/// </summary>
internal static class Lighting
{
  /// <summary>Role of a ceiling lamp.</summary>
  public const string CeilingLamp = "t.lamp.ceiling";

  /// <summary>Role of a small spotlight at the ceiling, of which a room has several.</summary>
  public const string Spotlight = "t.lamp.spot";

  /// <summary>Role of a wall lamp.</summary>
  public const string WallLamp = "t.lamp.wall";

  /// <summary>
  /// Light an area: one ceiling lamp per started <see cref="Framework.RoomTuning.SquareMetersPerLamp"/> of floor, or one spotlight per
  /// started <see cref="Framework.RoomTuning.SquareMetersPerSpot"/>.
  /// </summary>
  /// <param name="planner">Planner of the area.</param>
  /// <param name="prefersSpots">Whether spotlights take the place of ceiling lamps, if the theme has any and one fits.</param>
  /// <returns>Ids of the lamps; empty when the area has no place for any, or its theme no lamp.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="planner"/> is null.</exception>
  public static IReadOnlyList<int> Place(PlacementPlanner planner, bool prefersSpots = false)
  {
    if (planner is null) throw new ArgumentNullException(nameof(planner));
    var floor = planner.Room.Floor;
    if (floor.Count == 0) return [];

    var count = (int)MathF.Ceiling(floor.Count / planner.Tuning.SquareMetersPerLamp);
    var placed = prefersSpots ? HangAll(planner, Spotlight, (int)MathF.Ceiling(floor.Count / planner.Tuning.SquareMetersPerSpot)) : [];
    if (placed.Count == 0) placed = HangAll(planner, CeilingLamp, count);
    if (planner.FreeHeight > planner.Tuning.TallHeight) return [.. placed, .. PlaceOnWalls(planner, count)];
    if (placed.Count > 0) return placed;

    var height = MathF.Min(planner.Tuning.WallLampHeight, planner.FreeHeight * 0.75f);
    return planner.HangAtFirst(planner.Choose([WallLamp]), planner.ShuffledWallSpots(), height) is { } id ? [id] : [];
  }

  /// <summary>Hang lamps of a role at the ceiling, all alike and spread over the floor.</summary>
  /// <param name="planner">Planner of the area; it has a floor.</param>
  /// <param name="role">The role.</param>
  /// <param name="count">How many are wanted; at least 1.</param>
  /// <returns>Ids of the lamps; empty when none fits, or the theme has none.</returns>
  private static IReadOnlyList<int> HangAll(PlacementPlanner planner, string role, int count)
  {
    // A flat lamp hangs in any room; what hangs down leaves room to walk below.
    var lamps = planner.Choose([role]);
    var placed = new List<int>();
    if (lamps.Count == 0) return placed;
    foreach (var point in Spread(planner.Room.Floor, count))
      if (HangFirst(planner, placed.Count == 0 ? lamps : lamps.Take(1).ToList(), point) is { } lamp)
      {
        // The first one that fits somewhere decides for the rest of the room.
        if (placed.Count == 0) lamps = [.. lamps.Where(candidate => candidate.Key == lamp.Key)];
        placed.Add(lamp.Id);
      }
    return placed;
  }

  /// <summary>Hang lamps on the walls of a tall room, each as far from the others as possible.</summary>
  private static IReadOnlyList<int> PlaceOnWalls(PlacementPlanner planner, int count)
  {
    var lamps = planner.Choose([WallLamp]).Take(1).ToList();
    var left = planner.ShuffledWallSpots().Select(spot => (Spot: spot, Distance: float.MaxValue)).ToList();
    var placed = new List<int>();
    while (lamps.Count > 0 && left.Count > 0 && placed.Count < count)
    {
      var best = 0;
      for (var index = 1; index < left.Count; index++)
        if (left[index].Distance > left[best].Distance) best = index;
      var (spot, distance) = left[best];
      if (distance < planner.Tuning.WallLampDistance) break;
      left.RemoveAt(best);
      if (planner.HangAtFirst(lamps, [spot], planner.Tuning.WallLampHeight) is not { } id) continue;
      placed.Add(id);
      for (var index = 0; index < left.Count; index++)
        left[index] = (left[index].Spot, MathF.Min(left[index].Distance, Vector2.Distance(MiddleOf(left[index].Spot), MiddleOf(spot))));
    }
    return placed;

    static Vector2 MiddleOf(WallSpot spot)
    {
      var point = WallFrame.Point(spot.Wall, WallFrame.Plane(spot.Cell, spot.Wall), spot.Along, 0f);
      return new Vector2(point.X, point.Y);
    }
  }

  /// <summary>
  /// Hang the first lamp that fits at a point of the ceiling, or as close to it as possible where something is in the way, such as a wall.
  /// </summary>
  private static (int Id, string Key)? HangFirst(PlacementPlanner planner, IReadOnlyList<ThmCandidate<ThmAsset>> lamps, (Vector2 Middle, LilPoint Cell) point)
  {
    if (HangAt(planner, lamps, point) is { } there) return there;
    var close = new LilBox(point.Cell.Move(EnDimension.X, -1).Move(EnDimension.Y, -1), new LilPoint(3, 3, 1)).Cells().Where(planner.Room.IsFloor)
      .Select(cell => (Middle: new Vector2(cell.X + 0.5f, cell.Y + 0.5f), Cell: cell)).OrderBy(other => Vector2.DistanceSquared(other.Middle, point.Middle));
    foreach (var other in close)
      if (HangAt(planner, lamps, other) is { } lamp) return lamp;
    return null;
  }

  /// <summary>Hang the first lamp that fits exactly at a point of the ceiling.</summary>
  private static (int Id, string Key)? HangAt(PlacementPlanner planner, IReadOnlyList<ThmCandidate<ThmAsset>> lamps, (Vector2 Middle, LilPoint Cell) point)
  {
    var top = planner.TopCell(point.Cell);
    foreach (var lamp in lamps)
    {
      var isFlat = (lamp.Entry.Occupancy & EnOccupancy.Body) == 0;
      if (!isFlat && top.Z + 1 - point.Cell.Z + lamp.Entry.Box!.Min.Z < planner.Tuning.LampClearHeight) continue;
      var spec = new LilEntitySpec
      {
        Kind = EnEntityKind.Prop, Position = new Vector3(point.Middle, top.Z + 1), Anchor = top, Mount = EnMount.Ceiling,
      };
      if (planner.Add(lamp.Key, spec) is { } id) return (id, lamp.Key);
    }
    return null;
  }

  /// <summary>
  /// Points spread evenly over a floor: the middles of equal parts of its box, as square as possible. A point beside the floor of an odd
  /// room moves to the middle of the nearest cell.
  /// </summary>
  /// <param name="floor">The floor cells; at least one.</param>
  /// <param name="count">How many points are wanted; at least 1. There may be a few more, never more than cells.</param>
  /// <returns>The points, each with a floor cell it lies in or on the border of.</returns>
  public static IReadOnlyList<(Vector2 Middle, LilPoint Cell)> Spread(IReadOnlyList<LilPoint> floor, int count)
  {
    var (minX, minY) = (floor.Min(cell => cell.X), floor.Min(cell => cell.Y));
    var (sizeX, sizeY) = (floor.Max(cell => cell.X) + 1 - minX, floor.Max(cell => cell.Y) + 1 - minY);
    var columns = Math.Clamp((int)MathF.Round(MathF.Sqrt(count * sizeX / (float)sizeY)), 1, sizeX);
    var rows = Math.Clamp((count + columns - 1) / columns, 1, sizeY);
    var points = new List<(Vector2, LilPoint)>();
    for (var row = 0; row < rows; row++)
      for (var column = 0; column < columns; column++)
      {
        var middle = new Vector2(minX + sizeX * (column + 0.5f) / columns, minY + sizeY * (row + 0.5f) / rows);
        var cell = NearestCell(floor, middle);
        var isInside = middle.X >= cell.X && middle.X <= cell.X + 1 && middle.Y >= cell.Y && middle.Y <= cell.Y + 1;
        points.Add((isInside ? middle : new Vector2(cell.X + 0.5f, cell.Y + 0.5f), cell));
      }
    return points.Distinct().ToList();
  }

  /// <summary>The floor cell whose middle is the nearest to a point; the first of several.</summary>
  private static LilPoint NearestCell(IReadOnlyList<LilPoint> floor, Vector2 point)
  {
    var (nearest, least) = (floor[0], float.MaxValue);
    foreach (var cell in floor)
    {
      var distance = Vector2.DistanceSquared(new Vector2(cell.X + 0.5f, cell.Y + 0.5f), point);
      if (distance < least) (nearest, least) = (cell, distance);
    }
    return nearest;
  }
}
