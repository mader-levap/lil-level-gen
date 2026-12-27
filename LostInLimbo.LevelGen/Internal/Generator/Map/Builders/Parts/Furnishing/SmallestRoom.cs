using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

/// <summary>
/// Works out how small a room may be and still hold its fixtures, with the same search that later furnishes it. Pure.
/// </summary>
internal static class SmallestRoom
{
  /// <summary>
  /// How far the walls reach into the room, meters: half of a thick outer wall on two sides that meet in a corner, half of an inner wall on
  /// the others. A normal room has no outer walls on opposite sides.
  /// </summary>
  private const float OuterDepth = 0.15f, InnerDepth = 0.06f;

  /// <summary>
  /// The smallest box that holds all fixtures with one door, wherever the door is: the one with the least floor, and of those the
  /// squarest.
  /// </summary>
  /// <param name="fixtures">The fixtures; for each what it may be.</param>
  /// <param name="tuning">Tuning of the room's builder.</param>
  /// <returns>Its size in cells, X not larger than Y; null when a fixture can't be anything, or no box up to the largest tried is enough.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static LilPoint? Of(IReadOnlyList<IReadOnlyList<LayoutItem>> fixtures, RoomTuning tuning)
  {
    if (fixtures is null) throw new ArgumentNullException(nameof(fixtures));
    if (tuning is null) throw new ArgumentNullException(nameof(tuning));
    if (fixtures.Any(choice => choice.Count == 0)) return null;

    // The small ones first: only whether everything fits matters here.
    var choices = fixtures.Select(choice => (IReadOnlyList<LayoutItem>)choice.OrderBy(item => item.Width * item.Depth).ToList()).ToList();
    var largest = tuning.LargestSmallest;
    var sizes = from x in Enumerable.Range(1, largest.X) from y in Enumerable.Range(x, Math.Max(0, largest.Y - x + 1)) orderby x * y, y - x select (x, y);
    foreach (var (x, y) in sizes)
      if (HoldsAll(x, y, choices, tuning)) return new LilPoint(x, y, largest.Z);
    return null;
  }

  /// <summary>Whether a box holds everything with the door at any of its cells next to a wall.</summary>
  private static bool HoldsAll(int sizeX, int sizeY, IReadOnlyList<IReadOnlyList<LayoutItem>> fixtures, RoomTuning tuning)
  {
    var floor = new LilBox(default, new LilPoint(sizeX, sizeY, 1)).Cells().ToArray();
    foreach (var door in floor.Where(cell => WallFrame.Walls.Any(side => DepthAt(cell, side) is not null)))
      if (new FixtureLayout(new LayoutRoom(floor, DepthAt, [door]), tuning.LayoutTries).Find(fixtures).Contains(null)) return false;
    return true;

    float? DepthAt(LilPoint cell, EnMount side)
    {
      var next = LayoutRoom.Beside(cell, side);
      if (next.X < 0 || next.Y < 0) return OuterDepth;
      return next.X >= sizeX || next.Y >= sizeY ? InnerDepth : null;
    }
  }
}
