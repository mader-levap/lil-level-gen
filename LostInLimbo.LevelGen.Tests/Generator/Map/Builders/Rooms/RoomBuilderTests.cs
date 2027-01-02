using System.Text.RegularExpressions;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Furnishing;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Rooms;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Catalogs.Home;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Generator.Graph.GraphTestCreate;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Rooms;

/// <summary>What holds for every room builder: add a new one to <see cref="Rooms"/> and all of it is tested.</summary>
public sealed class RoomBuilderTests
{
  /// <summary>Seeds per case: enough that the door comes to every place of the small rooms.</summary>
  private const int Seeds = 12;

  /// <summary>
  /// The rooms: builder, size of the smallest normal one, floor of the usual one in cells, and the roles it can't do without; one entity of any role of a group.
  /// </summary>
  private static readonly IReadOnlyDictionary<string, (LilPoint Smallest, int Usual, string[][] Required)> Known = new Dictionary<string, (LilPoint, int, string[][])>
  {
    [BathroomBuilder.BuilderName] = (new(2, 2, 3), 6, [["t.toilet"], ["t.sink"], ["t.tub", "t.shower"]]),
    [ToiletBuilder.BuilderName] = (new(1, 2, 3), 2, [["t.toilet"], ["t.sink"]]),
  };

  /// <summary>Names of the room builders.</summary>
  public static TheoryData<string> Rooms => [.. Known.Keys];

  /// <summary>The room builders with every type of POI.</summary>
  public static TheoryData<string, EnPoiType> RoomsWithPois
  {
    get
    {
      var data = new TheoryData<string, EnPoiType>();
      foreach (var room in Known.Keys)
        foreach (var type in Enum.GetValues<EnPoiType>()) data.Add(room, type);
      return data;
    }
  }

  /// <summary>A builder by its registered name.</summary>
  private static AMapBuilder BuilderOf(string name) => MapBuilderRegistry.All.Single(builder => builder.Name == name);

  /// <summary>A graph of one node with some POIs.</summary>
  private static LilGraph GraphWith(params EnPoiType[] types) =>
    GraphFixtures.Graph([Node(1, types.Select((type, index) => Poi(1001 + index, type)).ToArray())]);

  /// <summary>
  /// Assert that everything the room can't do without stands there, once in an ordinary room, and that nothing was counted as left out.
  /// </summary>
  private static void AssertFurnished(string room, RoomRun run, string what, int most = 1)
  {
    Assert.True(run.World.Stats.FixturesLeftOut == 0, $"{what}: {run.World.Stats.FixturesLeftOut} left out. {run.Describe()}");
    foreach (var roles in Known[room].Required)
      Assert.True(roles.Sum(role => run.With(role).Count(entity => entity.Support == 0)) is var count && count >= 1 && count <= most,
        $"{what}: not 1 to {most} of {string.Join("/", roles)}. {run.Describe()}");
  }

  /// <summary>
  /// Assert that whoever enters can walk to every door, to a cell beside every POI on the floor, and to all cells furniture keeps clear.
  /// </summary>
  private static void AssertAccess(RoomRun run, string what)
  {
    var (map, space) = (run.Map, run.Map.Spaces[0]);
    // What something holds, such as paper on the wall, is a body, but takes no floor.
    var held = run.Entities.Where(entity => entity.Kind != EnEntityKind.Reserve && entity.Hold is null && (map.EntityTypes[entity.Type].Occupancy & EnOccupancy.Body) != 0)
      .SelectMany(entity => EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]).Cells()).ToHashSet();
    var doors = run.DoorCells;
    if (doors.Count == 0) return;
    var reached = new HashSet<LilPoint> { doors[0] };
    var open = new Queue<LilPoint>(reached);
    while (open.TryDequeue(out var cell))
      foreach (var next in Sides(cell).Where(next => space.GetOwner(next) != 0 && !held.Contains(next)))
        if (reached.Add(next)) open.Enqueue(next);

    Assert.All(doors, door => Assert.True(reached.Contains(door) && !held.Contains(door), $"{what}: the door at {door} is blocked. {run.Describe()}"));
    foreach (var entity in run.Entities)
    {
      if (entity.Kind == EnEntityKind.Poi && entity.Support == 0)
        Assert.True(Sides(entity.Anchor).Any(reached.Contains), $"{what}: no way to {run.KeyOf(entity)}. {run.Describe()}");
      if (entity.Kind != EnEntityKind.Reserve || (map.EntityTypes[entity.Type].Occupancy & EnOccupancy.Body) == 0) continue;
      foreach (var cell in EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]).Cells().Where(cell => cell.Z == 0))
        Assert.True(reached.Contains(cell), $"{what}: {cell}, kept by {run.KeyOf(entity)}, can't be reached. {run.Describe()}");
    }

    static IEnumerable<LilPoint> Sides(LilPoint cell) =>
      [new(cell.X - 1, cell.Y, cell.Z), new(cell.X + 1, cell.Y, cell.Z), new(cell.X, cell.Y - 1, cell.Z), new(cell.X, cell.Y + 1, cell.Z)];
  }

  #region Sizes

  /// <summary>A room builder whose room gets a second door, in a corner of a wall without one.</summary>
  /// <param name="inner">The room's builder.</param>
  /// <param name="sizeX">Size of the room along X, cells.</param>
  private sealed class WithSecondDoor(AMapBuilder inner, int sizeX) : AMapBuilder
  {
    /// <inheritdoc/>
    public override string Name => inner.Name;

    /// <inheritdoc/>
    public override RoomDemand Demand(MapBuildContext context, DemandRequest request) => inner.Demand(context, request);

    /// <inheritdoc/>
    public override int AreaSteps(MapBuildContext context, LilMapArea area) => inner.AreaSteps(context, area);

    /// <inheritdoc/>
    public override void BuildRoot(MapBuildContext context)
    {
      inner.BuildRoot(context);
      var openings = context.Map.Openings;
      var plane = openings.Any(opening => opening.Rect.Axis == EnDimension.X && opening.Rect.Plane == 0) ? sizeX : 0;
      if (openings.Any(opening => opening.Rect.Axis == EnDimension.X && opening.Rect.Plane == plane)) return; // no free wall
      context.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = new LilFaceRect(EnDimension.X, plane, 0, 0, 1, 2), Kind = EnOpeningKind.Doorway });
    }

    /// <inheritdoc/>
    public override void ExpandArea(MapBuildContext context, LilMapArea area) => inner.ExpandArea(context, area);
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_WithTwoDoors_KeepsAPathBetweenThem(string room)
  {
    var checkedRooms = 0;
    foreach (var size in new LilPoint[] { new(5, 5, 3), new(12, 9, 3) })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: A room somebody gave a second door.
        var run = RoomRun.Of(new WithSecondDoor(BuilderOf(room), size.X), size, seed);
        if (run.DoorCells.Count < 2) continue;
        checkedRooms++;

        // Assert: Reserved cells lead from one to the other, and nothing stands in them.
        var paths = run.Entities.Where(entity => run.KeyOf(entity).StartsWith(PathKeeper.KeyPrefix, StringComparison.Ordinal))
          .SelectMany(entity => EntityFootprint.Cells(entity, run.Map.EntityTypes[entity.Type]).Cells()).Concat(run.DoorCells).ToHashSet();
        var reached = new HashSet<LilPoint> { run.DoorCells[0] };
        var open = new Queue<LilPoint>(reached);
        while (open.TryDequeue(out var cell))
          foreach (var next in WallFrame.Walls.Select(side => LayoutRoom.Beside(cell, side)))
            if (paths.Contains(next) && reached.Add(next)) open.Enqueue(next);
        Assert.True(reached.Contains(run.DoorCells[1]), $"Seed {seed}: no path from {run.DoorCells[0]} to {run.DoorCells[1]}.");
        AssertAccess(run, $"{room}, seed {seed}");
      }
    Assert.True(checkedRooms > 0, "No room had two doors.");
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_FromTheSmallestSizeUp_HasAllItNeeds(string room)
  {
    // Arrange: Every size from the smallest up to 5 x 5, along either axis.
    var smallest = Known[room].Smallest;
    for (var x = 1; x <= 5; x++)
      for (var y = 1; y <= 5; y++)
      {
        if (Math.Min(x, y) < smallest.X || Math.Max(x, y) < smallest.Y) continue;
        var seeds = x * y <= 6 ? 4 * Seeds : Seeds / 2;
        for (var seed = 0; seed < seeds; seed++)
        {
          // Act: Build it.
          var what = $"{room} {x} x {y}, seed {seed}";
          var run = RoomRun.Of(BuilderOf(room), new LilPoint(x, y, 3), seed);

          // Assert: Sound, complete, usable, and every asset was there.
          run.AssertSound(what);
          AssertFurnished(room, run, what, MostSets(room, x * y));
          AssertAccess(run, what);
          run.Requests.AssertOnly(GapsOf(room, "modern")); // the default look
        }
      }
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Demand_NamesTheSmallestSize(string room)
  {
    // Act: Ask for the size of a usual room.
    var (scene, zone) = (new WallScene("bathroom", null), room["room.".Length..]);
    var demand = BuilderOf(room).Demand(scene.Context, new() { Path = HomeLooks.InBlock(zone), Tags = [$"f.{zone}", "s.room"] });

    // Assert: The smallest that always works; the usual one isn't smaller.
    Assert.Equal(Known[room].Smallest, demand.Smallest);
    Assert.True(demand.Preferred is { } usual && usual.X >= demand.Smallest!.Value.X && usual.Y >= demand.Smallest.Value.Y, $"Usual: {demand.Preferred}.");
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_OfOddSize_IsSoundWhateverFits(string room)
  {
    LilPoint[] sizes = [new(1, 1, 3), new(1, 1, 1), new(1, 10, 3), new(10, 1, 3), new(40, 40, 3), new(3, 3, 1), new(3, 4, 2), new(2, 3, 12), new(1, 2, 20)];
    foreach (var size in sizes)
      for (var seed = 0; seed < 3; seed++)
      {
        // Act: Build a room no parent would ask for.
        var what = $"{room} {size}, seed {seed}";
        var run = RoomRun.Of(BuilderOf(room), size, seed);

        // Assert: Sound; each kind that is missing is counted.
        run.AssertSound(what);
        AssertAccess(run, what);
        var missing = Known[room].Required.Count(roles => roles.All(role => run.With(role).Count == 0));
        Assert.True(missing == run.World.Stats.FixturesLeftOut, $"{what}: {missing} missing, {run.World.Stats.FixturesLeftOut} counted.");
      }
  }

  /// <summary>
  /// What a look has no asset for on purpose: only a modern one has halogen lamps, a radiator for bathrooms, shower gel, shampoo and shaving foam. Only rich homes, which
  /// these rooms aren't, have bidets.
  /// </summary>
  private static string[] GapsOf(string room, string era)
  {
    string[] bidets = room == BathroomBuilder.BuilderName ? [$"Entity {BathroomFixtures.Bidet}"] : [];
    if (era == "modern") return bidets;
    return room == BathroomBuilder.BuilderName ? [.. bidets, $"Entity {Lighting.Spotlight}", $"Entity {Radiators.BathRadiator}", $"Entity {ShowerThings.Gel}", $"Entity {ShowerThings.Shampoo}", $"Entity {SinkThings.ShavingFoam}"] : [$"Entity {Lighting.Spotlight}"];
  }

  /// <summary>Most sets of furniture in a room that isn't huge: one in an ordinary room, otherwise one per usual floor, up to four.</summary>
  private static int MostSets(string room, int cells) => cells <= 2 * Known[room].Usual ? 1 : Math.Min(4, cells / Known[room].Usual);

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_LargerThanItShouldBe_HasSeveralSets(string room)
  {
    // Arrange: All sizes up to 7 m between an ordinary and a huge room.
    EnPoiType[] types = [EnPoiType.Start, EnPoiType.Exit, EnPoiType.Goal];
    var (smallest, usual, required) = Known[room];
    var (all, full) = (0, 0);
    for (var x = smallest.X; x <= 7; x++)
      for (var y = x; y <= 7; y++)
      {
        if (x * y <= 2 * usual || x * y >= Math.Max(26, 5 * usual)) continue;
        for (var seed = 0; seed < Seeds; seed++)
        {
          // Act: Build it along either axis, in all eras, with POIs every other time where they have a place.
          var (hasPois, era) = (x > 1 && seed % 2 == 1, HomeLooks.Eras[seed / 2 % HomeLooks.Eras.Count]);
          var size = seed % 4 < 2 ? new LilPoint(x, y, 3) : new LilPoint(y, x, 3);
          var what = $"{room} {size}, seed {seed}";
          var run = RoomRun.Of(BuilderOf(room), size, seed, era, graph: GraphWith(types), usesGraph: hasPois);

          // Assert: Sound, everything in reach, no kind missing and not too many sets, all POIs there, no asset missing. POIs come first, so
          // below 16 cells they may leave no space for a fixture.
          run.AssertSound(what);
          AssertAccess(run, what);
          if (!hasPois || x * y >= 16) AssertFurnished(room, run, what, MostSets(room, x * y));
          Assert.Equal(hasPois ? types.Length : 0, run.Entities.Count(entity => entity.Kind == EnEntityKind.Poi));
          run.Requests.AssertOnly(GapsOf(room, era));

          // Assert: Halogens where the look has them, as in ordinary rooms.
          var (spots, lamps) = (run.With(Lighting.Spotlight).Count, run.With(Lighting.CeilingLamp).Count);
          Assert.True(era == "modern" ? spots >= 2 && lamps == 0 : spots == 0 && lamps > 0, $"{what}: {spots} halogens, {lamps} ceiling lamps.");

          if (hasPois || x == 1) continue; // little space for a second set
          all++;
          if (required.All(roles => roles.Sum(role => run.With(role).Count(entity => entity.Support == 0)) >= 2)) full++;
        }
      }

    // Assert: Nearly always at least two of everything.
    Assert.True(all > 0 && full >= all * 0.9, $"{full} of {all} rooms have two sets or more.");
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_FarTooLarge_IsSoundAndHasEveryKind(string room)
  {
    EnPoiType[] types = [EnPoiType.Start, EnPoiType.Exit, EnPoiType.Goal, EnPoiType.Solution];
    var cases = new (LilPoint, int)[] { (new(6, 6, 3), 30), (new(5, 20, 3), 30), (new(12, 16, 4), 24), (new(9, 7, 8), 12), (new(40, 40, 3), 6) };
    foreach (var (size, seeds) in cases)
      for (var seed = 0; seed < seeds; seed++)
      {
        // Act: Build it, with POIs every other time, in all eras.
        var what = $"{room} {size}, seed {seed}";
        var hasPois = seed % 2 == 1;
        var run = RoomRun.Of(BuilderOf(room), size, seed, era: HomeLooks.Eras[seed % HomeLooks.Eras.Count], graph: GraphWith(types), usesGraph: hasPois);

        // Assert: Sound, everything in reach, no kind missing, all POIs there, no asset missing.
        run.AssertSound(what);
        AssertAccess(run, what);
        Assert.True(run.World.Stats.FixturesLeftOut == 0, $"{what}: {run.World.Stats.FixturesLeftOut} kinds left out.");
        Assert.All(Known[room].Required, roles => Assert.True(roles.Any(role => run.With(role).Count > 0), $"{what}: none of {string.Join("/", roles)}."));
        Assert.Equal(hasPois ? types.Length : 0, run.Entities.Count(entity => entity.Kind == EnEntityKind.Poi));
        run.Requests.AssertOnly(GapsOf(room, HomeLooks.Eras[seed % HomeLooks.Eras.Count]));

        // Assert: Ordinary lamps in every era.
        Assert.True(run.With(Lighting.CeilingLamp).Count > 0 && run.With(Lighting.Spotlight).Count == 0, $"{what}: halogens, or no ceiling lamp.");
      }
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_FarTooLarge_ComesInManyWays_TheSameForASeed(string room)
  {
    // Act: Many rooms of one size, one of them twice.
    var runs = Enumerable.Range(0, 40).Select(seed => RoomRun.Of(BuilderOf(room), new(12, 10, 3), seed)).ToList();
    DeepAssert.Equal(runs[3].Map, RoomRun.Of(BuilderOf(room), new(12, 10, 3), 3).Map);

    // Assert: Some nearly empty, more of them full, and dividing walls in some.
    var toilets = runs.Select(run => run.With("t.toilet").Count).ToList();
    Assert.InRange(toilets.Count(count => count <= 3), 6, 24);
    Assert.InRange(toilets.Count(count => count >= 5), 14, 34);
    bool HasInnerWall(RoomRun run) => new LilBox(new LilPoint(1, 1, 0), new LilPoint(11, 9, 1)).Cells()
      .Any(cell => new[] { EnDimension.X, EnDimension.Y }.Any(axis => run.Map.Spaces[0].GetFace(new LilFaceRef(cell, axis)).BoundaryType != 0));
    Assert.InRange(runs.Count(HasInnerWall), 8, 32);
  }

  #endregion

  #region Look and steps

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_OfEveryEra_FindsAllAssets(string room)
  {
    foreach (var era in HomeLooks.Eras)
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Build the usual room.
        var what = $"{room}, {era}, seed {seed}";
        var run = RoomRun.Of(BuilderOf(room), seed: seed, era: era);

        // Assert: Sound and complete, with light, and the catalog had everything.
        run.AssertSound(what);
        AssertFurnished(room, run, what);
        var (spots, lamps) = (run.With(Lighting.Spotlight).Count, run.With("t.lamp").Count);
        Assert.True(era == "modern" ? spots >= 2 && lamps == spots : spots == 0 && lamps == 1, $"{what}: {spots} halogens, {lamps} lamps.");
        run.Requests.AssertOnly(GapsOf(room, era));
      }
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_AfterItsFirstStep_IsSound(string room)
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Stop after the root's step and the first of the room.
      var run = RoomRun.Of(BuilderOf(room), seed: seed, steps: 2);

      // Assert: The furniture stands, the lamps don't hang yet, and the map is sound as it is.
      Assert.Equal((EnAreaState.Building, 1), (run.Map.Areas[0].State, run.Map.Areas[0].Stage));
      AssertFurnished(room, run, $"{room}, seed {seed}");
      Assert.Empty(run.With("t.lamp"));
      run.AssertSound($"{room}, seed {seed}");
    }
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_WithTheSameSeed_IsTheSame(string room)
  {
    // Act: Build a room twice, and one of another seed.
    var (first, second, other) = (Build(5), Build(5), Build(6));
    RoomRun Build(long seed) => RoomRun.Of(BuilderOf(room), new(3, 4, 3), seed);

    // Assert: Equal, and the seed matters.
    DeepAssert.Equal(first.Map, second.Map);
    Assert.NotEqual(first.Describe(), other.Describe());
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_WithTheDebugCatalog_LeavesOutWhatTheThemeLacks(string room)
  {
    // Act: Build with a theme that has no sanitary ware at all.
    var run = RoomRun.Of(BuilderOf(room), catalog: DebugThemeCatalog.Shared);

    // Assert: A sound room without it; every missing thing is counted.
    run.AssertSound(room);
    Assert.Equal(Known[room].Required.Length, run.World.Stats.FixturesLeftOut);
  }

  [Fact]
  public void NoRoomBuilder_NamesASubtheme()
  {
    // Arrange: The builders' code, found from the solution's folder.
    var root = new DirectoryInfo(AppContext.BaseDirectory);
    while (root is not null && !File.Exists(Path.Combine(root.FullName, "LostInLimbo.slnx"))) root = root.Parent;
    var builders = Path.Combine(root!.FullName, "LostInLimbo.LevelGen", "Internal", "Generator", "Map", "Builders");
    var files = new[] { "Rooms", Path.Combine("Parts", "Furnishing") }
      .SelectMany(folder => Directory.GetFiles(Path.Combine(builders, folder), "*.cs")).ToList();
    var names = HomeLooks.Theme.Subthemes.Keys.Append(HomeLooks.Theme.Key).ToList();

    // Assert: No text in it is a theme or subtheme: looks come from the path alone.
    Assert.NotEmpty(files);
    Assert.NotEmpty(names);
    foreach (var file in files)
      foreach (var name in names)
        Assert.False(Regex.IsMatch(File.ReadAllText(file), $"\"{Regex.Escape(name)}\""), $"{Path.GetFileName(file)} names '{name}'.");
  }

  #endregion

  #region POIs

  [Theory]
  [MemberData(nameof(RoomsWithPois))]
  public void Room_OfTheSmallestSize_HoldsAnyPoi(string room, EnPoiType type)
  {
    var sizes = new[] { Known[room].Smallest, new(2, 3, 3), new(4, 4, 3) };
    foreach (var size in sizes)
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Build the room with one POI.
        var what = $"{room} {size} with {type}, seed {seed}";
        var run = RoomRun.Of(BuilderOf(room), size, seed, graph: GraphWith(type), usesGraph: true);

        // Assert: It stands there and can be reached; the graph is kept.
        run.AssertSound(what);
        Assert.True(run.Entities.Count(entity => entity.Kind == EnEntityKind.Poi) == 1, $"{what}: {run.Describe()}");
        AssertAccess(run, what);
        BuilderInvariants.AssertHold(run.World);
        Assert.DoesNotContain(run.Entities, entity => run.KeyOf(entity).StartsWith("reserve.poi", StringComparison.Ordinal));
      }
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_WithSeveralPois_HoldsThemAll(string room)
  {
    EnPoiType[][] cases =
    [
      [EnPoiType.Start, EnPoiType.Exit], [EnPoiType.Goal, EnPoiType.OptionalGoal, EnPoiType.Exit], [EnPoiType.Goal, EnPoiType.Solution, EnPoiType.OptionalGoal],
      [EnPoiType.Start, EnPoiType.Exit, EnPoiType.Goal, EnPoiType.Solution],
    ];
    foreach (var types in cases)
      foreach (var size in new LilPoint[] { new(2, 3, 3), new(3, 3, 3), new(5, 4, 3) })
        for (var seed = 0; seed < Seeds; seed++)
        {
          // Act: Build it.
          var what = $"{room} {size} with {string.Join(", ", types)}, seed {seed}";
          var run = RoomRun.Of(BuilderOf(room), size, seed, graph: GraphWith(types), usesGraph: true);

          // Assert: All of them, each to be reached.
          run.AssertSound(what);
          Assert.True(run.Entities.Count(entity => entity.Kind == EnEntityKind.Poi) == types.Length, $"{what}: {run.Describe()}");
          AssertAccess(run, what);
          BuilderInvariants.AssertHold(run.World);
        }
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_LargeEnough_HoldsPoisBesideAllItNeeds(string room)
  {
    const int rooms = 3 * Seeds;
    var incomplete = 0;
    for (var seed = 0; seed < rooms; seed++)
    {
      // Act: Build a spacious room with four POIs.
      var what = $"{room}, seed {seed}";
      var run = RoomRun.Of(BuilderOf(room), new(4, 4, 3), seed, usesGraph: true,
        graph: GraphWith(EnPoiType.Start, EnPoiType.Exit, EnPoiType.Goal, EnPoiType.Solution));

      // Assert: All it needs is there as well. POIs come first, so now and then they leave no space for a fixture, which is counted then.
      run.AssertSound(what);
      if (run.World.Stats.FixturesLeftOut > 0) incomplete++;
      else AssertFurnished(room, run, what, MostSets(room, 16));
    }

    // Assert: That is rare.
    Assert.True(incomplete <= rooms / 6, $"{room}: {incomplete} of {rooms} are incomplete.");
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_WithoutACellForAPoi_Fails(string room)
  {
    // Act: One cell, where the door is.
    var run = RoomRun.Of(BuilderOf(room), new(1, 1, 3), graph: GraphWith(EnPoiType.Goal), usesGraph: true);

    // Assert: The run ends with a reason.
    Assert.Contains("has no room for its 1 POIs", run.Failure);
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_WhoseThemeHasNoPois_Fails(string room)
  {
    // Act: The debug catalog has no assets for POIs.
    var run = RoomRun.Of(BuilderOf(room), graph: GraphWith(EnPoiType.Goal), usesGraph: true, catalog: DebugThemeCatalog.Shared);

    // Assert: The message names what is missing.
    Assert.Contains("its theme has no asset 'g.poi.goal'", run.Failure);
  }

  [Theory]
  [MemberData(nameof(Rooms))]
  public void Room_StartedAlone_IgnoresALargeGraph(string room)
  {
    // Act: Build the same room without a graph and with a large one it isn't told to use.
    var (alone, beside) = (RoomRun.Of(BuilderOf(room)), RoomRun.Of(BuilderOf(room), graph: GraphFixtures.Chain()));

    // Assert: The same room, without POIs.
    Assert.Equal(alone.Describe(), beside.Describe());
    Assert.DoesNotContain(beside.Entities, entity => entity.Kind == EnEntityKind.Poi);
    AssertFurnished(room, beside, room);
  }

  #endregion
}
