using System.Numerics;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="PoiPlacer"/> in rooms with little or nothing else in them.</summary>
public sealed class PoiPlacerTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 20;

  /// <summary>Build a room with POIs; the action gets its planner and placer.</summary>
  private static RoomRun Build(LilPoint size, long seed, Action<PlacementPlanner, PoiPlacer> furnish, EnPoiType[] types,
    RoomTuning? tuning = null, ThmCatalog? catalog = null) => RoomRun.Of(
    new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner => furnish(planner, new PoiPlacer(planner)), tuning), size, seed, usesGraph: true,
    catalog: catalog, graph: GraphFixtures.Graph([Node(1, types.Select((type, index) => Poi(1001 + index, type)).ToArray())]));

  /// <summary>The kept cells, by reservation.</summary>
  private static IReadOnlyList<LilEntity> Kept(PlacementPlanner planner) => LiveOf(planner, PoiPlacer.KeyPrefix);

  /// <summary>The live entities whose type key begins with something.</summary>
  private static IReadOnlyList<LilEntity> LiveOf(PlacementPlanner planner, string prefix)
  {
    var map = planner.Context.Map;
    return map.Entities.Where(entity => !entity.Removed && map.Strings[map.EntityTypes[entity.Type].Key].StartsWith(prefix, StringComparison.Ordinal)).ToList();
  }

  /// <summary>The POIs of a run, by type.</summary>
  private static ILookup<EnPoiType, LilEntity> PoisOf(RoomRun run)
  {
    var types = run.World.Graph.Nodes.SelectMany(node => node.Pois).ToDictionary(poi => poi.Id, poi => poi.Type);
    return run.Entities.Where(entity => entity.Kind == EnEntityKind.Poi).ToLookup(entity => types[entity.PoiId!.Value]);
  }

  #region Keeping cells

  [Theory]
  [InlineData(1, new[] { EnPoiType.Goal })]
  [InlineData(1, new[] { EnPoiType.Goal, EnPoiType.OptionalGoal, EnPoiType.Solution })]
  [InlineData(2, new[] { EnPoiType.Start, EnPoiType.Exit })]
  [InlineData(3, new[] { EnPoiType.Start, EnPoiType.Exit, EnPoiType.Goal, EnPoiType.Goal })]
  public void Keep_WithRoomEnough_KeepsOneEachForStartAndExit_AndOneForAllOthers(int cells, EnPoiType[] types)
  {
    for (var seed = 0; seed < Seeds; seed++)
      Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        // Act: Keep cells.
        Assert.True(pois.Keep());

        // Assert: So many, each free, none a door's, and a path leads beside each but not into it.
        var kept = Kept(planner);
        Assert.Equal(cells, kept.Count);
        var paths = LiveOf(planner, PathKeeper.KeyPrefix)
          .SelectMany(entity => EntityFootprint.Cells(entity, planner.Context.Map.EntityTypes[entity.Type]).Cells()).ToHashSet();
        foreach (var spot in kept.Select(entity => entity.Anchor))
        {
          Assert.DoesNotContain(spot, planner.Room.Entries);
          Assert.Contains(spot, planner.Room.Kept);
          Assert.DoesNotContain(spot, paths);
          Assert.True(WallFrame.Walls.Select(side => LayoutRoom.Beside(spot, side)).Any(cell => paths.Contains(cell) || planner.Room.Entries.Contains(cell)),
            $"Seed {seed}: no path to {spot}.");
        }
      }, types);
  }

  [Fact]
  public void Keep_InASmallRoom_StaysNearTheDoor_InALargeOneAnywhere()
  {
    var (small, large) = (new HashSet<int>(), new HashSet<int>());
    for (var seed = 0; seed < 2 * Seeds; seed++)
      foreach (var (size, found) in new[] { (new LilPoint(3, 3, 3), small), (new LilPoint(6, 6, 3), large) })
        Build(size, seed, (planner, pois) =>
        {
          // Act: Keep a cell for a goal; note its distance from the door.
          Assert.True(pois.Keep());
          var (door, spot) = (planner.Room.Entries[0], Kept(planner)[0].Anchor);
          found.Add(Math.Abs(door.X - spot.X) + Math.Abs(door.Y - spot.Y));
        }, [EnPoiType.Goal]);

    // Assert: Beside the door in the small room.
    Assert.Equal([1], small);
    Assert.True(large.Max() > 5, string.Join(", ", large));
  }

  [Fact]
  public void Keep_StaysOffTheLanes_UnlessThereIsNothingElse()
  {
    for (var seed = 0; seed < Seeds; seed++)
      foreach (var free in new[] { 1, 0 })
        Build(new(6, 6, 3), seed, (planner, pois) =>
        {
          // Act: Keep a cell in a room that is all lanes but for one cell, or none.
          var spot = new LilPoint(3, 3, 0);
          planner.Room.Lanes.UnionWith(planner.Room.Floor.Where(cell => free == 0 || cell != spot));
          Assert.True(pois.Keep());

          // Assert: That cell, or any and the lanes are given up.
          if (free == 1) Assert.Equal(spot, Assert.Single(Kept(planner)).Anchor);
          Assert.Equal(free == 0, planner.Room.Lanes.Count == 0);
        }, [EnPoiType.Goal]);
  }

  [Theory]
  [InlineData(1, 2, new[] { EnPoiType.Exit, EnPoiType.Goal })]
  [InlineData(1, 3, new[] { EnPoiType.Start, EnPoiType.Exit, EnPoiType.Goal })]
  public void Keep_WithTooFewCells_SharesTheExit(int sizeX, int sizeY, EnPoiType[] types)
  {
    var built = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: As many cells as start and exit need, so the goal shares one. With the door in the middle of three cells it works too.
      var run = Build(new(sizeX, sizeY, 3), seed, (_, pois) =>
      {
        if (pois.Keep()) pois.Place();
      }, types);
      if (run.Failure is not null) continue;
      built++;

      // Assert: The goal stands in the exit's cell, the start alone.
      run.AssertSound($"Seed {seed}");
      var pois = PoisOf(run);
      Assert.Equal(pois[EnPoiType.Exit].Single().Anchor, pois[EnPoiType.Goal].Single().Anchor);
      if (types.Contains(EnPoiType.Start)) Assert.NotEqual(pois[EnPoiType.Exit].Single().Anchor, pois[EnPoiType.Start].Single().Anchor);
    }
    Assert.True(built > 0, "Never enough room.");
  }

  [Fact]
  public void Keep_NeverCutsTheRoomInTwo_WhenItCanHelpIt()
  {
    for (var seed = 0; seed < Seeds; seed++)
      Build(new(1, 6, 3), seed, (planner, pois) =>
      {
        // Act: Keep a cell in a room one cell wide: only its ends leave the rest in one piece.
        Assert.True(pois.Keep());

        // Assert: Everything else can be reached.
        Assert.Equal(5, planner.Room.Reach().Count);
      }, [EnPoiType.Goal]);
  }

  [Fact]
  public void Keep_WhereEveryCellIsNeeded_Fails()
  {
    // Act: A room where something has to stay in reach from each of its cells.
    var run = Build(new(3, 3, 3), 1, (planner, pois) =>
    {
      foreach (var cell in planner.Room.Floor) planner.Room.Reachable.Add([cell]);
      Assert.False(pois.Keep());
    }, [EnPoiType.Goal]);

    // Assert: A reason.
    Assert.Contains("has no room for its 1 POIs", run.Failure);
  }

  [Fact]
  public void Place_LeavesPoisThatLaterStepsKeepInReach()
  {
    for (var seed = 0; seed < Seeds; seed++)
      Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        // Act: Place a goal and read the room again, as the next step does.
        Assert.True(pois.Keep());
        pois.Place();
        var room = new PlacementPlanner(planner.Context, planner.Brief, planner.Tuning).Room;
        var goal = planner.LiveEntities().Single(entity => entity.Kind == EnEntityKind.Poi).Anchor;

        // Assert: One of the cells around it has to stay free.
        var around = WallFrame.Walls.Select(side => LayoutRoom.Beside(goal, side)).ToList();
        Assert.False(room.KeepsAccess(room.Reach(around.Contains)), $"Seed {seed}: the goal at {goal} may be walled in.");
        Assert.Contains(room.Reachable, group => group.Count > 0 && group.All(around.Contains));
      }, [EnPoiType.Goal]);
  }

  [Fact]
  public void Keep_WhereThereIsNoRoom_FailsAndGivesAllBack()
  {
    // Act: Two cells, one of them the door's, for start and exit.
    IReadOnlyList<LilEntity>? kept = null;
    var run = Build(new(1, 2, 3), 1, (planner, pois) =>
    {
      Assert.False(pois.Keep());
      kept = Kept(planner);
      Assert.Empty(planner.Room.Kept);
      Assert.Empty(planner.Room.Held);
    }, [EnPoiType.Start, EnPoiType.Exit]);

    // Assert: A reason, and nothing kept.
    Assert.Contains("has no room for its 2 POIs", run.Failure);
    Assert.Empty(kept!);
  }

  #endregion

  #region Placing

  [Fact]
  public void Place_PutsAGoalOnFurnitureInReach()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A washing machine has a top to put things on; the exit always stays on the floor.
      var run = Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        Assert.True(pois.Keep());
        Assert.NotNull(planner.PlaceAtWall(planner.Choose(["t.washingmachine"]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList()));
        pois.Place();
        Assert.Empty(Kept(planner));
      }, [EnPoiType.Exit, EnPoiType.Goal, EnPoiType.Solution]).AssertSound($"Seed {seed}");

      // Assert: Both goals stand on it, beside each other.
      var (machine, pois) = (run.With("t.washingmachine").Single(), PoisOf(run));
      Assert.Equal((machine.Id, machine.Id, 0),
        (pois[EnPoiType.Goal].Single().Support, pois[EnPoiType.Solution].Single().Support, pois[EnPoiType.Exit].Single().Support));
    }
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void Place_OnFurnitureWithTwoSurfaces_UsesOnlyThoseThatAllowPois(bool allowsOne)
  {
    // Arrange: A washing machine whose top is two halves. The left one doesn't allow POIs, the right one only in one case.
    var catalog = ChangedHome.Change("t.washingmachine", asset => asset with
    {
      Surfaces = [.. asset.Surfaces.SelectMany(top => new[] { top with { Max = top.Max with { X = 0f }, AllowPoi = false }, top with { Min = top.Min with { X = 0f }, AllowPoi = allowsOne } })],
    });
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A goal that would go onto the machine.
      var run = Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        Assert.True(pois.Keep());
        Assert.NotNull(planner.PlaceAtWall(planner.Choose(["t.washingmachine"]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList()));
        pois.Place();
      }, [EnPoiType.Goal], catalog: catalog).AssertSound($"Seed {seed}");

      // Assert: It is on the right half, or on the floor when neither allows it.
      var (machine, goal) = (run.With("t.washingmachine").Single(), PoisOf(run)[EnPoiType.Goal].Single());
      Assert.Equal(allowsOne ? machine.Id : 0, goal.Support);
      if (allowsOne) Assert.True(Vector3.Transform(goal.Position - machine.Position, Quaternion.Inverse(machine.Rotation)).X > 0f, $"Seed {seed}: on the left half.");
    }
  }

  [Fact]
  public void Place_NeverPutsAGoalInAShowerCabin()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: A cabin has shelves, but behind its door.
      var run = Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        Assert.True(pois.Keep());
        var cabins = planner.Choose([ShowerSet.Shower]).Where(candidate => !candidate.Entry.Tags.Contains(ShowerSet.Tray)).ToList();
        Assert.NotNull(planner.PlaceAtWall(cabins.Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList()));
        pois.Place();
      }, [EnPoiType.Exit, EnPoiType.Goal, EnPoiType.Solution]).AssertSound($"Seed {seed}");

      // Assert: The cabin is there with its shelves, and nothing stands on them.
      var cabin = run.With(ShowerSet.Shower).Single();
      Assert.NotEmpty(run.AssetOf(cabin)!.Surfaces);
      Assert.DoesNotContain(run.Entities, other => other.Support == cabin.Id);
    }
  }

  [Fact]
  public void Place_PutsAnExitOnTheFloor_WhateverItsAssetCanStandOn()
  {
    // Arrange: A small exit that could stand on furniture.
    var catalog = ChangedHome.Change("g.poi.exit", asset => asset with
    {
      Box = new(new(-0.15f, -0.15f, 0), new(0.15f, 0.15f, 0.3f)), RestFaces = EnRestFaces.Bottom,
    });
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Place it in a room with a washing machine.
      var run = Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        Assert.True(pois.Keep());
        Assert.NotNull(planner.PlaceAtWall(planner.Choose(["t.washingmachine"]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList()));
        pois.Place();
      }, [EnPoiType.Exit], catalog: catalog);

      // Assert: On the floor.
      Assert.Equal(0, PoisOf(run)[EnPoiType.Exit].Single().Support);
    }
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void Place_WithoutASurfaceInReach_PutsAGoalOnTheFloor(bool isTooHigh)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Arrange: A surface above the player's reach, or one nobody can get to.
      var cell = default(LilPoint);
      var tuning = isTooHigh ? RoomTuning.Default with { ReachHeight = 0.8f } : RoomTuning.Default;
      var run = Build(new(4, 4, 3), seed, (planner, pois) =>
      {
        Assert.True(pois.Keep());
        cell = Kept(planner)[0].Anchor;
        Assert.NotNull(planner.PlaceAtWall(planner.Choose(["t.washingmachine"]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList()));
        if (!isTooHigh)
          foreach (var front in planner.UseCells(planner.Find("t.washingmachine")[0].Entity)) planner.Room.Held.Add(front);

        // Act: Place the goal.
        pois.Place();
      }, [EnPoiType.Goal], tuning).AssertSound($"Seed {seed}");

      // Assert: In the kept cell.
      var goal = PoisOf(run)[EnPoiType.Goal].Single();
      Assert.Equal((0, cell), (goal.Support, goal.Anchor));
    }
  }

  [Fact]
  public void Place_WithoutPois_DoesNothing()
  {
    // Act: A room of a node without POIs.
    var run = Build(new(2, 2, 3), 1, (_, pois) =>
    {
      Assert.True(pois.Keep());
      pois.Place();
    }, []);

    // Assert: It stays empty.
    Assert.DoesNotContain(run.Entities, entity => entity.Kind != EnEntityKind.Reserve);
  }

  #endregion

  [Fact]
  public void TagOf_KnowsEveryType()
  {
    // Act/Assert: Each type has its own tag; anything else throws.
    var types = Enum.GetValues<EnPoiType>();
    Assert.Equal(types.Length, types.Select(PoiPlacer.TagOf).Distinct().Count());
    Assert.Throws<ArgumentOutOfRangeException>(() => PoiPlacer.TagOf((EnPoiType)200));
    Assert.Throws<ArgumentNullException>(() => new PoiPlacer(null!));
  }
}
