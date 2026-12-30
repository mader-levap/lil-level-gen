using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Furnishing;

/// <summary>Tests <see cref="PlacementPlanner"/> in bathrooms and living rooms of home.</summary>
public sealed class PlacementPlannerTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 20;

  /// <summary>Build a room and let a test furnish it; the result must be sound.</summary>
  private static RoomRun Furnish(Action<PlacementPlanner> furnish, LilPoint? size = null, long seed = 1,
    EnWindowWish windows = EnWindowWish.None) =>
    RoomRun.Of(new PlannedRoomBuilder("bathroom", windows, furnish), size, seed).AssertSound($"{size}, seed {seed}");

  /// <summary>What a role may be, as items.</summary>
  private static IReadOnlyList<LayoutItem> Items(PlacementPlanner planner, string role) =>
    planner.Choose([role]).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).ToList();

  #region Choosing

  [Fact]
  public void Choose_PutsTheDrawnFirst_ThenTheLargest()
  {
    var firsts = new HashSet<string>();
    foreach (var seed in SweepSeeds.Until(Seeds, 1000, () => firsts.Count == 3))
      Furnish(planner =>
      {
        // Act: Choose a sink.
        var choice = planner.Choose(["t.sink"]);
        firsts.Add(choice[0].Key);

        // Assert: Every sink once; after the drawn one by size.
        Assert.Equal(planner.Candidates(["t.sink"]).Select(candidate => candidate.Key).Order(StringComparer.Ordinal),
          choice.Select(candidate => candidate.Key).Order(StringComparer.Ordinal));
        var sizes = choice.Skip(1).Select(candidate => LayoutItem.Of(candidate.Key, candidate.Entry)).Select(item => item.Width * item.Depth).ToList();
        Assert.Equal(sizes.OrderDescending(), sizes);
      }, seed: seed);

    // Assert: The first one is drawn.
    Assert.Equal(3, firsts.Count);
  }

  [Fact]
  public void Choose_LeavesOutWhatIsHigherThanTheRoom()
  {
    // Act: Rooms 3 cells and 2 cells high, less half the floor's and the roof's slab.
    Furnish(planner =>
    {
      Assert.Equal(3 - 0.125f - 0.15f, planner.FreeHeight, 1e-4f);
      Assert.Contains(planner.Candidates(["t.shower"]), candidate => candidate.Key == "home.bath.shower.cabin");
    }, new(3, 3, 3));
    Furnish(planner =>
    {
      // Assert: A cabin 2 m high doesn't fit under 1.725 m, a tray does.
      Assert.Equal(1.725f, planner.HeightAt(new LilPoint(1, 1, 0)), 1e-4f);
      Assert.Equal(["home.bath.shower.tray"], planner.Candidates(["t.shower"]).Select(candidate => candidate.Key));
    }, new(3, 3, 2));
  }

  [Fact]
  public void HeightAt_StopsAtASlab()
  {
    // Arrange: A slab over one cell, one cell above the floor.
    Furnish(planner =>
    {
      var editor = planner.Editor;
      var slab = planner.Context.Map.Spaces[0].GetFace(new LilFaceRef(new LilPoint(0, 0, 0), EnDimension.Z));
      editor.FillFaces(planner.SpaceId, new LilFaceRect(EnDimension.Z, 2, 1, 1, 1, 1), slab);

      // Act/Assert: Below it is lower; the room's height is that of its highest cell.
      Assert.Equal(new LilPoint(1, 1, 1), planner.TopCell(new LilPoint(1, 1, 0)));
      Assert.Equal(2 - 2 * 0.125f, planner.HeightAt(new LilPoint(1, 1, 0)), 1e-4f);
      Assert.Equal(planner.HeightAt(new LilPoint(0, 0, 0)), planner.FreeHeight);
      editor.FillFaces(planner.SpaceId, new LilFaceRect(EnDimension.Z, 2, 1, 1, 1, 1), default);
    }, new(3, 3, 3));
  }

  #endregion

  #region Placing

  [Fact]
  public void PlaceAtWall_BindsWhatItKeepsClear()
  {
    // Act: Place a toilet.
    LilEntity? toilet = null;
    var run = Furnish(planner => toilet = planner.Context.Map.Entities[planner.PlaceAtWall(Items(planner, "t.toilet"))!.Value - 1], new(3, 3, 3));

    // Assert: One reservation, bound to it, and nothing else of that kind.
    var links = run.Map.ObjectLinks.Where(link => link.Kind == EnObjectLinkKind.Bound && link.A == LilMapObjectRef.Entity(toilet!.Id)).ToList();
    var kept = run.Map.Entities[Assert.Single(links).B.Id - 1];
    Assert.Equal(EnEntityKind.Reserve, kept.Kind);
    Assert.StartsWith("reserve.clearance.", run.KeyOf(kept));
  }

  [Fact]
  public void PlaceAtWall_UntilNothingFits_KeepsAllInReach()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      var placed = 0;
      var run = Furnish(planner =>
      {
        // Act: Fill the room with washing machines and baskets until neither fits.
        while (planner.PlaceAtWall(Items(planner, placed % 3 == 2 ? "t.laundrybasket" : "t.washingmachine")) is not null && placed < 100) placed++;

        // Assert: All of them at walls; an ordinary room has nothing extra in its middle.
        Assert.All(planner.Find("t.washingmachine"), machine => Assert.NotNull(planner.WallBehind(machine.Entity)));

        // Assert: Doors and whatever is kept clear can be reached, also as another planner reads it.
        foreach (var room in new[] { planner.Room, new PlacementPlanner(planner.Context, planner.Brief, planner.Tuning).Room })
        {
          var reach = room.Reach();
          Assert.All(room.Entries, entry => Assert.True(reach.ContainsKey(entry), $"Seed {seed}: the door."));
          Assert.NotEmpty(room.Reachable);
          Assert.All(room.Reachable, group => Assert.True(group.Any(reach.ContainsKey), $"Seed {seed}: {string.Join(", ", group)}."));
        }
      }, new(4, 4, 3), seed);

      // Assert: A few fit, not a room full of them.
      Assert.True(placed is > 3 and < 30, $"Seed {seed}: {placed}. {run.Describe()}");
    }
  }

  [Fact]
  public void PlaceAtWall_RespectsWhatStandsThere()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Arrange: A map somebody else began: shower cabins in the middle of the room, put there by hand.
      var run = Furnish(planner =>
      {
        var type = CatalogEntries.AddEntityType(planner.Editor, planner.Context.Catalog, "home.bath.shower.cabin");
        foreach (var cell in new LilPoint[] { new(1, 1, 0), new(2, 1, 0) })
          planner.Editor.AddEntity(new LilEntitySpec
          {
            Kind = EnEntityKind.Prop, SpaceId = 1, Type = type, Position = new(cell.X + 0.5f, cell.Y + 0.5f, 0), Anchor = cell, Mount = EnMount.Floor,
          });

        // Act: Read the room again and furnish it.
        var next = new PlacementPlanner(planner.Context, planner.Brief, planner.Tuning);
        Assert.Contains(new LilPoint(1, 1, 0), next.Room.Held);
        BathroomFixtures.Place(next, true);
      }, new(4, 4, 3), seed);

      // Assert: All fit around them; the map is sound (Furnish).
      Assert.Equal(0, run.World.Stats.FixturesLeftOut);
    }
  }

  [Fact]
  public void Add_OntoAKeptCellOrInTheWay_IsRefused()
  {
    Furnish(planner =>
    {
      // Arrange: A room 1 cell wide with a cell at the far end that has to stay in reach.
      var far = planner.Room.Floor.OrderByDescending(cell => planner.Room.Reach().GetValueOrDefault(cell)).First();
      planner.Room.Reachable.Add([far]);
      LilEntitySpec Basket(LilPoint cell) => new()
      {
        Kind = EnEntityKind.Prop, Anchor = cell, Mount = EnMount.Floor, Position = new(cell.X + 0.5f, cell.Y + 0.5f, 0),
      };

      // Act/Assert: Nothing may block the way there, or stand on a kept cell or a door's.
      var middle = planner.Room.Floor.Single(cell => Math.Abs(cell.X - far.X) + Math.Abs(cell.Y - far.Y) == 1);
      Assert.Null(planner.Add("home.bath.laundrybasket", Basket(middle)));
      planner.Room.Reachable.Clear();
      planner.Room.Kept.Add(far);
      Assert.Null(planner.Add("home.bath.laundrybasket", Basket(far)));
      Assert.Null(planner.Add("home.bath.laundrybasket", Basket(planner.Room.Entries[0])));
      planner.Room.Kept.Clear();
      Assert.NotNull(planner.Add("home.bath.laundrybasket", Basket(far)));
      Assert.Contains(far, planner.Room.Held);
    }, new(1, 4, 3));
  }

  [Fact]
  public void Hang_OverAKeptCell_IsRefused_UpToTheHeadOfAPlayer()
  {
    for (var seed = 0; seed < Seeds; seed++)
      Furnish(planner =>
      {
        // Arrange: Keep every cell: a wall lamp claims only the wall, so the map alone would take it.
        foreach (var cell in planner.Room.Floor) planner.Room.Kept.Add(cell);

        // Act/Assert: Nothing within two cells of the floor; above that it hangs.
        Assert.Null(planner.HangAtFirst(planner.Choose(["t.lamp.wall"]), planner.ShuffledWallSpots(), 0.5f));
        Assert.Null(planner.HangAtFirst(planner.Choose(["t.lamp.wall"]), planner.ShuffledWallSpots(), 1.7f));
        Assert.NotNull(planner.HangAtFirst(planner.Choose(["t.lamp.wall"]), planner.ShuffledWallSpots(), 2.4f));
      }, new(3, 3, 3), seed);
  }

  [Fact]
  public void Add_WithItsClearanceOverAKeptCell_IsRefused()
  {
    Furnish(planner =>
    {
      // Arrange: A place for a toilet, and the cell in front of it kept.
      var item = LayoutItem.Of("home.bath.toilet", planner.Context.Catalog.Assets.Assets["home.bath.toilet"]);
      var place = new FixtureLayout(planner.Room, planner.Tuning.LayoutTries, null, planner.Accepts).Find([[item]])[0]!;
      var front = place.Front.First(cell => !place.Cells.Contains(cell));
      planner.Room.Kept.Add(front);

      // Act/Assert: Refused until the cell is given back.
      Assert.False(planner.Accepts(place));
      Assert.Null(planner.Add(place));
      planner.Room.Kept.Remove(front);
      Assert.NotNull(planner.Add(place));
    }, new(4, 4, 3));
  }

  [Fact]
  public void ClearanceOverAKeptCell_IsRefused()
  {
    for (var seed = 0; seed < Seeds; seed++)
      Furnish(planner =>
      {
        // Arrange: Keep all but one row of the room.
        foreach (var cell in planner.Room.Floor.Where(cell => cell.Y > 0)) planner.Room.Kept.Add(cell);

        // Act/Assert: The only fronts left are along the row.
        if (planner.PlaceAtWall(Items(planner, "t.toilet")) is { } id)
          Assert.All(planner.UseCells(planner.Context.Map.Entities[id - 1]), cell => Assert.Equal(0, cell.Y));
      }, new(4, 3, 3), seed);
  }

  [Fact]
  public void ForPatch_SeesOnlyThePatch_AndTellsTheWhole()
  {
    Furnish(planner =>
    {
      // Arrange: A room of several patches; something stands in the first.
      var grid = new RoomPatches(planner.Room, new LilPoint(2, 3, 3), false);
      var first = planner.ForPatch(grid.Patches[0], new(1));
      Assert.NotNull(first.PlaceAtWall(Items(first, "t.toilet")));

      // Act: Look at it from the whole room, the same patch again and another.
      var (again, other) = (planner.ForPatch(grid.Patches[0], new(2)), planner.ForPatch(grid.Patches[^1], new(3)));

      // Assert: Known everywhere but in the other patch, where nothing stands in a lane or is out of reach.
      Assert.Single(planner.Find("t.toilet"));
      Assert.Single(first.Find("t.toilet"));
      Assert.Single(again.Find("t.toilet"));
      Assert.Empty(other.Find("t.toilet"));
      Assert.NotEmpty(planner.Room.Held);
      Assert.Equal(planner.Room.Held, again.Room.Held);
      Assert.NotEmpty(planner.Room.Reachable);
      Assert.NotEmpty(again.Room.Reachable);
      Assert.DoesNotContain(planner.Room.Held, grid.Lanes.Contains);
      Assert.Throws<InvalidOperationException>(() => first.ForPatch(grid.Patches[1], new(4)));
    }, new(10, 9, 3));
  }

  [Fact]
  public void ForPatch_WithSharedLooks_ChoosesTheSame()
  {
    Furnish(planner =>
    {
      // Act: Choose sinks many times, with and without shared looks.
      var patch = new RoomPatches(planner.Room, new LilPoint(2, 3, 3), false).Patches[0];
      var looks = new Dictionary<string, IReadOnlyList<LevelGen.Internal.Theme.Selection.ThmCandidate<LevelGen.Data.Theme.Assets.ThmAsset>>>();
      var shared = Enumerable.Range(0, Seeds).Select(seed => planner.ForPatch(patch, new(seed), looks).Choose(["t.sink"])[0].Key).Distinct();
      var drawn = Enumerable.Range(0, Seeds).Select(seed => planner.ForPatch(patch, new(seed)).Choose(["t.sink"])[0].Key).Distinct();

      // Assert: One, and several.
      Assert.Single(shared);
      Assert.True(drawn.Count() > 1, "Each patch should draw for itself.");
    }, new(10, 9, 3));
  }

  #endregion

  #region Walls and doors

  [Fact]
  public void Hang_PutsTheMiddleWhereAsked_OnlyOnWalls()
  {
    Furnish(planner =>
    {
      // Act: Hang a mirror on a wall that has one, inside the room, above it, and on a side without a wall.
      var id = planner.Hang("home.bath.mirror", EnMount.YPlus, new LilPoint(1, 2, 0), 1.7f, 1.6f);
      var mirror = planner.Context.Map.Entities[id!.Value - 1];

      // Assert: On the wall's plane, turned into the room, anchored in the cell of its middle.
      Assert.Equal((new(1.7f, 3, 1.6f), new LilPoint(1, 2, 1), EnMount.YPlus), (mirror.Position, mirror.Anchor, mirror.Mount));
      Assert.Equal(EnMount.YPlus, planner.WallBehind(mirror));
      Assert.Null(planner.Hang("home.bath.mirror", EnMount.YPlus, new LilPoint(1, 2, 0), 1.7f, 3.2f));
      Assert.Null(planner.Hang("home.bath.mirror", EnMount.YPlus, new LilPoint(1, 1, 0), 1.7f, 1.6f));
      Assert.Null(planner.Hang("home.bath.mirror", EnMount.YPlus, new LilPoint(1, 2, 0), 1.8f, 1.6f)); // the first is in the way
    }, new(3, 3, 3), seed: DoorSeed(new(3, 3, 3), EnMount.YPlus));
  }

  /// <summary>A seed whose room has its door on another wall.</summary>
  private static int DoorSeed(LilPoint size, EnMount freeWall)
  {
    for (var seed = 0; ; seed++)
    {
      var isFree = false;
      RoomRun.Of(new PlannedRoomBuilder("bathroom", EnWindowWish.None, planner =>
        isFree = planner.Brief.Envelope.All(face => face.OpeningId == 0 || (face.Face.Axis, face.Inside) != (DrawnAxis(freeWall), EnFaceSide.A))), size, seed);
      if (isFree) return seed;
    }

    static EnDimension DrawnAxis(EnMount wall) => wall is EnMount.XMinus or EnMount.XPlus ? EnDimension.X : EnDimension.Y;
  }

  [Theory]
  [InlineData(3)]
  [InlineData(1)]
  public void Entries_AreInsideTheDoor_OrOppositeTheOuterWall(int height)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      IReadOnlyList<LilPoint> entries = [];
      LilFacade? facade = null;

      // Act: A room with an outer wall; one cell high it has no door.
      var run = Furnish(planner => (entries, facade) = (planner.Room.Entries, planner.Brief.Facades[0]), new(3, 4, height), seed, windows: EnWindowWish.High);

      // Assert: One cell, at the wall across from the facade.
      var entry = Assert.Single(entries);
      if (height == 3) Assert.Contains(entry, run.DoorCells);
      var rect = facade!.Rect;
      var across = rect.Axis == EnDimension.X ? entry.X : entry.Y;
      Assert.Equal(rect.Plane == 0 ? (rect.Axis == EnDimension.X ? 2 : 3) : 0, across);
    }
  }

  [Fact]
  public void Find_GivesFurnitureByTag_AndItsWall()
  {
    Furnish(planner =>
    {
      // Arrange: A toilet and a basket.
      var toilet = planner.PlaceAtWall(Items(planner, "t.toilet"))!.Value;
      var basket = planner.PlaceAtWall(Items(planner, "t.laundrybasket"))!.Value;

      // Act/Assert: Each under its role, with a wall behind it; the basket is used from the cells around it.
      var (entity, asset) = Assert.Single(planner.Find("t.toilet"));
      Assert.Equal(toilet, entity.Id);
      Assert.Contains("t.toilet", asset.Tags);
      Assert.NotNull(planner.WallBehind(entity));
      Assert.Equal(basket, Assert.Single(planner.Find("t.laundrybasket")).Entity.Id);
      Assert.Empty(planner.Find("t.tub"));
      var around = planner.UseCells(planner.Context.Map.Entities[basket - 1]);
      Assert.InRange(around.Count, 2, 6);
      Assert.All(around, cell => Assert.True(planner.Room.IsFloor(cell), $"{cell} is no floor."));
    }, new(4, 4, 3));
  }

  #endregion
}
