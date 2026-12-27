using System.Numerics;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Graph.En;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts.Structure;
using LostInLimbo.LevelGen.Support.Catalogs;
using LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts.Structure;

/// <summary>Tests <see cref="OpeningCutter"/> with home's doors and windows.</summary>
public static class OpeningCutterTests
{
  /// <summary>Keys of home's openings.</summary>
  private const string InteriorDoor = "home.door.interior", BathroomDoor = "home.door.bathroom",
    Large = "home.window.2x2", Narrow = "home.window.1x2", High = "home.window.high";

  /// <summary>Seeds of tests that draw.</summary>
  private const int Seeds = 30;

  /// <summary>Home's catalog with other assets.</summary>
  private static ThmCatalog CatalogWith(Action<Dictionary<string, ThmAsset>> change)
  {
    var home = HomeCatalog.Shared;
    var assets = home.Assets.Assets.ToDictionary(entry => entry.Key, entry => entry.Value);
    change(assets);
    return ThmCatalog.Create(home.Assets with { Assets = assets }, home.Degeneration, home.Themes.Values);
  }

  /// <summary>Tests of doors.</summary>
  public sealed class Doors
  {
    /// <summary>Cut a door into the scene's wall, or a part of it.</summary>
    private static int? Cut(WallScene scene, int passage = 0, string[]? require = null, EnBoundaryRole? role = null, int minU = 0, int? sizeU = null) =>
      OpeningCutter.CutDoor(scene.Context,
        new DoorRequest
        {
          SpaceId = WallScene.SpaceId, Walls = [scene.Wall with { MinU = minU, SizeU = sizeU ?? scene.Wall.SizeU - minU }], PassageId = passage,
          Require = require ?? [], Role = role,
        }, MapBuilderTuning.Default);

    /// <summary>Cut a door that must fit.</summary>
    private static LilOpening MustCut(WallScene scene, int passage = 0, string[]? require = null, EnBoundaryRole? role = null, int minU = 0, int? sizeU = null)
    {
      var id = Cut(scene, passage, require, role, minU, sizeU);
      Assert.True(id is not null, "No door was cut.");
      return scene.Opening(id.Value);
    }

    /// <summary>Plan a passage between the rooms.</summary>
    private static int Plan(WallScene scene, int from = WallScene.RoomA, EnPassageDirection direction = EnPassageDirection.Bidirectional,
      EnPassageKind kind = EnPassageKind.Door, bool isSecret = false, Guid? edge = null) =>
      scene.Editor.AddPassage(new LilPassageSpec
      {
        AreaA = from, AreaB = WallScene.RoomA + WallScene.RoomB - from, Kind = kind, Direction = direction, Secret = isSecret, GraphEdgeId = edge,
      });

    #region Where

    [Fact]
    public void Columns_AreTriedFromBesideTheCorners_ToTheCornersLast()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: A wall of six columns.
        var scene = new WallScene("living", "hall", length: 6, seed: seed);

        // Act: Cut doors until the wall is full.
        var columns = Enumerable.Range(0, 6).Select(_ => MustCut(scene).Rect.MinU).ToList();

        // Assert: First one cell from a corner, then the middle, then the corners.
        Assert.Equal([1, 4], columns.Take(2).Order());
        Assert.Equal([2, 3], columns.Skip(2).Take(2).Order());
        Assert.Equal([0, 5], columns.Skip(4).Order());
        Assert.Null(Cut(scene));
      }
    }

    [Fact]
    public void Columns_AreDrawn()
    {
      // Act: Cut one door per seed.
      var columns = Enumerable.Range(0, Seeds).Select(seed => MustCut(new WallScene("living", "hall", seed: seed)).Rect.MinU).ToHashSet();

      // Assert: Both best columns come up.
      Assert.Equal([1, 3], columns.Order());
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(5, 3)]
    public void Door_IsThreeRowsHigh(int height, int rows)
    {
      // Act: Cut a door in a room of a height.
      var door = MustCut(new WallScene("living", "hall", height: height));

      // Assert: From the floor on.
      Assert.Equal((0, rows, 1), (door.Rect.MinV, door.Rect.SizeV, door.Rect.SizeU));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void Door_InALowRoom_DoesNotFit(int height)
    {
      // Arrange: A room too low for any door.
      var scene = new WallScene("living", "hall", height: height);

      // Act/Assert: There is none, nor anything of one.
      Assert.Null(Cut(scene));
      Assert.Empty(scene.Context.Map.Openings);
      Assert.Empty(scene.Context.Map.Entities);
    }

    [Fact]
    public void Door_WhereOneColumnIsTooNarrow_TakesTheOther()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Outer walls on both sides of the first column.
        var scene = new WallScene("living", "hall", atMin: "wall.exterior", seed: seed);
        scene.Editor.FillFaces(1, new LilFaceRect(EnDimension.Y, 1, WallScene.Depth, 0, WallScene.Depth, 3),
          new LilFace(scene.TypeOf("wall.exterior"), 0, 0, 0));

        // Act: Allow only the first two columns.
        var door = MustCut(scene, sizeU: 2);

        // Assert: The second is taken.
        Assert.Equal(1, door.Rect.MinU);
      }
    }

    [Fact]
    public void Door_KeepsAwayFromWhatStandsThere()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: Something stands in front of the second column.
        var scene = new WallScene("living", "hall", seed: seed);
        scene.Editor.AddEntity(new LilEntitySpec
        {
          Kind = EnEntityKind.Prop, SpaceId = 1, Type = TestMaps.EntityType(scene.Editor, "box"), Position = new Vector3(2.5f, 1.5f, 0.2f),
          Anchor = new LilPoint(2, 1, 0), Mount = EnMount.None, Rotation = Quaternion.Identity,
        });

        // Act/Assert: The door takes the other good column.
        Assert.Equal(3, MustCut(scene).Rect.MinU);
      }
    }

    [Fact]
    public void Door_NeedsOneWholeWall()
    {
      // Arrange: Columns 0 and 1 are open, column 2 is half of another wall, column 3 has a railing.
      var scene = new WallScene("living", "hall");
      void Fill(int u, int v, int sizeV, ushort type) =>
        scene.Editor.FillFaces(1, scene.Wall with { MinU = u, SizeU = 1, MinV = v, SizeV = sizeV }, new LilFace(type, 0, 0, 0));
      Fill(0, 0, 3, 0);
      Fill(1, 0, 3, 0);
      Fill(2, 2, 1, scene.TypeOf("wall.party"));
      Fill(3, 0, 3, scene.TypeOf("railing.metal"));

      // Act/Assert: Only the last column is left.
      Assert.Equal(4, MustCut(scene).Rect.MinU);
      Assert.Null(Cut(scene));
    }

    [Fact]
    public void Door_NeedsAWallThatBlocksTheWay()
    {
      // Arrange: A wall one can walk through anyway, such as a curtain, except for the last column.
      var scene = new WallScene("living", "hall");
      var curtain = scene.Editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "curtain", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksSight, Thickness = 0.12f,
      });
      scene.Editor.FillFaces(1, scene.Wall with { SizeU = 4 }, new LilFace(curtain, 0, 0, 0));

      // Act/Assert: Only that column takes a door.
      Assert.Equal(4, MustCut(scene).Rect.MinU);
      Assert.Null(Cut(scene));
    }

    #endregion

    #region Which

    [Theory]
    [InlineData("living", "hall", InteriorDoor)]
    [InlineData("hall", "bathroom", BathroomDoor)]
    [InlineData("toilet", "living", BathroomDoor)]
    public void Door_IsTheDefaultOfItsPlace(string zoneA, string zoneB, string expected)
    {
      // Arrange: Two rooms.
      var scene = new WallScene(zoneA, zoneB);

      // Act: Cut a door.
      var door = MustCut(scene, Plan(scene));

      // Assert: The room that decides gives its own, and all is well with it.
      Assert.Equal(expected, scene.Key(door.Asset));
      scene.AssertValid();
    }

    [Fact]
    public void Door_WithTags_HasThem()
    {
      // Arrange: Rooms whose default is an interior door.
      var scene = new WallScene("living", "hall");

      // Act/Assert: The builder gets what it asks for, or nothing.
      Assert.Equal(BathroomDoor, scene.Key(MustCut(scene, require: ["t.door.bathroom"]).Asset));
      Assert.Null(Cut(scene, require: ["t.door", "t.unknown"]));
    }

    [Fact]
    public void Door_WhenTheDefaultFitsNowhere_IsAnotherOne()
    {
      // Arrange: The interior door is too wide for any column.
      var catalog = CatalogWith(assets =>
      {
        foreach (var key in new[] { InteriorDoor, InteriorDoor + ".mirrored" })
          assets[key] = assets[key] with { Clear = new ThmClear { Width = 1.3f, Height = 2f } };
      });

      // Act: Cut a door.
      var scene = new WallScene("living", "hall", catalog: catalog);
      var door = MustCut(scene);

      // Assert: One that fits.
      Assert.Equal(BathroomDoor, scene.Key(door.Asset));
    }

    [Fact]
    public void Door_IsNeverADisguisedOne()
    {
      // Arrange: Every door that fits is a secret one.
      var catalog = CatalogWith(assets =>
      {
        foreach (var (key, asset) in assets.Where(entry => entry.Value.Tags.Contains("t.door")).ToList())
          assets[key] = asset with { Tags = [.. asset.Tags, "g.secret"] };
      });

      // Act/Assert: With tags, so that no default is taken, there is nothing to cut.
      Assert.Null(Cut(new WallScene("living", "hall", catalog: catalog), require: ["t.door.bathroom"]));
    }

    #endregion

    #region Front and hinges

    /// <summary>Zones on sides A and B, and the side a door between them faces.</summary>
    public static TheoryData<string, string, EnFaceSide> Fronts => new()
    {
      { "living", "hall", EnFaceSide.A }, { "hall", "living", EnFaceSide.B }, // the higher zone rank
      { "living", "bathroom", EnFaceSide.B },
      { "hall", "corridor", EnFaceSide.A }, { "corridor", "hall", EnFaceSide.A }, // the same rank
      { "living", "balcony", EnFaceSide.B }, { "balcony", "living", EnFaceSide.A }, // outside
    };

    [Theory]
    [MemberData(nameof(Fronts))]
    public void Front_FollowsTheRooms(string zoneA, string zoneB, EnFaceSide expected)
    {
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
      {
        // Act: Cut a door.
        var scene = new WallScene(zoneA, zoneB, axis);
        var door = MustCut(scene, Plan(scene));

        // Assert: It opens to that side.
        Assert.Equal(expected, door.Front);
        scene.AssertValid();
      }
    }

    [Theory]
    [InlineData(WallScene.RoomA, EnOpeningPass.FromSideA, EnFaceSide.A)]
    [InlineData(WallScene.RoomB, EnOpeningPass.FromSideB, EnFaceSide.B)]
    public void OneWayDoor_FacesWhereItCanBeOpened(int from, EnOpeningPass pass, EnFaceSide front)
    {
      foreach (var (zoneA, zoneB) in new[] { ("living", "hall"), ("hall", "living") })
      {
        // Arrange: A passage out of one room, whatever the ranks are.
        var scene = new WallScene(zoneA, zoneB);

        // Act: Cut its door.
        var door = MustCut(scene, Plan(scene, from, EnPassageDirection.OneWay));

        // Assert: Passable from that room only, and facing it.
        Assert.Equal((pass, front), (door.PassableFrom, door.Front));
        scene.AssertValid();
      }
    }

    /// <summary>Axis of the wall, zones on both sides, column of the door in 9, and whether its hinges are at −U; null: as the asset is.</summary>
    public static TheoryData<EnDimension, string, string, int, bool?> Hinges
    {
      get
      {
        var data = new TheoryData<EnDimension, string, string, int, bool?>();
        foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
          foreach (var (zoneA, zoneB) in new[] { ("living", "hall"), ("hall", "living") })
            foreach (var (column, isAtMin) in new (int, bool?)[] { (0, true), (2, true), (3, null), (5, null), (6, false), (8, false) })
              data.Add(axis, zoneA, zoneB, column, isAtMin);
        return data;
      }
    }

    [Theory]
    [MemberData(nameof(Hinges))]
    public void Leaf_OpensAgainstTheNearerWall(EnDimension axis, string zoneA, string zoneB, int column, bool? isAtMin)
    {
      // Arrange: A long wall.
      var scene = new WallScene(zoneA, zoneB, axis, length: 9);

      // Act: Cut a door into one column and realize it.
      var door = MustCut(scene, Plan(scene), minU: column, sizeU: 1);
      scene.AssertValid();
      var leaf = Assert.Single(RealizerMaps.PiecesOfOpening(scene.Context.Map, door.Id),
        piece => RealizerMaps.KeyOf(scene.Context.Map, piece).Contains(".leaf"));

      // Assert: The leaf's pivot, its hinge, is at the end beside the wall; too far from both, the door is as it comes.
      var hinge = axis == EnDimension.X ? leaf.Position.Y : leaf.Position.X;
      if (isAtMin is { } expected) Assert.True(hinge < column + 0.5f == expected, $"The hinge is at {hinge} in column {column}.");
      else Assert.False(door.Mirrored, "The door is mirrored.");
    }

    [Theory]
    [InlineData(1, false)] // the hall, which it opens away from
    [InlineData(0, true)] // the living room
    public void Leaf_LooksForWallsOnlyWhereItOpens(int openRoom, bool isDecisive)
    {
      // Arrange: A door that opens into the living room on side A, as near to both walls across. One room loses one of its walls.
      bool IsMirrored(int column)
      {
        var scene = new WallScene("living", "hall");
        var wall = new LilFaceRect(EnDimension.Y, column == 0 ? 0 : 5, openRoom * WallScene.Depth, 0, WallScene.Depth, 3);
        scene.Editor.FillFaces(1, wall, default);
        return MustCut(scene, minU: 2, sizeU: 1).Mirrored;
      }

      // Act/Assert: In the room it opens into, the hinges go to the wall that is left, so one of the two doors is mirrored.
      // In the other room it makes no difference.
      Assert.Equal(isDecisive, IsMirrored(0) != IsMirrored(1));
    }

    [Fact]
    public void Leaf_BetweenTwoWallsAsNear_IsAsItComes()
    {
      // Act: Cut a door in the middle of five columns, with a wall two cells away on both sides.
      var door = MustCut(new WallScene("hall", "living"), minU: 2, sizeU: 1);

      // Assert: No twin.
      Assert.False(door.Mirrored, "The door is mirrored.");
    }

    #endregion

    #region Passage and clearances

    [Fact]
    public void Passage_IsRealized_WithItsDirectionAndLocks()
    {
      // Arrange: A passage for an edge that needs a key.
      var graph = GraphFixtures.Locked();
      var edge = graph.Edges.Single(edge => edge.Conditions.Count > 0);
      var scene = new WallScene("living", "hall", graph: graph);
      var passage = Plan(scene, edge: edge.Id);

      // Act: Cut its door.
      var door = MustCut(scene, passage);

      // Assert: Both know each other, and the key is asked for.
      var realized = scene.Context.Map.Passages[passage - 1];
      Assert.Equal((EnPassageState.Realized, door.Id), (realized.State, Assert.Single(realized.OpeningIds)));
      Assert.Equal((passage, EnOpeningPass.Both, false), (door.PassageId, door.PassableFrom, door.Secret));
      Assert.Equal(edge.Conditions, door.Locks);
    }

    [Fact]
    public void WithoutAPassage_NobodyCanPass()
    {
      // Act: Cut a door that belongs to none.
      var scene = new WallScene("living", "hall");
      var door = MustCut(scene);

      // Assert: It looks like any other, but stays closed.
      Assert.Equal((0, EnOpeningPass.None, 0), (door.PassageId, door.PassableFrom, door.Locks.Count));
      Assert.Equal(2, scene.Context.Map.Entities.Count(entity => entity.Kind == EnEntityKind.Reserve));
      scene.AssertValid();
    }

    [Fact]
    public void InAWallToNothing_NeedsSpaceOnOneSideOnly()
    {
      // Arrange: An inner wall with nothing behind it.
      var scene = new WallScene("living", null);

      // Act: Cut a door.
      var door = MustCut(scene, role: EnBoundaryRole.InteriorWall);

      // Assert: The ordinary door of the room, opening into it, with one clearance.
      Assert.Equal((InteriorDoor, EnFaceSide.A), (scene.Key(door.Asset), door.Front));
      Assert.Equal(WallScene.Depth - 1, Assert.Single(scene.Context.Map.Entities).Anchor.X);
      scene.AssertValid();
    }

    [Fact]
    public void Passage_WithARegion_GetsItsDoorThere()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Arrange: A passage that has to be in the last two columns, and one whose region is too low for a door.
        var scene = new WallScene("living", "hall", seed: seed);
        LilPassageSpec InRegion(LilFaceRect region) => new() { AreaA = WallScene.RoomA, AreaB = WallScene.RoomB, Kind = EnPassageKind.Door, Region = region };
        var atEnd = scene.Editor.AddPassage(InRegion(scene.Wall with { MinU = 3, SizeU = 2 }));
        var low = scene.Editor.AddPassage(InRegion(scene.Wall with { SizeV = 2 }));

        // Act/Assert: The door is there, in the better of the two columns; the other passage gets none.
        Assert.Equal(3, MustCut(scene, atEnd).Rect.MinU);
        Assert.Equal(4, MustCut(scene, atEnd).Rect.MinU);
        Assert.Null(Cut(scene, low));
      }
    }

    [Fact]
    public void Passage_BetweenOtherAreas_GetsNoDoorHere()
    {
      // Arrange: A passage from the room to a third area somewhere else.
      var scene = new WallScene("living", "hall");
      var other = scene.Editor.AddArea(new LilAreaSpec { SpaceId = 1 });
      var passage = scene.Editor.AddPassage(new LilPassageSpec { AreaA = WallScene.RoomA, AreaB = other, Kind = EnPassageKind.Door });

      var fromOther = scene.Editor.AddPassage(new LilPassageSpec { AreaA = other, AreaB = WallScene.RoomB, Kind = EnPassageKind.Door });

      // Act/Assert: This wall doesn't lie between them, whichever end the other area is.
      Assert.Null(Cut(scene, passage));
      Assert.Null(Cut(scene, fromOther));
      Assert.Equal(EnPassageState.Planned, scene.Context.Map.Passages[passage - 1].State);
    }

    [Fact]
    public void Passage_ThatNoDoorCanRealize_Throws()
    {
      // Arrange: Passages of another kind and a secret one.
      var scene = new WallScene("living", "hall");
      var open = Plan(scene, kind: EnPassageKind.Open);
      var secret = Plan(scene, isSecret: true);
      var removed = Plan(scene);
      scene.Editor.RemovePassage(removed);

      // Act/Assert: Each is refused with its reason.
      Assert.Contains("Open", Assert.Throws<ArgumentException>("request", () => Cut(scene, open)).Message);
      Assert.Contains("secret", Assert.Throws<NotSupportedException>(() => Cut(scene, secret)).Message);
      foreach (var unknown in new[] { removed, -1, 99 }) Assert.Throws<ArgumentException>("request", () => Cut(scene, unknown));
    }

    #endregion
  }

  /// <summary>Tests of windows.</summary>
  public sealed class Windows
  {
    /// <summary>Tuning with a chance of rows.</summary>
    private static MapBuilderTuning Tuning(float rowChance) => new() { WindowRowChance = rowChance };

    /// <summary>A room whose wall looks outside.</summary>
    private static WallScene Room(int length, int height = 3, EnDimension axis = EnDimension.X, long seed = 1,
      string atMin = "wall.party", string atMax = "wall.party",
      ThmCatalog? catalog = null, CatalogRequestRecorder? foundNothing = null) =>
      new("living", null, axis, length, height, "wall.exterior", atMin, atMax, catalog: catalog, seed: seed, foundNothing: foundNothing);

    /// <summary>Cut the windows of the scene's room.</summary>
    private static IReadOnlyList<LilOpening> Cut(WallScene scene, EnWindowWish wish, int[] bays, float rowChance = 0f, params string[] dressing) =>
      OpeningCutter.CutWindows(scene.Context, scene.AsFacade(bays), new RoomDemand { Windows = wish, WindowDressing = dressing }, Tuning(rowChance))
        .Select(scene.Opening).ToList();

    /// <summary>Windows as text: asset, first column and width, first row and height.</summary>
    private static string Text(WallScene scene, IEnumerable<LilOpening> windows) => string.Join(", ",
      windows.Select(window =>
        $"{scene.Key(window.Asset)["home.window.".Length..]} {window.Rect.MinU}+{window.Rect.SizeU} {window.Rect.MinV}+{window.Rect.SizeV}"));

    [Theory]
    [InlineData("Large", 0f, "2x2 0+2 1+2, 2x2 2+3 1+2")]
    [InlineData("Large", 1f, "1x2 0+1 1+2, 1x2 1+1 1+2, 1x2 2+1 1+2, 1x2 3+1 1+2, 1x2 4+1 1+2")]
    [InlineData("Narrow", 1f, "1x2 0+2 1+2, 1x2 3+1 1+2")]
    [InlineData("None", 0f, "")]
    public void EachBay_GetsAWindowOfTheWantedKind(string wish, float rowChance, string expected)
    {
      foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
      {
        // Arrange: Bays of 2 and 3.
        var scene = Room(5, axis: axis);

        // Act: Cut the windows.
        var windows = Cut(scene, Enum.Parse<EnWindowWish>(wish), [2, 3], rowChance);

        // Assert: All look outside, belong to no passage and need no free space.
        Assert.Equal(expected, Text(scene, windows));
        Assert.All(windows, window => Assert.Equal((EnOpeningKind.Window, EnFaceSide.B, 0), (window.Kind, window.Front, window.PassageId)));
        Assert.Empty(scene.Context.Map.Entities);
        scene.AssertValid();
      }
    }

    [Fact]
    public void Window_StandsInTheMiddleOfItsBay()
    {
      // Act: Cut windows into bays away from the walls across, whose thickness would push them aside.
      foreach (var wish in new[] { EnWindowWish.Large, EnWindowWish.Narrow })
        foreach (var window in Cut(Room(9), wish, [2, 2, 3, 2]).Skip(1).Take(2))
          // Assert: As much wall on both sides.
          Assert.Equal(window.Inset.MinU, window.Inset.MaxU, 4);
    }

    [Fact]
    public void HighWindow_ComesOnce_InAnyBay()
    {
      // Act: Cut the window of a bathroom with three bays, with many seeds.
      var texts = Enumerable.Range(0, Seeds).Select(seed =>
      {
        var scene = Room(7, seed: seed);
        return Text(scene, Cut(scene, EnWindowWish.High, [2, 3, 2]));
      }).ToHashSet();

      // Assert: One window in the third row, over a whole bay; each bay comes up.
      Assert.Equal(["high 0+2 2+1", "high 2+3 2+1", "high 5+2 2+1"], texts.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void HighWindow_IsRightUnderTheCeiling(int height)
    {
      // Arrange: A room up to one storey high.
      var scene = Room(3, height);

      // Act: Cut its window.
      var window = Assert.Single(Cut(scene, EnWindowWish.High, [3]));

      // Assert: Its frame touches the slab, and the wall is all below it.
      var frame = scene.Catalog.Assets.Assets[High].Frame!.Value.MaxV;
      var slab = scene.Catalog.Assets.BoundaryTypes["slab.roof"].Thickness / 2;
      Assert.True(MathF.Abs(window.Inset.MaxV - frame - slab) < 0.001f, $"The window ends {window.Inset.MaxV} m below the plane of the ceiling.");
      Assert.Equal(height, window.Rect.MaxV);
    }

    [Fact]
    public void RowOrLarge_IsDrawnOncePerRoom()
    {
      // Act: Cut windows into three bays with even chances, with many seeds.
      var rooms = Enumerable.Range(0, Seeds).Select(seed =>
      {
        var scene = Room(6, seed: seed);
        return string.Join(" ", Cut(scene, EnWindowWish.Large, [2, 2, 2], 0.5f).Select(window => scene.Key(window.Asset)).Distinct());
      }).ToList();

      // Assert: Never both in a room, but both among the rooms.
      Assert.Equal([Narrow, Large], rooms.Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Windows_OfARoom_HaveTheSameAsset()
    {
      // Arrange: A second large window.
      var catalog = CatalogWith(assets => assets["home.window.2x2.other"] = assets[Large]);

      // Act: Cut windows into three bays, with many seeds.
      var rooms = Enumerable.Range(0, Seeds).Select(seed =>
      {
        var scene = Room(6, seed: seed, catalog: catalog);
        return string.Join(" ", Cut(scene, EnWindowWish.Large, [2, 2, 2]).Select(window => scene.Key(window.Asset)).Distinct());
      }).ToList();

      // Assert: One per room, both among the rooms.
      Assert.Equal([Large, "home.window.2x2.other"], rooms.Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Row_IsJoined_AndDressedAlike()
    {
      // Arrange: A bay of 3 and one of 2.
      var scene = Room(5);

      // Act: Cut rows with curtains.
      var windows = Cut(scene, EnWindowWish.Large, [3, 2], 1f, "t.curtains");

      // Assert: Neighbors of a bay are joined, those of two bays are not.
      Assert.Equal([(1, 2), (2, 3), (4, 5)],
        scene.Context.Map.ObjectLinks.Where(link => link.Kind == EnObjectLinkKind.Joined).Select(link => (link.A.Id, link.B.Id)));
      Assert.All(windows, window => Assert.Equal(("home.dress.curtains", 0, 0.1f),
        (scene.Key(window.DressingBack), window.DressingFront, window.DressingBackDepth)));
      // No wall is left between them.
      Assert.Equal((0f, 0f, 0f, 0f), (windows[0].Inset.MaxU, windows[1].Inset.MinU, windows[1].Inset.MaxU, windows[2].Inset.MinU));
      scene.AssertValid();
    }

    /// <summary>Every pair of walls across at the ends of a room.</summary>
    public static TheoryData<string, string> WallPairs
    {
      get
      {
        string[] walls = ["wall.partition", "wall.party", "wall.exterior"];
        var data = new TheoryData<string, string>();
        foreach (var atMin in walls) foreach (var atMax in walls) data.Add(atMin, atMax);
        return data;
      }
    }

    [Theory]
    [MemberData(nameof(WallPairs))]
    public void Windows_FitBetweenAnyWalls(string atMin, string atMax)
    {
      foreach (var wish in new[] { EnWindowWish.High, EnWindowWish.Narrow, EnWindowWish.Large })
        foreach (var rowChance in new[] { 0f, 1f })
          foreach (var bay in new[] { 2, 3 })
          {
            // Arrange: A room with only one bay.
            var scene = Room(bay, atMin: atMin, atMax: atMax);

            // Act: Cut its windows.
            var windows = Cut(scene, wish, [bay], rowChance);

            // Assert: It has what it wants.
            var expected = wish == EnWindowWish.High ? High : wish == EnWindowWish.Large && rowChance == 0f ? Large : Narrow;
            Assert.True(windows.Count > 0, $"No window for {wish} in a bay of {bay}.");
            Assert.All(windows, window => Assert.Equal(expected, scene.Key(window.Asset)));
            scene.AssertValid();
          }
    }

    [Theory]
    [InlineData(1, 0f, "", "", "high 0+2 0+1")]
    [InlineData(2, 0f, "2x2 0+2 0+2", "1x2 0+2 0+2", "high 0+2 1+1")]
    [InlineData(2, 1f, "1x2 0+1 0+2, 1x2 1+1 0+2", "1x2 0+2 0+2", "high 0+2 1+1")]
    [InlineData(8, 0f, "2x2 0+2 1+2", "1x2 0+2 1+2", "high 0+2 2+1")]
    public void Windows_InRoomsOfAnyHeight_StandLowerOrAreLeftOut(int height, float rowChance, string large, string narrow, string high)
    {
      foreach (var (wish, expected) in new[] { (EnWindowWish.Large, large), (EnWindowWish.Narrow, narrow), (EnWindowWish.High, high) })
      {
        // Act: Cut the window of a room with one bay.
        var scene = Room(2, height);
        var windows = Cut(scene, wish, [2], rowChance);

        // Assert: Where it stands, and that it is sound.
        Assert.Equal(expected, Text(scene, windows));
        scene.AssertValid();
      }
    }

    [Theory]
    [InlineData(false, false, false, "2x2 0+2 1+2")]
    [InlineData(true, false, false, "1x2 0+1 1+2, 1x2 1+1 1+2")]
    [InlineData(true, true, false, "1x2 0+2 1+2")]
    [InlineData(true, true, true, "small 0+2 2+1")]
    public void WhatDoesNotFit_IsReplacedByTheNextSmaller(bool isLargeTooBig, bool isPartTooBig, bool isNarrowTooBig, string expected)
    {
      // Arrange: Make windows, one kind after the other, taller than their rect.
      var catalog = CatalogWith(assets =>
      {
        void Grow(string key) => assets[key] = assets[key] with { Clear = assets[key].Clear!.Value with { Height = 2.5f } };
        if (isLargeTooBig) Grow(Large);
        if (isPartTooBig) Grow(Narrow + ".left");
        if (isNarrowTooBig) Grow(Narrow);
      });
      var scene = Room(2, catalog: catalog);

      // Act/Assert: The next one in line.
      Assert.Equal(expected, Text(scene, Cut(scene, EnWindowWish.Large, [2])));
    }

    [Fact]
    public void Row_NeedsAWindowWithParts()
    {
      // Arrange: A narrow window that can't be joined.
      var scene = Room(2, catalog: CatalogWith(assets => assets[Narrow] = assets[Narrow] with { Parts = null }));

      // Act/Assert: It stands alone in the middle of the bay instead.
      Assert.Equal("1x2 0+2 1+2", Text(scene, Cut(scene, EnWindowWish.Large, [2], 1f)));
    }

    [Fact]
    public void Dressing_IsOneForWindows()
    {
      // Arrange: Curtains that only hang on doors, beside the ordinary ones.
      var catalog = CatalogWith(assets =>
      {
        var curtains = assets["home.dress.curtains"];
        assets["home.dress.curtains.door"] = curtains with { Fits = curtains.Fits! with { Dresses = [EnOpeningKind.Doorway] } };
      });

      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Ask for curtains.
        var scene = Room(2, seed: seed, catalog: catalog);
        var window = Assert.Single(Cut(scene, EnWindowWish.Large, [2], 0f, "t.curtains"));

        // Assert: Never those for doors.
        Assert.Equal("home.dress.curtains", scene.Key(window.DressingBack));
      }
    }

    [Fact]
    public void Windows_LookOutside_NeverIntoAnotherRoom()
    {
      // Arrange: An enclosed room or an open balcony in front of a facade.
      foreach (var (zone, count) in new[] { ("storage", 0), ("balcony", 2) })
      {
        var scene = new WallScene("living", zone, length: 4, wall: "wall.exterior");

        // Act/Assert: Only the balcony can be looked at.
        Assert.Equal(count, Cut(scene, EnWindowWish.Large, [2, 2]).Count);
      }
    }

    [Fact]
    public void Windows_SkipBaysThatAreCutOrSolidInFront()
    {
      // Arrange: A room with four bays; the first has a door already, the second a solid cell in front.
      var scene = Room(8);
      scene.Editor.AddOpening(new LilOpeningSpec { SpaceId = 1, Rect = scene.Wall with { MinU = 1, SizeU = 1 }, Kind = EnOpeningKind.Doorway });
      scene.Editor.SetCell(1, new LilPoint(WallScene.Depth, 3, 2), new LilCell { Fill = EnCellFill.Solid });

      // Act: Cut the windows.
      var windows = Cut(scene, EnWindowWish.Large, [2, 2, 2, 2]);

      // Assert: Only the others.
      Assert.Equal([4, 6], windows.Select(window => window.Rect.MinU));
    }

    [Fact]
    public void Dressing_IsOneOfTheWanted_ForAllWindows()
    {
      // Act: Ask for curtains or blinds, with many seeds.
      var looks = Enumerable.Range(0, Seeds).Select(seed =>
      {
        var scene = Room(6, seed: seed);
        return string.Join(" ", Cut(scene, EnWindowWish.Large, [2, 2, 2], 0f, "t.curtains", "t.blinds")
          .Select(window => scene.Key(window.DressingBack)).Distinct());
      }).ToList();

      // Assert: One per room, and each comes up.
      Assert.Equal(["home.dress.blinds", "home.dress.curtains", "home.dress.rollerblind"], looks.Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Dressing_NobodyHas_IsLeftOut()
    {
      for (var seed = 0; seed < Seeds; seed++)
      {
        // Act: Ask for something unknown, alone and beside curtains.
        var (bare, dressed) = (Room(2, seed: seed), Room(2, seed: seed));
        var without = Cut(bare, EnWindowWish.Large, [2], 0f, "t.unknown");
        var with = Cut(dressed, EnWindowWish.Large, [2], 0f, "t.unknown", "t.curtains");

        // Assert: Bare windows, and curtains.
        Assert.Equal(0, Assert.Single(without).DressingBack);
        Assert.Equal("home.dress.curtains", dressed.Key(Assert.Single(with).DressingBack));
      }
    }

    [Fact]
    public void Queries_FindSomething_EvenWhereNothingFits()
    {
      // Arrange: Rooms too low for windows, whose catalog has every kind.
      var requests = new CatalogRequestRecorder();

      // Act: Try each kind.
      foreach (var wish in Enum.GetValues<EnWindowWish>()) Cut(Room(2, 1, foundNothing: requests), wish, [2]);

      // Assert: That is no gap in the catalog.
      requests.AssertOnly();
    }
  }
}
