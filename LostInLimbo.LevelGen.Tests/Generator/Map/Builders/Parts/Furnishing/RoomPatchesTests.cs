using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="RoomPatches"/>.</summary>
public sealed class RoomPatchesTests
{
  /// <summary>Usual size of a bathroom.</summary>
  private static readonly LilPoint Usual = new(2, 3, 3);

  /// <summary>The cells of a box.</summary>
  private static LilPoint[] Box(int sizeX, int sizeY) => new LilBox(default, new LilPoint(sizeX, sizeY, 1)).Cells().ToArray();

  /// <summary>A room of some cells with walls around them.</summary>
  private static LayoutRoom Room(IReadOnlyList<LilPoint> floor) =>
    new(floor, (cell, side) => floor.Contains(LayoutRoom.Beside(cell, side)) ? null : 0.1f, []);

  /// <summary>Assert what holds for every room: every cell has one use, the lanes are joined, and every patch touches them.</summary>
  private static void AssertSound(LayoutRoom room, RoomPatches grid, string what)
  {
    var blocks = grid.Patches.SelectMany(patch => patch.Block).ToList();
    Assert.True(blocks.Count == blocks.Distinct().Count(), $"{what}: a cell lies in two patches.");
    Assert.All(blocks, cell => Assert.True(room.IsFloor(cell) && !grid.Lanes.Contains(cell), $"{what}: {cell}."));
    Assert.Equal(grid.Lanes.Count, RoomPatches.LargestPart(room, [.. grid.Lanes]).Count);
    foreach (var patch in grid.Patches)
    {
      Assert.NotEmpty(patch.Lanes);
      Assert.All(patch.Lanes, lane => Assert.Contains(lane, grid.Lanes));
      Assert.All(patch.Lanes, lane => Assert.Contains(patch.Block, cell => Math.Abs(cell.X - lane.X) <= 1 && Math.Abs(cell.Y - lane.Y) <= 1));
    }
    Assert.Equal(grid.Patches.OrderBy(patch => patch.Row).ThenBy(patch => patch.Column), grid.Patches);
  }

  [Fact]
  public void Boxes_AreCutIntoRows_WithLanesBetween()
  {
    foreach (var isTurned in new[] { false, true })
      for (var x = 1; x <= 14; x++)
        for (var y = 1; y <= 14; y++)
        {
          // Act: Cut a box.
          var room = Room(Box(x, y));
          var grid = new RoomPatches(room, Usual, isTurned);

          // Assert: Sound; every cell is used, and as many patches as fit are there.
          AssertSound(room, grid, $"{x} x {y}, turned {isTurned}");
          if (x < 2 || y < 2) continue;
          Assert.Equal(x * y, grid.Lanes.Count + grid.Patches.Sum(patch => patch.Block.Count));
          var (along, across) = isTurned ? (y, x) : (x, y);
          Assert.Equal((Math.Max(1, (along + 1) / 4), Math.Max(1, (across + 1) / 3)), (grid.Columns, grid.Rows));
          Assert.Equal(grid.Rows * grid.Columns, grid.Patches.Count);
          if (along >= 7 && across >= 5) Assert.All(grid.Patches, patch => Assert.Equal(6, patch.Block.Count));
        }
  }

  [Fact]
  public void Places_DontDependOnWhatStandsInTheRoom()
  {
    // Arrange: A room with six patches, whose lanes are all taken.
    var room = Room(Box(8, 8));
    var before = new RoomPatches(room, Usual, false);
    room.Held.UnionWith(before.Lanes);

    // Act: Cut it again.
    var after = new RoomPatches(room, Usual, false);

    // Assert: No patch can be reached any more, but the places are the same.
    Assert.Equal((6, 6), (before.Patches.Count, before.Places));
    Assert.Equal((0, 6), (after.Patches.Count, after.Places));
  }

  [Fact]
  public void Boxes_HavePatchesAtAllWalls_AndAMiddleLineThroughEach()
  {
    // Act: Rows along X.
    var grid = new RoomPatches(Room(Box(12, 9)), Usual, false);

    // Assert: The outer patches touch the walls; the line cuts each into two halves.
    Assert.Equal((0, 11), (grid.Patches.Min(patch => patch.Block.Min(cell => cell.X)), grid.Patches.Max(patch => patch.Block.Max(cell => cell.X))));
    Assert.Equal((0, 8), (grid.Patches.Min(patch => patch.Block.Min(cell => cell.Y)), grid.Patches.Max(patch => patch.Block.Max(cell => cell.Y))));
    foreach (var patch in grid.Patches)
    {
      Assert.Equal(EnDimension.Y, patch.Middle.Axis);
      Assert.Equal(3, patch.Block.Count(cell => cell.Y < patch.Middle.Plane));
    }
  }

  [Fact]
  public void DividerPlanes_KeepAwayFromParallelWalls()
  {
    // Act: A room of 12 x 8, rows along X at Y 0-1, 3-4 and 6-7.
    var grid = new RoomPatches(Room(Box(12, 8)), Usual, false);

    // Assert: The middle of the inner row, and ends of patches; none within a cell of a wall.
    Assert.Equal([(EnDimension.Y, 4)], grid.DividerPlanes.Where(plane => plane.Axis == EnDimension.Y));
    Assert.All(grid.DividerPlanes.Where(plane => plane.Axis == EnDimension.X), plane => Assert.InRange(plane.Plane, 2, 10));
    Assert.Contains(grid.DividerPlanes, plane => plane.Axis == EnDimension.X);

    // Act/Assert: Nor in a room only 4 cells wide, whose single patch per row ends a cell before the wall.
    Assert.DoesNotContain(new RoomPatches(Room(Box(4, 16)), Usual, false).DividerPlanes, plane => plane.Axis == EnDimension.X);
  }

  [Theory]
  [InlineData(1, 2, 2, 2)]
  [InlineData(2, 3, 3, 2)]
  [InlineData(4, 3, 4, 4)]
  [InlineData(5, 4, 5, 4)]
  public void Patches_AreOfTheUsualSize_DeepEnoughForTwoRows(int usualX, int usualY, int length, int depth)
  {
    // Act/Assert: Every patch of a room with space for several.
    var grid = new RoomPatches(Room(Box(20, 20)), new LilPoint(usualX, usualY, 3), false);
    Assert.All(grid.Patches, patch => Assert.Equal((length, depth),
      (patch.Block.Select(cell => cell.X).Distinct().Count(), patch.Block.Select(cell => cell.Y).Distinct().Count())));
  }

  [Fact]
  public void OddShapes_HaveSoundPatches()
  {
    // Arrange: An L, a U, a room with pillars, and two rooms joined by a corridor one cell wide.
    var shapes = new Dictionary<string, LilPoint[]>
    {
      ["L"] = [.. Box(12, 12).Where(cell => cell.X < 5 || cell.Y < 5)],
      ["U"] = [.. Box(12, 9).Where(cell => cell.X is < 4 or > 7 || cell.Y < 3)],
      ["pillars"] = [.. Box(12, 12).Where(cell => cell.X % 5 != 3 || cell.Y % 5 != 3)],
      ["two halls"] = [.. Box(17, 7).Where(cell => cell.X is < 7 or > 9 || cell.Y == 3)],
    };
    foreach (var (name, floor) in shapes)
      foreach (var isTurned in new[] { false, true })
      {
        // Act/Assert: Cut it.
        var room = Room(floor);
        var grid = new RoomPatches(room, Usual, isTurned);
        AssertSound(room, grid, $"{name}, turned {isTurned}");
        Assert.True(grid.Patches.Count > 2, $"{name}: {grid.Patches.Count} patches.");
      }
  }

  [Fact]
  public void LanesCutOff_DoNotCount()
  {
    // Arrange: Things all across the room at X = 8.
    var room = Room(Box(20, 8));
    foreach (var cell in room.Floor.Where(cell => cell.X == 8)) room.Held.Add(cell);

    // Act: Cut it.
    var grid = new RoomPatches(room, Usual, false);

    // Assert: Lanes on the larger side only, so nothing is placed where nobody might get to.
    AssertSound(room, grid, "cut off");
    Assert.All(grid.Lanes, cell => Assert.True(cell.X > 8, $"{cell}."));
    Assert.DoesNotContain(grid.Patches, patch => patch.Block.All(cell => cell.X < 7));
  }

  [Fact]
  public void LanesBehindAWall_DoNotCount()
  {
    // Act: Cut a room with a wall all across it at X = 8.
    var floor = Box(20, 8);
    var room = new LayoutRoom(floor, (cell, side) => !floor.Contains(LayoutRoom.Beside(cell, side))
      || (cell.X == 8 && side == EnMount.XMinus) || (cell.X == 7 && side == EnMount.XPlus) ? 0.1f : null, []);
    var grid = new RoomPatches(room, Usual, false);

    // Assert: Only those on the larger side.
    AssertSound(room, grid, "walled off");
    Assert.All(grid.Lanes, cell => Assert.True(cell.X >= 8, $"{cell}."));
  }

  [Fact]
  public void NoFloorOrNoRoomForLanes_GivesNoPatches()
  {
    // Act/Assert: No floor; a strip one cell wide.
    Assert.Empty(new RoomPatches(Room([]), Usual, false).Patches);
    Assert.Empty(new RoomPatches(Room(Box(1, 40)), Usual, false).Patches);
    Assert.Throws<ArgumentNullException>(() => new RoomPatches(null!, Usual, false));
  }
}
