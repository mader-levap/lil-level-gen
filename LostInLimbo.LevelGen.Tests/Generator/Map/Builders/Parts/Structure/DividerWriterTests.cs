using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Structure;

/// <summary>Tests <see cref="DividerWriter"/> in empty rooms of home.</summary>
public sealed class DividerWriterTests
{
  /// <summary>Seeds per case.</summary>
  private const int Seeds = 15;

  /// <summary>Usual size the patches follow.</summary>
  private static readonly LilPoint Usual = new(2, 3, 3);

  /// <summary>Divide a room; the result is realized and must be sound.</summary>
  private static (RoomRun Run, IReadOnlyList<LilFaceRect> Walls, int Whole, int Divided) Divide(LilPoint size, long seed, LargeRoomTuning? tuning = null)
  {
    IReadOnlyList<LilFaceRect> walls = [];
    var (whole, divided) = (0, 0);
    var run = RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.Large, planner =>
    {
      whole = RoomPatches.LargestPart(planner.Room, planner.Room.Floor).Count;
      walls = DividerWriter.Write(planner, new RoomPatches(planner.Room, Usual, seed % 2 == 0), new SeededRandom(seed));
      var after = new PlacementPlanner(planner.Context, planner.Brief, planner.Tuning).Room;
      divided = RoomPatches.LargestPart(after, after.Floor).Count;
      var grid = new RoomPatches(after, Usual, seed % 2 == 0);
      Assert.Equal(new RoomPatches(planner.Room, Usual, seed % 2 == 0).Lanes.Count, grid.Lanes.Count);
    }, RoomTuning.Default with { Large = tuning ?? new LargeRoomTuning() }), size, seed).AssertSound($"{size}, seed {seed}");
    return (run, walls, whole, divided);
  }

  /// <summary>Whether an end of a wall touches a wall of the room.</summary>
  private static bool IsAttached(LilFaceRect wall, LilPoint size) => wall.MinU == 0 || wall.MaxU == (wall.Axis == EnDimension.X ? size.Y : size.X);

  [Fact]
  public void Write_KeepsTheFloorInOnePiece()
  {
    foreach (var size in new LilPoint[] { new(6, 6, 3), new(5, 20, 3), new(12, 9, 3), new(16, 16, 4), new(26, 3, 3) })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Divide a room.
        var (run, walls, whole, divided) = Divide(size, seed);

        // Assert: No part is cut off, and there are no more walls than asked for, each long enough and not all across.
        Assert.Equal(whole, divided);
        Assert.True(walls.Count <= (size.X * size.Y + 29) / 30, $"{size}, seed {seed}: {walls.Count} walls.");
        foreach (var wall in walls)
        {
          var across = wall.Axis == EnDimension.X ? size.Y : size.X;
          Assert.True(wall.SizeU >= 2 && wall.SizeU <= Math.Max(2, across * 0.6f), $"{size}, seed {seed}: {wall}.");
          foreach (var cell in wall.GetCells(EnFaceSide.B).Cells())
            Assert.Equal("wall.partition", run.Map.Strings[run.Map.BoundaryTypes[run.Map.Spaces[0].GetFace(new LilFaceRef(cell, wall.Axis)).BoundaryType].Key]);
        }
      }
  }

  [Fact]
  public void Write_WithoutPatches_DividesSmallRoomsToo()
  {
    var cases = new (LilPoint Size, bool HasPlace)[]
    {
      (new(4, 4, 3), true), (new(3, 5, 3), true), (new(4, 7, 3), true), (new(5, 5, 2), true), (new(3, 3, 3), false), (new(1, 9, 3), false),
    };
    foreach (var (size, hasPlace) in cases)
    {
      var count = 0;
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Divide a room that isn't cut into patches.
        IReadOnlyList<LilFaceRect> walls = [];
        RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.Large, planner =>
        {
          walls = DividerWriter.Write(planner, null, new SeededRandom(seed));
          var after = new PlacementPlanner(planner.Context, planner.Brief, planner.Tuning).Room;

          // Assert: The floor stays in one piece.
          Assert.Equal(after.Floor.Count, RoomPatches.LargestPart(after, after.Floor).Count);
        }), size, seed).AssertSound($"{size}, seed {seed}");

        // Assert: One wall at most, two cells or more from the walls beside it.
        Assert.True(walls.Count <= 1, $"{size}, seed {seed}: {walls.Count} walls.");
        count += walls.Count;
        foreach (var wall in walls)
          Assert.InRange(wall.Plane, 2, (wall.Axis == EnDimension.X ? size.X : size.Y) - 2);
      }

      // Assert: Most rooms with a place for one have it.
      Assert.True(hasPlace ? count > Seeds / 2 : count == 0, $"{size}: {count} walls in {Seeds} rooms.");
    }
  }

  [Fact]
  public void Write_GivesAllKindsOfWalls_NoneAtADoorOrWindow()
  {
    var (count, attached, full) = (0, 0, 0);
    var size = new LilPoint(14, 12, 4);
    for (var seed = 0; seed < 4 * Seeds; seed++)
    {
      // Act: Divide a room 4 cells high.
      var (run, walls, _, _) = Divide(size, seed);
      foreach (var wall in walls)
      {
        count++;
        Assert.Equal(0, wall.MinV);
        Assert.True(wall.SizeV is 2 or 3 or 4, $"Seed {seed}: {wall.SizeV} cells high.");
        if (wall.SizeV == 4) full++;
        if (!IsAttached(wall, size)) continue;
        attached++;

        // Assert: No opening in the wall it starts at, on either side.
        var isX = wall.Axis == EnDimension.X;
        var plane = wall.MinU == 0 ? 0 : isX ? size.Y : size.X;
        var root = new LilFaceRect(isX ? EnDimension.Y : EnDimension.X, plane, wall.Plane - 1, 0, 2, size.Z);
        Assert.DoesNotContain(run.Map.Openings, opening => opening.Rect.Intersects(root));
      }
    }

    // Assert: Most start at a wall, most reach the ceiling; the others exist too.
    Assert.True(count > 4 * Seeds, $"Only {count} walls.");
    Assert.InRange(attached / (double)count, 0.4, 0.9);
    Assert.InRange(full / (double)count, 0.5, 0.72);
  }

  [Fact]
  public void Write_InALowRoom_ReachesTheCeiling()
  {
    for (var height = 1; height <= 2; height++)
      for (var seed = 0; seed < Seeds; seed++)
        foreach (var wall in Divide(new(10, 8, height), seed, new LargeRoomTuning { FullHeightChance = 0 }).Walls)
          Assert.Equal(height, wall.SizeV); // Act/Assert: A lower one would be no wall at all.
  }

  [Fact]
  public void Write_AttachedOrLoose_FollowsTheChance()
  {
    var size = new LilPoint(14, 12, 3);
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act/Assert: Only one kind each; a loose one has a free cell at both ends.
      Assert.All(Divide(size, seed, new LargeRoomTuning { AttachedChance = 1 }).Walls, wall => Assert.True(IsAttached(wall, size), $"Seed {seed}: {wall}."));
      Assert.All(Divide(size, seed, new LargeRoomTuning { AttachedChance = 0 }).Walls, wall => Assert.False(IsAttached(wall, size), $"Seed {seed}: {wall}."));
    }
  }

  [Fact]
  public void Write_LowOnes_EndBelowTheCeiling()
  {
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var wall in Divide(new(10, 8, 3), seed, new LargeRoomTuning { FullHeightChance = 0 }).Walls)
        Assert.Equal(2, wall.SizeV); // Act/Assert: One cell lower.
  }

  [Fact]
  public void Write_AroundFurniture_KeepsClearOfItAndItsSpace()
  {
    var count = 0;
    for (var seed = 0; seed < 4 * Seeds; seed++)
    {
      var isAttached = seed % 4 < 2;
      var tuning = RoomTuning.Default with { Large = new LargeRoomTuning { AttachedChance = isAttached ? 1 : 0, CellsPerDivider = 10 } };

      // Act: Divide a room that has furniture along its walls already.
      var size = new LilPoint(12, 9, 3);
      IReadOnlyList<LilFaceRect> walls = [];
      RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
      {
        for (var set = 0; set < 4; set++) BathroomFixtures.Place(planner, true);
        walls = DividerWriter.Write(planner, new RoomPatches(planner.Room, Usual, seed % 2 == 0), new SeededRandom(seed));

        // Assert: No wall beside a held cell, or through what one thing covers.
        foreach (var wall in walls)
          foreach (var cell in wall.GetCells(EnFaceSide.B).Cells().Where(planner.Room.IsFloor))
          {
            var beside = cell.Move(wall.Axis, -1);
            Assert.False(planner.Room.Held.Contains(cell) || planner.Room.Held.Contains(beside), $"Seed {seed}: {wall} stands at furniture.");
            Assert.DoesNotContain(planner.LiveEntities().Select(planner.FloorCellsOf), cells => cells.Contains(cell) && cells.Contains(beside));
          }
      }, tuning), size, seed).AssertSound($"seed {seed}");

      // Assert: Those that should start at a wall do, not at the end of furniture.
      if (isAttached) Assert.All(walls, wall => Assert.True(IsAttached(wall, size), $"Seed {seed}: {wall}."));
      count += walls.Count;
    }
    Assert.True(count > Seeds, $"Only {count} walls.");
  }

  [Fact]
  public void Write_UnderCeilingsOfTwoHeights_EndsAtTheLowerOne()
  {
    var across = 0;
    for (var seed = 0; seed < 2 * Seeds; seed++)
      RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
      {
        // Arrange: A room 4 cells high whose far half is only 2 high.
        planner.Editor.FillCells(1, new LilBox(new LilPoint(7, 0, 2), new LilPoint(14, 12, 4)), new LilCell(EnCellFill.Solid, EnCellShape.Full, 0, 0));

        // Act: Divide it.
        foreach (var wall in DividerWriter.Write(planner, new RoomPatches(planner.Room, Usual, seed % 2 == 0), new SeededRandom(seed)))
        {
          // Assert: No wall reaches into the solid part.
          var cells = wall.GetCells(EnFaceSide.B).Cells().Concat(wall.GetCells(EnFaceSide.A).Cells()).ToList();
          Assert.DoesNotContain(cells, cell => cell.X >= 7 && cell.Z >= 2);
          if (cells.Any(cell => cell.X >= 7) && cells.Any(cell => cell.X < 7)) across++;
        }
      }, RoomTuning.Default with { Large = new LargeRoomTuning { FullHeightChance = 1 } }), new(14, 12, 4), seed);
    Assert.True(across > 0, "No wall reached from one half into the other.");
  }

  [Fact]
  public void InvalidInput_Throws() => // Act/Assert: No planner.
    Assert.Throws<ArgumentNullException>(() => DividerWriter.Write(null!, null, new SeededRandom(1)));
}
