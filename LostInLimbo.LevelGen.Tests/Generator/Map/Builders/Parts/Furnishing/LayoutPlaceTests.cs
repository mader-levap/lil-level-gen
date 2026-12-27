using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="LayoutPlace"/> and <see cref="WallFrame"/>: where things at a wall are.</summary>
public sealed class LayoutPlaceTests
{
  /// <summary>Tolerance of comparisons, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>A bench 1.6 m wide and 0.4 m deep whose pivot is in the middle of its back, with the cells in front of it kept clear.</summary>
  private static readonly LayoutItem Bench = new("bench", new(new Vector3(-0.8f, 0, 0), new Vector3(0.8f, 0.4f, 0.5f)),
    [new(new Vector3(-0.8f, 1.15f, 0), new Vector3(0.8f, 1.85f, 1))]);

  [Theory]
  [InlineData(EnMount.XMinus, 2, 2.1f, 3, 2.5f, 4.6f, 2, 3)]
  [InlineData(EnMount.XPlus, 3, 2.5f, 3, 2.9f, 4.6f, 2, 1)]
  [InlineData(EnMount.YMinus, 2, 3, 2.1f, 4.6f, 2.5f, 2, 3)]
  [InlineData(EnMount.YPlus, 3, 3, 2.5f, 4.6f, 2.9f, 2, 1)]
  public void Place_StandsWithItsBackToItsWall(EnMount wall, int plane, float minX, float minY, float maxX, float maxY, int row, int frontRow)
  {
    // Act: Put it at coordinate 3 along a wall that reaches 0.1 m into the room.
    var place = new LayoutPlace(Bench, wall, plane, 5, 3, 0.1f, true);

    // Assert: Drawn off the wall; covers the row of cells at the wall and keeps the next one clear; its pivot is on the wall's plane.
    Assert.True(Vector2.Distance(new Vector2(minX, minY), place.Drawn.Min) < Tolerance
      && Vector2.Distance(new Vector2(maxX, maxY), place.Drawn.Max) < Tolerance, $"{place.Drawn}");
    var isX = WallFrame.Along(wall) == EnDimension.Y;
    LilPoint Cell(int across, int along) => isX ? new(across, along, 5) : new(along, across, 5);
    Assert.Equal([Cell(row, 3), Cell(row, 4)], place.Cells);
    Assert.Equal([Cell(frontRow, 3), Cell(frontRow, 4)], place.Front);
    Assert.Equal(Cell(row, 3), place.Anchor);
    Assert.True(Vector3.Distance(WallFrame.Point(wall, plane, 3.8f, 5), place.Position) < Tolerance, $"{place.Position}");
  }

  [Fact]
  public void FitsBeside_NeedsDrawnBoxesApart_AndFrontsFree()
  {
    // Arrange: Benches along one wall, one across the corner, and one facing the first from two rows away.
    LayoutPlace At(EnMount wall, int plane, float from) => new(Bench, wall, plane, 0, from, 0.1f, false);
    var bench = At(EnMount.YMinus, 0, 2);

    // Act/Assert: Side by side they may touch; overlapping or standing in the other's front they don't fit.
    Assert.True(bench.FitsBeside(At(EnMount.YMinus, 0, 3.6f)), "Touching.");
    Assert.False(bench.FitsBeside(At(EnMount.YMinus, 0, 3.5f)), "Overlapping.");
    Assert.False(bench.FitsBeside(At(EnMount.YPlus, 2, 2)), "In its front.");
    Assert.True(bench.FitsBeside(At(EnMount.YPlus, 3, 2)), "Both share one front.");
    Assert.False(bench.FitsBeside(At(EnMount.XMinus, 2, 1.1f)), "Its front from the side.");
  }

  [Fact]
  public void Item_TakesItsMapCollisionBoxesFromItsAsset()
  {
    // Act: Items of an asset with one, and without.
    var asset = new ThmAsset { Kind = EnThmAssetKind.Entity, Box = new(Vector3.Zero, Vector3.One) };
    var plain = LayoutItem.Of("box", asset);
    var wide = LayoutItem.Of("box", asset with { MapCollisions = [new(-Vector3.One / 2, 1.5f * Vector3.One)] });

    // Assert: Without one, it is the box.
    Assert.Equal([new(Vector3.Zero, Vector3.One)], plain.MapCollisions);
    Assert.Equal([new(-Vector3.One / 2, 1.5f * Vector3.One)], wide.MapCollisions);
  }

  [Theory]
  [InlineData(3.8f, false)]
  [InlineData(4f, true)]
  public void FitsBeside_KeepsMapCollisionBoxesApart(float from, bool fits)
  {
    // Arrange: A bench from 2 to 3.6 m that needs 0.4 m more at its end, and a plain one further along the wall.
    var wide = Bench with { MapCollisions = [new(Bench.Box.Min, Bench.Box.Max + new Vector3(0.4f, 0, 0))] };
    var first = new LayoutPlace(wide, EnMount.YMinus, 0, 0, 2, 0.1f, false);
    var second = new LayoutPlace(Bench, EnMount.YMinus, 0, 0, from, 0.1f, false);

    // Act/Assert: Asked from either side. The two items aren't interchangeable.
    Assert.True(first.FitsBeside(second) == fits, $"From {from}.");
    Assert.True(second.FitsBeside(first) == fits, $"From {from}, the other way round.");
    Assert.False(wide.TakesSameSpace(Bench), "One needs more space.");
  }

  [Theory]
  [InlineData(0f, false, false, false)]
  [InlineData(0f, true, false, false)]
  [InlineData(0f, true, true, true)]
  [InlineData(0.45f, false, false, false)]
  [InlineData(0.5f, false, false, true)]
  public void FitsBeside_ComparesHeights_AndLetsClearSpaceOverlap(float bottom, bool isClear, bool isOtherClear, bool fits)
  {
    // Arrange: A bench from 2 to 3.6 m, 0.5 m high, with 0.4 m more at its end from some height on; and another bench, 0.5 m
    // high too, that begins in that space.
    LilMapCollision body = new(Bench.Box.Min, Bench.Box.Max);
    var first = new LayoutPlace(Bench with { MapCollisions = [body, new(new Vector3(0.8f, 0, bottom), new Vector3(1.2f, 0.4f, 1.4f), isClear)] },
      EnMount.YMinus, 0, 0, 2, 0.1f, false);
    var second = new LayoutPlace(Bench with { MapCollisions = [new(body.Min, body.Max, isOtherClear)] }, EnMount.YMinus, 0, 0, 3.7f, 0.1f, false);

    // Act/Assert: Asked from either side.
    Assert.True(first.FitsBeside(second) == fits, "One way round.");
    Assert.True(second.FitsBeside(first) == fits, "The other way round.");
  }

  [Theory]
  [InlineData(1f, false)]
  [InlineData(1.05f, true)]
  [InlineData(0.9f, false)]
  public void FitsBeside_JudgesWhatTheWallPushesAside_ByTheBoxKeptClear(float from, bool fits)
  {
    // Arrange: A stool 0.6 m wide that keeps a box as wide as itself clear, at the start of a cell or 0.05 m further; and a cabinet 0.9 m
    // deep in the next cell, whose wall pushes it 0.15 m further, to 1.05 m. Its own cells aren't those kept clear.
    var stool = new LayoutItem("stool", new(new Vector3(-0.3f, 0, 0), new Vector3(0.3f, 0.4f, 0.5f)),
      [new(new Vector3(-0.3f, 1.1f, 0.15f), new Vector3(0.3f, 1.8f, 0.85f))]);
    var cabinet = new LayoutItem("cabinet", new(new Vector3(-0.4f, 0, 0), new Vector3(0.4f, 0.9f, 1.9f)), []);
    var sitting = new LayoutPlace(stool, EnMount.YMinus, 0, 0, from, 0.1f, false);
    var pushed = new LayoutPlace(cabinet, EnMount.XMinus, 0, 0, 1.1f, 0.15f, false);

    // Act/Assert: They fit when the box begins where the cabinet ends; asked from either side.
    Assert.True(sitting.FitsBeside(pushed) == fits, $"From {from}: {pushed.Drawn}.");
    Assert.True(pushed.FitsBeside(sitting) == fits, $"From {from}, the other way round.");
  }

  [Fact]
  public void WallFrame_TurnsAsItsRotation()
  {
    foreach (var wall in WallFrame.Walls)
      foreach (var vector in new[] { Vector3.UnitX, Vector3.UnitY, Vector3.UnitZ, new Vector3(0.3f, -2, 5) })
        // Act/Assert: The exact turn is the quaternion's.
        Assert.True(Vector3.Distance(Vector3.Transform(vector, WallFrame.Rotation(wall)), WallFrame.Turn(wall, vector)) < 1e-3f, $"{wall}, {vector}.");
    Assert.Throws<ArgumentOutOfRangeException>(() => WallFrame.Rotation(EnMount.Floor));
  }

  [Fact]
  public void WallFrame_Plane_IsTheFarSideOfPlusWalls()
  {
    // Act/Assert: Planes of the four walls of a cell.
    Assert.Equal([4, 5, 7, 8], WallFrame.Walls.Select(wall => WallFrame.Plane(new LilPoint(4, 7, 1), wall)));
  }
}
