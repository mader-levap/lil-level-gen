using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="LargeRoomFurnishing"/> with bathrooms, one arrangement at a time.</summary>
public sealed class LargeRoomFurnishingTests
{
  /// <summary>Seeds per case.</summary>
  private const int Seeds = 8;

  /// <summary>Roles of the furniture that repeats.</summary>
  private static readonly string[] Needed = ["t.toilet", "t.sink", "t.tub", "t.shower"];

  /// <summary>Tuning that gives large rooms one arrangement only.</summary>
  private static RoomTuning Only(EnLargeRoomStyle style, float dividers = 0) => RoomTuning.Default with
  {
    Large = new LargeRoomTuning
    {
      SpreadWeight = style == EnLargeRoomStyle.Spread ? 1 : 0, BunchedWeight = style == EnLargeRoomStyle.Bunched ? 1 : 0,
      FilledWeight = style is EnLargeRoomStyle.Spread or EnLargeRoomStyle.Bunched ? 0 : 1,
      CopiesWeight = style == EnLargeRoomStyle.Copies ? 1 : 0, VariedWeight = style == EnLargeRoomStyle.Varied ? 1 : 0,
      RowsWeight = style == EnLargeRoomStyle.Rows ? 1 : 0, FilledDividerChance = dividers, OtherDividerChance = dividers,
    },
  };

  /// <summary>Build a bathroom.</summary>
  private static RoomRun Build(RoomTuning tuning, LilPoint size, long seed) =>
    RoomRun.Of(new BathroomBuilder(tuning), size, seed).AssertSound($"{size}, seed {seed}");

  /// <summary>The furniture that repeats, without what stands on it.</summary>
  private static IReadOnlyList<LilEntity> NeededIn(RoomRun run) => Needed.SelectMany(run.With).Where(entity => entity.Support == 0).ToList();

  [Fact]
  public void LargeRoom_IsNotSpacious()
  {
    // Arrange: A tuning by which only spacious rooms have small things.
    var never = new ChanceRange(0f, 1f);
    foreach (var style in Enum.GetValues<EnLargeRoomStyle>())
      for (var seed = 0; seed < Seeds; seed++)
      {
        var tuning = Only(style) with { ExtraChance = never, MatChance = never };

        // Act: A large room; it has rules of its own.
        var run = Build(tuning, new(16, 12, 3), seed);

        // Assert: None of the small things.
        Assert.All(new[] { "t.wallcabinet", "t.wallshelf", "t.laundrybasket", "t.mat" },
          role => Assert.True(run.With(role).Count == 0, $"{style}, seed {seed}: {role}."));
      }
  }

  [Theory]
  [InlineData(EnLargeRoomStyle.Copies)]
  [InlineData(EnLargeRoomStyle.Varied)]
  [InlineData(EnLargeRoomStyle.Rows)]
  internal void Filled_RepeatsTheFurnitureAllOverTheRoom(EnLargeRoomStyle style)
  {
    var mirrors = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A room with place for 15 patches or more.
      var run = Build(Only(style), new(16, 12, 3), seed);

      // Assert: Nothing left out, many of each kind, in all four quarters, and small things more than once.
      Assert.Equal(0, run.World.Stats.FixturesLeftOut);
      foreach (var count in new[] { run.With("t.toilet").Count, run.With("t.sink").Count, run.With("t.tub").Count + run.With("t.shower").Count })
        Assert.True(count >= 4, $"{style}, seed {seed}: {run.Describe()}");
      var quarters = NeededIn(run).Select(entity => (entity.Anchor.X < 8, entity.Anchor.Y < 6)).Distinct().Count();
      Assert.True(quarters == 4, $"{style}, seed {seed}: furniture in {quarters} quarters only.");
      var heaters = run.With(Radiators.TowelRail).Count + run.With(Radiators.BathRadiator).Count;
      Assert.True(heaters >= 4, $"{style}, seed {seed}: {heaters} towel rails and radiators.");
      Assert.True(run.With("t.paperholder").Count >= 2, $"{style}, seed {seed}: {run.With("t.paperholder").Count} paper holders.");
      mirrors += run.With("t.mirror").Count;
    }

    // Assert: Mirrors at many sinks. A single room may have all its sinks in a row away from the walls.
    Assert.True(mirrors >= 3 * Seeds, $"{style}: {mirrors} mirrors.");
  }

  [Fact]
  public void Filled_AlsoPutsThingsWhereThereIsNoWall()
  {
    var free = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A wide room without dividing walls.
      var run = Build(Only(EnLargeRoomStyle.Varied), new(16, 12, 3), seed);
      free += NeededIn(run).Count(entity => entity.Anchor.X is > 2 and < 13 && entity.Anchor.Y is > 2 and < 9);
    }

    // Assert: Several per room stand in its middle; that all can be reached is asserted for every room.
    Assert.True(free > Seeds * 3, $"Only {free} things away from the walls.");
  }

  [Fact]
  public void Copies_UseTheSameModelsInTheSamePlaces()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Copies in a room whose inner patches have no walls, all of them used.
      var tuning = Only(EnLargeRoomStyle.Copies);
      var run = Build(tuning with { Large = tuning.Large with { LeastFilled = 1 } }, new(16, 16, 3), seed);

      // Assert: One model of each kind but the baths, which differ where the first choice doesn't fit; the inner sets are equal.
      foreach (var role in new[] { "t.toilet", "t.sink" })
      {
        var keys = run.With(role).GroupBy(run.KeyOf).Select(group => group.Count()).OrderDescending().ToList();
        Assert.True(keys[0] >= keys.Sum() * 0.7, $"Seed {seed}: {role} {string.Join(", ", keys)}.");
      }
      var inner = NeededIn(run).Where(entity => entity.Anchor.X is > 2 and < 13 && entity.Anchor.Y is > 2 and < 13)
        .GroupBy(entity => (run.KeyOf(entity), entity.Rotation)).Select(group => group.Count()).ToList();
      Assert.True(inner.Count <= 3 && inner.All(count => count > 1), $"Seed {seed}: {string.Join(", ", inner)}.");
    }
  }

  [Fact]
  public void Varied_LaysOutEachSetForItself()
  {
    // Act: One room; the places within the cell and the turns of its toilets.
    var run = Build(Only(EnLargeRoomStyle.Varied), new(20, 16, 3), 1);
    var free = run.With("t.toilet").Where(entity => entity.Anchor.X is > 2 and < 17 && entity.Anchor.Y is > 2 and < 13)
      .Select(entity => (entity.Rotation, MathF.Round(entity.Position.X - entity.Anchor.X, 2), MathF.Round(entity.Position.Y - entity.Anchor.Y, 2)))
      .ToList();

    // Assert: Not all alike.
    Assert.True(free.Distinct().Count() > 2, run.Describe());
  }

  [Fact]
  public void Filled_LeavesSomePlacesEmpty()
  {
    // Act: Rooms that use all their places, and rooms that may use hardly any.
    var tuning = Only(EnLargeRoomStyle.Varied);
    IReadOnlyList<int> Toilets(float least) => Enumerable.Range(0, Seeds)
      .Select(seed => Build(tuning with { Large = tuning.Large with { LeastFilled = least } }, new(16, 12, 3), seed).With("t.toilet").Count).ToList();
    var (all, some) = (Toilets(1), Toilets(0.01f));

    // Assert: Never more, and often far fewer.
    Assert.All(some.Zip(all), pair => Assert.InRange(pair.First, 1, pair.Second));
    Assert.True(some.Sum() < all.Sum() * 0.8, $"{string.Join(", ", some)} of {string.Join(", ", all)}.");
  }

  [Fact]
  public void Prepare_WithDividers_KnowsTheNewWalls()
  {
    for (var seed = 0; seed < Seeds; seed++)
      RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
      {
        // Act: Prepare a room that gets dividing walls.
        var plan = LargeRoomPlan.Of(planner.Room.Floor.Count, new LilPoint(2, 3, 3), seed, planner.Tuning.Large)!;
        var prepared = new LargeRoomFurnishing(plan, (_, _) => [true], 1).Prepare(planner);

        // Assert: Walls between floor cells, in the planner that comes back.
        Assert.Contains(prepared.Room.Floor, cell => WallFrame.Walls.Any(side => prepared.Room.WallDepth(cell, side) is not null
          && prepared.Room.IsFloor(LayoutRoom.Beside(cell, side))));
      }, Only(EnLargeRoomStyle.Copies, 1)), new(16, 12, 3), seed);
  }

  [Fact]
  public void Rows_HoldOneKindEach_InTheMiddleOfCells()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A room with rows either way.
      var run = Build(Only(EnLargeRoomStyle.Rows), new(16, 16, 3), seed);

      // Assert: Along one of the axes every row of cells has one kind only, but for those a bath sticks into.
      bool IsInRows(Func<LilEntity, int> rowOf) => Needed.Take(2).SelectMany(role => run.With(role).Select(entity => (Row: rowOf(entity), role))).Distinct()
        .GroupBy(pair => pair.Row).All(group => group.Count() == 1);
      Assert.True(IsInRows(entity => entity.Anchor.X) || IsInRows(entity => entity.Anchor.Y), $"Seed {seed}: {run.Describe()}");
      foreach (var entity in run.With("t.toilet").Concat(run.With("t.sink")))
      {
        var isAlongX = MathF.Abs(Vector3.Transform(Vector3.UnitX, entity.Rotation).X) > 0.5f;
        var along = isAlongX ? entity.Position.X : entity.Position.Y;
        Assert.Equal(0.5f, along - MathF.Floor(along), 1e-3f);
      }

      // Assert: Hardly any change of the model within the rows of a kind.
      var sinks = run.With("t.sink").GroupBy(run.KeyOf).Select(group => group.Count()).ToList();
      Assert.True(sinks.Max() >= sinks.Sum() * 0.7, $"Seed {seed}: sinks {string.Join(", ", sinks)}.");
    }
  }

  [Fact]
  public void Bunched_StandsTogetherInOnePlace()
  {
    var counts = new HashSet<int>();
    var isFree = false;
    for (var seed = 0; seed < 4 * Seeds; seed++)
    {
      // Act: A very large room.
      var run = Build(Only(EnLargeRoomStyle.Bunched), new(24, 20, 3), seed);
      var things = Needed.Concat([Radiators.TowelRail, Radiators.BathRadiator, "t.mirror", "t.laundrybasket"]).SelectMany(run.With).ToList();
      counts.Add(run.With("t.toilet").Count);
      isFree |= things.All(entity => entity.Anchor.X is > 1 and < 22 && entity.Anchor.Y is > 1 and < 18);

      // Assert: At most three patches with their lanes wide; nothing elsewhere.
      Assert.Equal(0, run.World.Stats.FixturesLeftOut);
      var (sizeX, sizeY) = (things.Max(entity => entity.Anchor.X) - things.Min(entity => entity.Anchor.X),
        things.Max(entity => entity.Anchor.Y) - things.Min(entity => entity.Anchor.Y));
      Assert.True(sizeX <= 14 && sizeY <= 14 && sizeX + sizeY <= 18, $"Seed {seed}: {sizeX} x {sizeY}. {run.Describe()}");
    }

    // Assert: One to three sets, now and then away from all walls.
    Assert.Equal([1, 2, 3], counts.Order());
    Assert.True(isFree, "Never in the middle of the room.");
  }

  [Fact]
  public void Spread_HasOneOfEach()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A large, empty room, with dividing walls half the time.
      var run = Build(Only(EnLargeRoomStyle.Spread, 0.5f), new(16, 12, 3), seed);

      // Assert: One set.
      Assert.Equal((1, 1, 1), (run.With("t.toilet").Count, run.With("t.sink").Count, run.With("t.tub").Count + run.With("t.shower").Count));
    }
  }

  [Fact]
  public void WashingMachines_ComeWithMostSets()
  {
    // Act: A filled laundry bathroom.
    var run = RoomRun.Of(new BathroomBuilder(Only(EnLargeRoomStyle.Varied)), new(16, 12, 3), tags: [BathroomBuilder.WashingTag]).AssertSound("washing");

    // Assert: Several.
    Assert.True(run.With("t.washingmachine").Count >= run.With("t.toilet").Count / 2, run.Describe());
  }

  [Fact]
  public void InvalidInput_Throws()
  {
    // Act/Assert: No plan, no way to place anything, no kinds, no planner.
    var plan = LargeRoomPlan.Of(100, new LilPoint(2, 3, 3), 1, new LargeRoomTuning())!;
    IReadOnlyList<bool> Place(PlacementPlanner planner, int? kind) => [true];
    Assert.Throws<ArgumentNullException>(() => new LargeRoomFurnishing(null!, Place, 1));
    Assert.Throws<ArgumentNullException>(() => new LargeRoomFurnishing(plan, null!, 1));
    Assert.Throws<ArgumentOutOfRangeException>(() => new LargeRoomFurnishing(plan, Place, 0));
    var furnishing = new LargeRoomFurnishing(plan, Place, 1);
    Assert.Throws<ArgumentNullException>(() => furnishing.Prepare(null!));
    Assert.Throws<ArgumentNullException>(() => furnishing.Place(null!, _ => { }));
    Assert.Throws<ArgumentNullException>(() => furnishing.Complete(null!, _ => { }));
  }
}
