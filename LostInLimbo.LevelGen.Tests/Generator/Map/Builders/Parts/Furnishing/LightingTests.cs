using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="Lighting"/>.</summary>
public sealed class LightingTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 20;

  /// <summary>Light a room and nothing else.</summary>
  private static RoomRun Light(LilPoint size, long seed = 1, string zone = "living", ThmCatalog? catalog = null, RoomTuning? tuning = null) =>
    RoomRun.Of(new PlannedRoomBuilder(zone, EnWindowWish.None, planner => Lighting.Place(planner), tuning), size, seed, catalog: catalog)
      .AssertSound($"{size}, seed {seed}");

  /// <summary>Light a bathroom that prefers spotlights, and nothing else.</summary>
  private static RoomRun LightWithSpots(LilPoint size, string era = "modern", long seed = 1, ThmCatalog? catalog = null, bool prefersSpots = true) =>
    RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner => Lighting.Place(planner, prefersSpots)), size, seed, era, catalog: catalog)
      .AssertSound($"{size}, {era}, seed {seed}");

  [Theory]
  [InlineData(1, 1, 3, 1, 1)]
  [InlineData(1, 2, 3, 1, 2)]
  [InlineData(2, 2, 3, 2, 2)]
  [InlineData(2, 3, 3, 2, 2)]
  [InlineData(3, 2, 3, 2, 2)]
  [InlineData(3, 3, 3, 2, 3)]
  [InlineData(3, 4, 3, 2, 4)]
  [InlineData(4, 4, 3, 3, 4)]
  [InlineData(2, 3, 1, 2, 2)]
  [InlineData(2, 3, 2, 2, 2)]
  public void Place_WithSpots_HangsAnEvenGridOfThem_InsteadOfACeilingLamp(int sizeX, int sizeY, int height, int columns, int rows)
  {
    // Act: Light a modern room.
    var run = LightWithSpots(new(sizeX, sizeY, height));

    // Assert: One in the middle of each equal part of the ceiling, and no other lamp.
    var expected = from row in Enumerable.Range(0, rows) from column in Enumerable.Range(0, columns)
      select new Vector2(sizeX * (column + 0.5f) / columns, sizeY * (row + 0.5f) / rows);
    var spots = run.With(Lighting.Spotlight);
    Assert.Equal(expected, spots.Select(spot => new Vector2(spot.Position.X, spot.Position.Y)));
    Assert.All(spots, spot => Assert.Equal((height, EnMount.Ceiling, spots[0].Type), ((int)spot.Position.Z, spot.Mount, spot.Type)));
    Assert.Equal(spots.Count, run.With("t.lamp").Count);
  }

  [Theory]
  [InlineData("soviet", true, true)] // the look has none
  [InlineData("old", true, true)]
  [InlineData("modern", true, false)] // the catalog has none
  [InlineData("modern", false, true)] // the room doesn't want any
  public void Place_WithoutSpots_HangsACeilingLamp(string era, bool prefersSpots, bool isInCatalog)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Light a room.
      var run = LightWithSpots(new(2, 3, 3), era, seed, isInCatalog ? null : ChangedHome.Without(Lighting.Spotlight), prefersSpots);

      // Assert: An ordinary lamp and nothing else.
      Assert.Single(run.With(Lighting.CeilingLamp));
      Assert.Single(run.With("t.lamp"));
    }
  }

  [Fact]
  public void Place_WithSpots_InATallRoom_HangsAWallLampToo()
  {
    // Act: Light a modern room 6 m high.
    var run = LightWithSpots(new(3, 3, 6));

    // Assert: As many on the walls as with an ordinary lamp.
    Assert.Equal(6, run.With(Lighting.Spotlight).Count);
    Assert.Single(run.With(Lighting.WallLamp));
    Assert.Empty(run.With(Lighting.CeilingLamp));
  }

  [Theory]
  [InlineData(1, 1, 1)]
  [InlineData(4, 4, 1)]
  [InlineData(5, 5, 2)]
  [InlineData(8, 8, 4)]
  [InlineData(1, 40, 3)]
  [InlineData(40, 40, 100)]
  public void Place_HangsOnePerSixteenSquareMeters_AllAlike(int sizeX, int sizeY, int count)
  {
    // Act: Light the room.
    var run = Light(new(sizeX, sizeY, 3));

    // Assert: As many as its floor needs, of one kind, each under the ceiling.
    var lamps = run.With(Lighting.CeilingLamp);
    Assert.Equal(count, lamps.Count);
    Assert.Single(lamps.Select(lamp => lamp.Type).Distinct());
    Assert.All(lamps, lamp => Assert.Equal((3f, EnMount.Ceiling), (lamp.Position.Z, lamp.Mount)));
    Assert.Empty(run.With(Lighting.WallLamp));
  }

  [Fact]
  public void Place_HangsNothingLowOverheads()
  {
    var keys = new Dictionary<int, HashSet<string>>();
    foreach (var height in new[] { 1, 2, 3 })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Light rooms of several heights.
        var run = Light(new(3, 3, height), seed);
        if (!keys.TryGetValue(height, out var found)) keys.Add(height, found = []);
        found.Add(run.KeyOf(Assert.Single(run.With("t.lamp"))));
      }

    // Assert: What hangs down needs three cells; the flat one goes anywhere.
    Assert.Equal(["home.lamp.ceiling.flush"], keys[1]);
    Assert.Equal(["home.lamp.ceiling.flush"], keys[2]);
    Assert.Equal(["home.lamp.ceiling.flush", "home.lamp.ceiling.pendant"], keys[3].Order(StringComparer.Ordinal));
  }

  [Fact]
  public void Place_InALowRoom_HangsAsManyAsInAHighOne()
  {
    // Act/Assert: Two for 25 square meters, also when a hanging lamp was drawn first.
    for (var seed = 0; seed < Seeds; seed++) Assert.Equal(2, Light(new(5, 5, 2), seed).With(Lighting.CeilingLamp).Count);
  }

  [Theory]
  [InlineData(1)]
  [InlineData(3)]
  public void Place_WithoutACeilingLamp_HangsOneOnAWall(int height)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Light a room of a theme without ceiling lamps.
      var run = Light(new(3, 3, height), seed, catalog: ChangedHome.Without(Lighting.CeilingLamp));

      // Assert: One on a wall, lower in a low room.
      var lamp = Assert.Single(run.With(Lighting.WallLamp));
      Assert.Equal(height == 3 ? 1.7f : 0.725f * 0.75f, lamp.Position.Z, 1e-3f);
    }
  }

  [Fact]
  public void Place_WithoutAnyLamp_LeavesTheRoomDark()
  {
    // Act/Assert: No lamp, nothing counted, no failure.
    var run = Light(new(3, 3, 3), catalog: ChangedHome.Without("t.lamp"));
    Assert.Empty(run.With("t.lamp"));
    Assert.Equal(0, run.World.Stats.FixturesLeftOut);
  }

  [Fact]
  public void Spread_IsEven_AndStaysOnTheFloor()
  {
    // Arrange: A box and an L whose middle isn't floor.
    var box = new LilBox(new LilPoint(2, 3, 1), new LilPoint(6, 3, 1)).Cells().ToList();
    var corner = new LilBox(default, new LilPoint(5, 5, 1)).Cells().Where(cell => cell.X == 0 || cell.Y == 0).ToList();

    // Act: Two points in the box, one in the L.
    var (two, one) = (Lighting.Spread(box, 2), Lighting.Spread(corner, 1));

    // Assert: In the middle of each half; in a cell of the floor.
    Assert.Equal([new(3.5f, 4.5f), new(6.5f, 4.5f)], two.Select(point => point.Middle));
    Assert.All(two, point => Assert.Contains(point.Cell, box));
    var (middle, cell) = Assert.Single(one);
    Assert.Contains(cell, corner);
    Assert.Equal(new(cell.X + 0.5f, cell.Y + 0.5f), middle);
    Assert.Equal(9, Lighting.Spread(corner, 100).Count);

    // Act/Assert: The middle of an even box is where four cells meet.
    Assert.Equal(new(2f, 2f), Assert.Single(Lighting.Spread(new LilBox(default, new LilPoint(4, 4, 1)).Cells().ToList(), 1)).Middle);
  }

  [Theory]
  [InlineData(4, 0)]
  [InlineData(5, 4)]
  [InlineData(12, 4)]
  public void Place_InATallRoom_HangsLampsOnTheWallsToo(int height, int onWalls)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Light a room of 64 square meters.
      var run = Light(new(8, 8, height), seed);

      // Assert: As many as at the ceiling, low enough for the floor, and well apart.
      Assert.Equal(4, run.With(Lighting.CeilingLamp).Count);
      var lamps = run.With(Lighting.WallLamp);
      Assert.Equal(onWalls, lamps.Count);
      Assert.All(lamps, lamp => Assert.Equal(1.7f, lamp.Position.Z, 1e-3f));
      foreach (var lamp in lamps)
        Assert.All(lamps.Where(other => other != lamp), other => Assert.True((other.Position - lamp.Position).Length() >= 3, $"Seed {seed}: too close."));
    }
  }

  [Fact]
  public void Place_InATallNarrowRoom_LeavesOutLampsTooCloseTogether()
  {
    // Act/Assert: Four are wanted in 50 square meters, but one cell is enough for one.
    var tuning = RoomTuning.Default with { SquareMetersPerLamp = 0.5f };
    Assert.Single(Light(new(2, 2, 8), tuning: tuning).With(Lighting.WallLamp));
  }

  [Fact]
  public void Place_WhereAWallIsInTheWay_HangsItBeside()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Light a room with a wall through its middle, up to the ceiling.
      var run = RoomRun.Of(new PlannedRoomBuilder("living", EnWindowWish.None, planner =>
      {
        var type = planner.Context.Map.Spaces[0].GetFace(new LilFaceRef(default, EnDimension.X)).BoundaryType;
        planner.Editor.FillFaces(1, new LilFaceRect(EnDimension.X, 2, 1, 0, 2, 3), new LilFace(type, 0, 0, 0));
        Lighting.Place(planner);
      }), new(4, 4, 3), seed).AssertSound($"seed {seed}");

      // Assert: Still one at the ceiling, within a cell of the middle.
      var lamp = Assert.Single(run.With(Lighting.CeilingLamp));
      Assert.True(MathF.Abs(lamp.Position.X - 2) is > 0.1f and < 1 && MathF.Abs(lamp.Position.Y - 2) < 1, $"Seed {seed}: {lamp.Position}.");
    }
  }

  [Fact]
  public void InvalidInput_Throws() => Assert.Throws<ArgumentNullException>(() => Lighting.Place(null!)); // Act/Assert: No planner.
}
