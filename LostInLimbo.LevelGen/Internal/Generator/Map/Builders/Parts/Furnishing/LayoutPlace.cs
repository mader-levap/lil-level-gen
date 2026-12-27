using System;
using System.Collections.Generic;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// One place for an item against a wall, or on a line in the room as if one were there. Its logical box has its back on the wall's plane;
/// its drawn box stands off the wall by half the wall's thickness, as the map will draw it.
/// </summary>
internal sealed class LayoutPlace
{
  /// <summary>The item.</summary>
  public LayoutItem Item { get; }

  /// <summary>Side of its cells the wall is on.</summary>
  public EnMount Wall { get; }

  /// <summary>Its pivot, on the floor's plane, meters.</summary>
  public Vector3 Position { get; }

  /// <summary>Its turn: its front faces away from the wall.</summary>
  public Quaternion Rotation => WallFrame.Rotation(Wall);

  /// <summary>The cell of its middle.</summary>
  public LilPoint Anchor { get; }

  /// <summary>Whether it stands at an end of its wall.</summary>
  public bool IsInCorner { get; }

  /// <summary>Whether there is no wall behind it.</summary>
  public bool IsFree { get; init; }

  /// <summary>The floor cells its logical box covers.</summary>
  public IReadOnlyList<LilPoint> Cells { get; }

  /// <summary>The floor cells it keeps clear.</summary>
  public IReadOnlyList<LilPoint> Front { get; }

  /// <summary>The boxes it keeps clear, seen from above, meters. They stay where they are when the wall moves the item.</summary>
  private readonly List<(Vector2 Min, Vector2 Max)> _kept = [];

  /// <summary>Where it is drawn, seen from above, meters.</summary>
  public (Vector2 Min, Vector2 Max) Drawn { get; }

  /// <summary>
  /// The space it takes from other items, seen from above, meters: its map collision box where it is drawn. Their heights don't count
  /// here, so two items may be kept apart that the map would take.
  /// </summary>
  private readonly (Vector2 Min, Vector2 Max) _taken;

  /// <summary>Put an item against a wall.</summary>
  /// <param name="item">The item.</param>
  /// <param name="wall">Side of the cells the wall is on.</param>
  /// <param name="plane">The wall's plane, a coordinate along its axis.</param>
  /// <param name="floor">The floor's plane.</param>
  /// <param name="from">Where the item starts along the wall, meters.</param>
  /// <param name="wallDepth">How far the wall reaches into the room from its plane, meters.</param>
  /// <param name="isInCorner">Whether the wall ends there.</param>
  public LayoutPlace(LayoutItem item, EnMount wall, int plane, int floor, float from, float wallDepth, bool isInCorner)
  {
    (Item, Wall, IsInCorner) = (item, wall, isInCorner);
    var inward = -DrawnFit.Outward(wall);
    var middle = WallFrame.Point(wall, plane, from + item.Width / 2, floor) + inward * (item.Depth / 2);
    var localMiddle = (item.BoxMin + item.BoxMax) / 2;
    Position = middle - WallFrame.Turn(wall, localMiddle with { Z = 0 });
    var (min, max) = World(item.BoxMin, item.BoxMax);
    Cells = CellsOf(min, max, floor);
    Anchor = new LilPoint((int)MathF.Floor(middle.X), (int)MathF.Floor(middle.Y), floor);
    Drawn = (min + ToPlane(inward) * wallDepth, max + ToPlane(inward) * wallDepth);

    var (takenMin, takenMax) = World(item.MapCollisionMin, item.MapCollisionMax);
    _taken = (takenMin + ToPlane(inward) * wallDepth, takenMax + ToPlane(inward) * wallDepth);

    var front = new List<LilPoint>();
    foreach (var clearance in item.Clearances)
    {
      var (clearMin, clearMax) = World(clearance.Min, clearance.Max);
      _kept.Add((clearMin, clearMax));
      foreach (var cell in CellsOf(clearMin, clearMax, floor))
        if (!front.Contains(cell)) front.Add(cell);
    }
    Front = front;

    (Vector2 Min, Vector2 Max) World(Vector3 boxMin, Vector3 boxMax)
    {
      var (a, b) = (Position + WallFrame.Turn(wall, boxMin), Position + WallFrame.Turn(wall, boxMax));
      return (Vector2.Min(ToPlane(a), ToPlane(b)), Vector2.Max(ToPlane(a), ToPlane(b)));
    }
  }

  /// <summary>
  /// Whether two items can stand beside each other: the spaces they take don't overlap, and neither stands in what the other keeps clear.
  /// </summary>
  /// <param name="other">The other place.</param>
  /// <returns>True when both fit.</returns>
  public bool FitsBeside(LayoutPlace other) => !Overlaps(_taken, other._taken) && !StandsInFrontOf(other) && !other.StandsInFrontOf(this);

  /// <summary>
  /// Whether it stands in a cell another one keeps clear, or is drawn into the box kept clear there. The map judges what is drawn
  /// outside its own cells by the box too.
  /// </summary>
  private bool StandsInFrontOf(LayoutPlace other)
  {
    foreach (var cell in other.Front)
      if (LayoutRoom.Contains(Cells, cell)) return true;
    foreach (var kept in other._kept)
      if (Overlaps(Drawn, kept)) return true;
    return false;
  }

  /// <summary>Whether two boxes seen from above overlap by more than the position epsilon.</summary>
  /// <param name="a">One box, meters.</param>
  /// <param name="b">The other box.</param>
  /// <returns>True when they do.</returns>
  public static bool Overlaps((Vector2 Min, Vector2 Max) a, (Vector2 Min, Vector2 Max) b)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    return a.Min.X < b.Max.X - epsilon && b.Min.X < a.Max.X - epsilon && a.Min.Y < b.Max.Y - epsilon && b.Min.Y < a.Max.Y - epsilon;
  }

  /// <summary>The cells a box seen from above covers.</summary>
  private static IReadOnlyList<LilPoint> CellsOf(Vector2 min, Vector2 max, int floor)
  {
    const float epsilon = MapTolerances.PositionEpsilon;
    var cells = new List<LilPoint>();
    for (var y = (int)MathF.Floor(min.Y + epsilon); y < max.Y - epsilon; y++)
      for (var x = (int)MathF.Floor(min.X + epsilon); x < max.X - epsilon; x++)
        cells.Add(new LilPoint(x, y, floor));
    return cells;
  }

  /// <summary>A point seen from above.</summary>
  private static Vector2 ToPlane(Vector3 point) => new(point.X, point.Y);
}
