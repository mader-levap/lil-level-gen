using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Catalogs.Home;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Framework;

/// <summary>Tests <see cref="StandaloneStart"/> with empty rooms, mostly in home's look.</summary>
public sealed class StandaloneStartTests
{
  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 24;

  /// <summary>A config with a start and a seed.</summary>
  private static CnfLevelGeneration Config(CnfMapStart? start = null, long seed = 1, CnfStyle? style = null)
  {
    var config = CnfLevelGeneration.Default;
    return config with { General = config.General with { Seed = seed }, Map = config.Map with { Start = start ?? new CnfMapStart() },
      Style = style ?? CnfStyle.Default };
  }

  /// <summary>Build a room alone.</summary>
  private static StandaloneRun Run(EmptyRoomBuilder builder, CnfMapStart? start = null, long seed = 1, LilGraph? graph = null,
    ThmCatalog? catalog = null, CnfStyle? style = null) =>
    StandaloneRun.Of(builder, graph: graph, catalog: catalog ?? HomeCatalog.Shared, config: Config(start, seed, style));

  /// <summary>The only area of a run's map.</summary>
  private static LilMapArea RoomOf(StandaloneRun run) => Assert.Single(run.World.Map.Areas);

  /// <summary>Theme path of the room, as text.</summary>
  private static string PathOf(StandaloneRun run)
  {
    var (map, room) = (run.World.Map, RoomOf(run));
    return string.Join("/", new[] { room.Theme, room.Subtheme, room.Zone }.Select(id => id == 0 ? "-" : map.Strings[id]));
  }

  /// <summary>Tags of the room, sorted.</summary>
  private static IEnumerable<string> TagsOf(StandaloneRun run) => RoomOf(run).Tags.Select(id => run.World.Map.Strings[id]).Order(StringComparer.Ordinal);

  /// <summary>Key of the boundary type on a face.</summary>
  private static string TypeAt(LilMap map, LilFaceRef face) => map.Strings[map.BoundaryTypes[map.Spaces[0].GetFace(face).BoundaryType].Key];

  /// <summary>Realize and validate a run's map: no issues, and nothing drawn in place of a missing asset.</summary>
  private static void AssertSound(StandaloneRun run, ThmCatalog catalog, CnfStyle style)
  {
    var map = run.World.Map;
    MapRealizer.Realize(new LevelGen.Api.Editor.LevelMapEditor(map, 1), catalog, style);
    IssueAssert.Clean(new MapValidator(map, CnfValidMapOpt.Default with { MaxIssuesPerCode = 0 }, catalog).Validate());
    Assert.DoesNotContain(map.Pieces, piece => RealizerMaps.KeyOf(map, piece) == DebugKeys.Missing);
  }

  #region Look

  [Theory]
  [InlineData(null, null, null, "home/block/living")]
  [InlineData("home", null, null, "home/block/living")]
  [InlineData("home", "block", null, "home/block/living")]
  [InlineData("home", null, "study", "home/block/study")]
  [InlineData("HOME", "Block", "STUDY", "home/block/study")]
  public void Path_IsWhatTheStartNames_AndDrawnOtherwise(string? theme, string? subtheme, string? zone, string expected)
  {
    // Act: Start a living room.
    var run = Run(EmptyRoomBuilder.Living, new CnfMapStart { Theme = theme, Subtheme = subtheme, Zone = zone });

    // Assert: Upper and lower case don't matter.
    Assert.Equal(expected, PathOf(run), ignoreCase: true);
  }

  [Fact]
  public void Zone_ThatTheThemeLacks_IsLeftOut()
  {
    // Act: Start a room of a function home has no zone for, and one whose second function it knows.
    var unknown = Run(new EmptyRoomBuilder(["f.sauna"], RoomDemand.Any));
    var second = Run(new EmptyRoomBuilder(["f.sauna", "f.bathroom"], RoomDemand.Any));

    // Assert: No zone, and the known one.
    Assert.Equal("home/block/-", PathOf(unknown));
    Assert.Equal("home/block/bathroom", PathOf(second));
  }

  /// <summary>Home with a second, much more frequent subtheme that has only halls.</summary>
  private static ThmCatalog WithHallsOnly()
  {
    var home = HomeCatalog.Shared;
    var theme = home.Themes[HomeCatalog.ThemeKey];
    var subthemes = new Dictionary<string, ThmSubtheme>(theme.Subthemes) { ["halls"] = new() { Weight = 1000f, Zones = ["hall"] } };
    return ThmCatalog.Create(home.Assets, home.Degeneration, [theme with { Subthemes = subthemes }]);
  }

  [Fact]
  public void Subtheme_AllowsTheZone()
  {
    // Arrange: A subtheme that is nearly always drawn, but has no living rooms.
    var catalog = WithHallsOnly();
    var onlyHalls = new CnfStyle { Themes = [new CnfStyleTheme { Theme = "home", Subthemes = new Dictionary<string, float> { ["halls"] = 1f } }] };

    // Act/Assert: Drawn for a hall; passed over for a living room, also when the style has no other.
    Assert.Equal("home/halls/hall", PathOf(Run(new EmptyRoomBuilder(["f.hall"], RoomDemand.Any), catalog: catalog)));
    Assert.Equal("home/block/living", PathOf(Run(EmptyRoomBuilder.Living, catalog: catalog)));
    Assert.Equal("home/-/living", PathOf(Run(EmptyRoomBuilder.Living, catalog: catalog, style: onlyHalls)));

    // Act/Assert: Named by the start, it stays, and the zone goes.
    Assert.Equal("home/halls/-", PathOf(Run(EmptyRoomBuilder.Living, new CnfMapStart { Theme = "home", Subtheme = "halls" }, catalog: catalog)));
  }

  [Fact]
  public void Tags_OfTheStart_ReplaceTheFunction()
  {
    // Act: Start with other tags, with and without a function.
    var boiler = Run(EmptyRoomBuilder.Bathroom, new CnfMapStart { Tags = ["m.old", "f.boiler"] });
    var old = Run(EmptyRoomBuilder.Bathroom, new CnfMapStart { Tags = ["m.old", "s.room"] });

    // Assert: A function takes the place of the builder's, and brings its zone; other tags join it, each once.
    Assert.Equal(["f.boiler", "m.old", "s.room"], TagsOf(boiler));
    Assert.Equal("home/block/boiler", PathOf(boiler));
    Assert.Equal(["f.bathroom", "m.old", "s.room"], TagsOf(old));
  }

  [Fact]
  public void PossibleTags_AreDrawn_UnlessTheStartNamesThem()
  {
    // Arrange: A room that always, never and sometimes has a tag.
    var builder = new EmptyRoomBuilder(["f.bathroom"], RoomDemand.Any, possible: [new("m.always", 1f), new("m.never", 0f), new("m.some", 0.5f)]);
    var some = 0;
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Start it twice as it is, and with the tags it might not get.
      var (drawn, again) = (Run(builder, seed: seed), Run(builder, seed: seed));
      Assert.Equal(TagsOf(drawn), builder.Asked!.Tags.Order(StringComparer.Ordinal));
      var named = Run(builder, new CnfMapStart { Tags = ["m.never", "m.some"] }, seed);

      // Assert: By chance, the same for the same seed; what the start names is there, once.
      Assert.Contains("m.always", TagsOf(drawn));
      Assert.DoesNotContain("m.never", TagsOf(drawn));
      Assert.Equal(TagsOf(drawn), TagsOf(again));
      Assert.Equal(["f.bathroom", "m.always", "m.never", "m.some"], TagsOf(named));
      if (TagsOf(drawn).Contains("m.some")) some++;
    }
    Assert.True(some is > 0 and < Seeds, $"{some} of {Seeds}.");
  }

  #endregion

  #region Size and demand

  [Fact]
  public void Size_IsThatOfTheStart_ThenOfTheBuilder()
  {
    // Arrange: Demands with less and less in them.
    var (smallest, preferred) = (new LilPoint(2, 3, 3), new LilPoint(5, 4, 3));
    LilBox BoxOf(RoomDemand demand, LilPoint? size = null) =>
      RoomOf(Run(new EmptyRoomBuilder(["f.living"], demand), new CnfMapStart { Size = size })).Bounds!.Value;

    // Act/Assert: Always from the first cell on.
    Assert.Equal(new LilBox(default, new LilPoint(7, 1, 2)), BoxOf(new RoomDemand { Smallest = smallest, Preferred = preferred }, new LilPoint(7, 1, 2)));
    Assert.Equal(new LilBox(default, preferred), BoxOf(new RoomDemand { Smallest = smallest, Preferred = preferred }));
    Assert.Equal(new LilBox(default, smallest), BoxOf(new RoomDemand { Smallest = smallest }));
    Assert.Equal(new LilBox(default, MapBuilderTuning.Default.FallbackRoomSize), BoxOf(RoomDemand.Any));
  }

  [Fact]
  public void Demand_IsAskedForTheRealRoom()
  {
    // Arrange: A graph of one node, and tags of the start.
    var builder = new EmptyRoomBuilder(["f.living", "s.room"], RoomDemand.Any);
    var graph = GraphFixtures.OneNode();

    // Act: Start with them.
    var run = Run(builder, new CnfMapStart { Tags = ["f.bathroom"], UseGraph = true }, graph: graph);

    // Assert: The builder was told what it will get.
    Assert.Equal([graph.Nodes[0].Id], builder.Asked!.NodeIds);
    Assert.Equal(TagsOf(run), builder.Asked.Tags.Order(StringComparer.Ordinal));
    Assert.Equal(("home", "block", "bathroom"), (builder.Asked.Path!.Value.Theme, builder.Asked.Path.Value.Subtheme, builder.Asked.Path.Value.Zone));
  }

  #endregion

  #region Walls and openings

  [Fact]
  public void RoomWithWindows_HasAFacadeOppositeItsEntrance()
  {
    var fronts = new HashSet<(EnDimension, EnFaceSide)>();
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Start a living room.
      var run = Run(EmptyRoomBuilder.Living, seed: seed);
      var (map, room) = (run.World.Map, RoomOf(run));
      var facade = Assert.Single(room.Facades);
      fronts.Add((facade.Rect.Axis, facade.Front));

      // Assert: The facade is a whole side of the room, and only it has an outer wall.
      var context = room.Bounds!.Value;
      Assert.Equal(facade.Rect.Axis == EnDimension.X ? context.Size.Y : context.Size.X, facade.Rect.SizeU);
      foreach (var cell in context.Cells())
        foreach (var mount in new[] { EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus })
        {
          var (face, side) = FaceAddressing.FaceOf(cell, mount);
          if (context.Contains(face.GetCell(side.Opposite()))) continue;
          Assert.Equal(facade.Rect.Contains(face) ? "wall.exterior" : "wall.partition", TypeAt(map, face));
        }

      // Assert: The entrance is opposite, a door nobody can pass; everything else are windows in the facade.
      var door = Assert.Single(map.Openings, opening => opening.Kind == EnOpeningKind.Doorway);
      Assert.Equal((facade.Rect.Axis, EnOpeningPass.None, 0), (door.Rect.Axis, door.PassableFrom, door.PassageId));
      Assert.NotEqual(facade.Rect.Plane, door.Rect.Plane);
      Assert.Equal("home.door.interior", map.Strings[door.Asset]);
      Assert.Single(map.Entities, entity => entity.Kind == EnEntityKind.Reserve);
      var windows = map.Openings.Where(opening => opening.Kind == EnOpeningKind.Window).ToList();
      Assert.True(windows.Count >= facade.Bays.Count, $"{windows.Count} windows in {facade.Bays.Count} bays.");
      Assert.All(windows, window => Assert.True(facade.Rect.Contains(window.Rect) && window.DressingBack != 0, $"Window {window.Id} is elsewhere or bare."));
    }

    // Assert: Every side comes up.
    Assert.Equal(4, fronts.Count);
  }

  [Fact]
  public void RoomWithoutWindows_HasInnerWallsOnly()
  {
    var doors = new HashSet<(EnDimension, int)>();
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Start a storage room.
      var run = Run(new EmptyRoomBuilder(["f.storage"], new RoomDemand { Preferred = new(3, 3, 3) }), seed: seed);
      var map = run.World.Map;

      // Assert: No facade, and one opening, the entrance.
      Assert.Empty(RoomOf(run).Facades);
      Assert.DoesNotContain("wall.exterior", map.Strings);
      var door = Assert.Single(map.Openings);
      doors.Add((door.Rect.Axis, door.Rect.Plane));

      // Assert: A floor below, and a roof above, since nothing is there.
      Assert.Equal("slab.floor", TypeAt(map, new LilFaceRef(new LilPoint(1, 1, 0), EnDimension.Z)));
      Assert.Equal("slab.roof", TypeAt(map, new LilFaceRef(new LilPoint(1, 1, 3), EnDimension.Z)));
    }

    // Assert: Every side comes up.
    Assert.Equal(4, doors.Count);
  }

  [Fact]
  public void WindowChance_DecidesWhetherThereIsAFacade()
  {
    // Arrange: A room that wants windows, with a chance.
    int CountFacades(float chance) => Enumerable.Range(0, Seeds).Count(seed =>
    {
      var demand = new RoomDemand { Preferred = new(4, 4, 3), Windows = EnWindowWish.Large, WindowChance = chance };
      var run = Run(new EmptyRoomBuilder(["f.living"], demand), seed: seed);
      var hasFacade = RoomOf(run).Facades.Count > 0;

      // Assert: Never an outer wall without a window, nor the other way round.
      Assert.Equal(hasFacade, run.World.Map.Openings.Any(opening => opening.Kind == EnOpeningKind.Window));
      Assert.Equal(hasFacade, run.World.Map.Strings.Contains("wall.exterior"));
      return hasFacade;
    });

    // Act/Assert: None, all, or some.
    Assert.Equal(0, CountFacades(0f));
    Assert.Equal(Seeds, CountFacades(1f));
    Assert.InRange(CountFacades(0.5f), 1, Seeds - 1);
  }

  [Fact]
  public void DrawWindows_DrawsOnlyWhenThereIsAChoice()
  {
    // Arrange: Windows for certain, none wanted, and an even chance.
    var sure = new RoomDemand { Windows = EnWindowWish.Large };
    var none = new RoomDemand { WindowChance = 0.5f };
    var maybe = sure with { WindowChance = 0.5f };

    // Act: Draw each, then a number, which shows whether the sequence has moved.
    (RoomDemand Drawn, int Next) Draw(RoomDemand demand)
    {
      var random = new SeededRandom(5);
      return (demand.DrawWindows(random), random.NextInt(1_000_000));
    }
    var untouched = new SeededRandom(5).NextInt(1_000_000);

    // Assert: Other rooms are the same as without a chance.
    Assert.Equal((sure, untouched), Draw(sure));
    Assert.Equal((none, untouched), Draw(none));
    Assert.NotEqual(untouched, Draw(maybe).Next);
  }

  [Fact]
  public void Facade_TakesASideLongEnoughForABay()
  {
    for (var seed = 0; seed < Seeds; seed++)
    {
      // Act: Start a room of 1 x 10 cells.
      var facade = Assert.Single(RoomOf(Run(EmptyRoomBuilder.Living, new CnfMapStart { Size = new(1, 10, 3) }, seed)).Facades);

      // Assert: One of its long sides.
      Assert.Equal((EnDimension.X, 10), (facade.Rect.Axis, facade.Bays.Sum()));
    }

    // Act/Assert: Without such a side there is a facade all the same, only without bays.
    var tiny = Assert.Single(RoomOf(Run(EmptyRoomBuilder.Living, new CnfMapStart { Size = new(1, 1, 3) })).Facades);
    Assert.Empty(tiny.Bays);
  }

  #endregion

  #region Graph

  [Theory]
  [InlineData(null, false)]
  [InlineData(false, false)]
  [InlineData(true, true)]
  public void Graph_IsUsedOnlyWhenAskedFor(bool? useGraph, bool isUsed)
  {
    // Act: Start a room with a graph of one node, which holds the start and the exit.
    var graph = GraphFixtures.OneNode();
    var room = RoomOf(Run(EmptyRoomBuilder.Living, new CnfMapStart { UseGraph = useGraph }, graph: graph));

    // Assert: The room holds the node and its POIs, or nothing.
    Assert.Equal(isUsed ? [graph.Nodes[0].Id] : [], room.GraphNodeIds);
    Assert.Equal(isUsed ? graph.Nodes[0].Pois.Select(poi => poi.Id).Order() : [], room.PoiIds);
  }

  [Fact]
  public void Graph_OfSeveralNodes_FailsTheRun_UnlessItIsIgnored()
  {
    // Arrange: A room for a graph of four nodes.
    var world = new LilWorld { Meta = new LilWorldMeta { Catalog = HomeCatalog.Shared }, Graph = GraphFixtures.Chain() };
    var builder = EmptyRoomBuilder.Living;

    // Act: Build it.
    var result = new MapGenerator(Config(new CnfMapStart { UseGraph = true }), world, builder, _ => builder).ExecuteStep();

    // Assert: The run fails and says why; nothing was built.
    Assert.Equal(EnGenerationOutcome.BuildFailed, result.Outcome);
    Assert.Contains("has 4", Assert.Single(result.Result.Issues).Message);
    Assert.Empty(world.Map.Spaces);

    // Act/Assert: Ignoring the graph works.
    Assert.Empty(RoomOf(Run(builder, graph: GraphFixtures.Chain())).GraphNodeIds);
  }

  #endregion

  #region Whole rooms

  /// <summary>Every era.</summary>
  public static TheoryData<string> Eras => new(HomeLooks.Eras);

  [Theory]
  [MemberData(nameof(Eras))]
  public void EmptyRoom_IsSound_InEveryEra(string era)
  {
    var style = HomeLooks.StyleOf(era);
    foreach (var builder in new[] { EmptyRoomBuilder.Living, EmptyRoomBuilder.Bathroom })
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Start the room, twice.
        var run = Run(builder, seed: seed, style: style);
        var again = Run(builder, seed: seed, style: style);

        // Assert: Both are the same, nothing is wrong or missing, and the catalog had an answer to everything.
        DeepAssert.Equal(run.World.Map, again.World.Map);
        AssertSound(run, HomeCatalog.Shared, style);
        run.Requests.AssertOnly();
      }
  }

  [Theory]
  [InlineData(1, 1, 3)]
  [InlineData(1, 1, 1)]
  [InlineData(1, 10, 3)]
  [InlineData(10, 1, 3)]
  [InlineData(5, 4, 1)]
  [InlineData(5, 4, 2)]
  [InlineData(2, 2, 30)]
  [InlineData(40, 40, 3)]
  public void EmptyRoom_OfAnySize_IsSound(int sizeX, int sizeY, int sizeZ)
  {
    foreach (var builder in new[] { EmptyRoomBuilder.Living, EmptyRoomBuilder.Bathroom })
      for (var seed = 0; seed < 4; seed++)
      {
        // Act: Start the room.
        var run = Run(builder, new CnfMapStart { Size = new(sizeX, sizeY, sizeZ) }, seed);

        // Assert: Nothing is wrong; it has an entrance where a door fits.
        AssertSound(run, HomeCatalog.Shared, CnfStyle.Default);
        Assert.Equal(sizeZ >= 3 ? 1 : 0, run.World.Map.Openings.Count(opening => opening.Kind == EnOpeningKind.Doorway));
      }
  }

  [Fact]
  public void EmptyRoom_WithTheDebugCatalog_TakesItsDefaults()
  {
    // Act: Start a room with a catalog whose windows have no tags for their size.
    var run = Run(EmptyRoomBuilder.Living, catalog: DebugThemeCatalog.Shared);

    // Assert: Its default door and window.
    AssertSound(run, DebugThemeCatalog.Shared, CnfStyle.Default);
    Assert.Equal([DebugKeys.Door, DebugKeys.Window],
      run.World.Map.Openings.Select(opening => run.World.Map.Strings[opening.Asset]).Distinct().Order(StringComparer.Ordinal));
  }

  #endregion
}
