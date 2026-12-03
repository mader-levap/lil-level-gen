using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the placeholder room's geometry: debug tables, shell, door and windows.
/// </summary>
public sealed class PlaceholderRoomTests
{
  /// <summary>Seeds swept by most tests.</summary>
  private static readonly long[] Seeds = Enumerable.Range(0, 20).Select(seed => (long)seed).ToArray();

  /// <summary>A completed placeholder map for a world seed.</summary>
  private static LilMap CompletedMap(long seed)
  {
    var world = new LilWorld();
    var generator = new MapGenerator(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
    MapRunHelpers.RunToCompletion(generator);
    return world.Map;
  }

  /// <summary>The room box: bounds of the <c>inside</c> area (id 2).</summary>
  private static LilBox Room(LilMap map) => map.Areas[1].Bounds!.Value; // The inside area always owns its room.

  /// <summary>Key text of a boundary type index.</summary>
  private static string BoundaryKey(LilMap map, ushort index) => map.Strings[map.BoundaryTypes[index].Key];

  /// <summary>Key text of a finish index.</summary>
  private static string FinishKey(LilMap map, ushort index) => map.Strings[map.Finishes[index].Key];

  /// <summary>Live openings of a kind.</summary>
  private static List<LilOpening> Openings(LilMap map, EnOpeningKind kind) =>
    map.Openings.Where(opening => !opening.Removed && opening.Kind == kind).ToList();

  /// <summary>
  /// The six shell surfaces with the expected boundary key and finishes (side A, side B): floor, ceiling, then the
  /// walls -X, +X, -Y, +Y.
  /// </summary>
  private static (string Name, LilFaceRect Rect, string Boundary, string FinishA, string FinishB)[] Surfaces(LilBox room)
  {
    var (min, size) = (room.Min, room.Size);
    return
    [
      ("floor", new(EnDimension.Z, min.Z, min.X, min.Y, size.X, size.Y), "debug.geo.slab", "debug.fin.facade", "debug.fin.floor.wood"),
      ("ceiling", new(EnDimension.Z, min.Z + size.Z, min.X, min.Y, size.X, size.Y), "debug.geo.slab", "debug.fin.ceiling", "debug.fin.roof"),
      ("-X wall", new(EnDimension.X, min.X, min.Y, min.Z, size.Y, size.Z), "debug.geo.wall", "debug.fin.facade", "debug.fin.wallpaper"),
      ("+X wall", new(EnDimension.X, min.X + size.X, min.Y, min.Z, size.Y, size.Z), "debug.geo.wall", "debug.fin.wallpaper", "debug.fin.facade"),
      ("-Y wall", new(EnDimension.Y, min.Y, min.X, min.Z, size.X, size.Z), "debug.geo.wall", "debug.fin.facade", "debug.fin.wallpaper"),
      ("+Y wall", new(EnDimension.Y, min.Y + size.Y, min.X, min.Z, size.X, size.Z), "debug.geo.wall", "debug.fin.wallpaper", "debug.fin.facade"),
    ];
  }

  /// <summary>Whether a rect lies on one of the room's four wall planes.</summary>
  private static bool OnWallPlane(LilBox room, LilFaceRect rect) => rect.Axis switch
  {
    EnDimension.X => rect.Plane == room.Min.X || rect.Plane == room.Min.X + room.Size.X,
    EnDimension.Y => rect.Plane == room.Min.Y || rect.Plane == room.Min.Y + room.Size.Y,
    _ => false,
  };

  #region Shell

  public sealed class ShellTests
  {
    [Fact]
    public void Shell_EveryPerimeterFaceHasBoundaryAndFinishes()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var space = map.Spaces[0];

        // Act/Assert: Every face of every surface carries the expected boundary type and side finishes.
        foreach (var (name, rect, boundary, finishA, finishB) in Surfaces(Room(map)))
          foreach (var faceRef in rect.Faces())
          {
            var face = space.GetFace(faceRef);
            var actual = (BoundaryKey(map, face.BoundaryType), FinishKey(map, face.FinishA), FinishKey(map, face.FinishB));
            Assert.True(actual == (boundary, finishA, finishB),
              $"Seed {seed}, {name} face {faceRef}: {actual}, expected {(boundary, finishA, finishB)}.");
          }
      }
    }

    [Fact]
    public void Shell_NoOtherFacesAreSet()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map; scan every face of the outside box grown by one cell.
        var map = CompletedMap(seed);
        var space = map.Spaces[0];
        var (room, outside) = (Room(map), MapBuilderPlaceholder.OutsideBox);
        var scan = new LilBox(new LilPoint(outside.Min.X - 1, outside.Min.Y - 1, outside.Min.Z - 1),
          new LilPoint(outside.Size.X + 2, outside.Size.Y + 2, outside.Size.Z + 2));

        // Act: Count the non-empty faces.
        var nonEmpty = scan.Cells().Sum(cell => new[] { EnDimension.X, EnDimension.Y, EnDimension.Z }
          .Count(axis => !space.GetFace(new LilFaceRef(cell, axis)).IsEmpty));

        // Assert: Exactly the perimeter faces are set.
        var expected = 2 * room.Size.X * room.Size.Y + 2 * room.Size.Z * (room.Size.X + room.Size.Y);
        Assert.True(nonEmpty == expected, $"Seed {seed}: {nonEmpty} non-empty faces, expected {expected} for room {room}.");
      }
    }

    [Fact]
    public void Tables_HoldTheDebugEntries()
    {
      // Arrange: A completed map.
      var map = CompletedMap(0);
      var flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable;

      // Act: Read the tables by key.
      var types = map.BoundaryTypes.Skip(1).ToDictionary(type => map.Strings[type.Key]);
      var finishes = map.Finishes.Skip(1).Select(finish => map.Strings[finish.Key]).ToHashSet();

      // Assert: Both boundary types as specified, and the five finishes.
      Assert.True(types.TryGetValue("debug.geo.wall", out var wall)
        && wall is { Kind: EnBoundaryKind.Wall, Thickness: 0.15f } && wall.Flags == flags, "Wall type missing or wrong.");
      Assert.True(types.TryGetValue("debug.geo.slab", out var slab)
        && slab is { Kind: EnBoundaryKind.Slab, Thickness: 0.2f } && slab.Flags == flags, "Slab type missing or wrong.");
      Assert.True(types.Count == 2, $"Boundary types: {string.Join(", ", types.Keys)}.");
      string[] expectedFinishes = ["debug.fin.wallpaper", "debug.fin.ceiling", "debug.fin.floor.wood", "debug.fin.roof", "debug.fin.facade"];
      Assert.True(finishes.SetEquals(expectedFinishes), $"Finishes: {string.Join(", ", finishes)}.");
    }
  }

  #endregion

  #region Openings

  public sealed class OpeningTests
  {
    /// <summary>Seeds swept by the opening count test.</summary>
    private static readonly long[] ManySeeds = Enumerable.Range(0, 50).Select(seed => (long)seed).ToArray();

    [Fact]
    public void Openings_ExactlyOneDoorwayAndAtLeastOneWindow()
    {
      // Arrange: Door axes and window counts seen.
      var doorAxes = new HashSet<EnDimension>();
      var windowCounts = new HashSet<int>();

      foreach (var seed in ManySeeds)
      {
        // Act: Complete a map.
        var map = CompletedMap(seed);

        // Assert: One doorway, at least one window, nothing else.
        var (doors, windows) = (Openings(map, EnOpeningKind.Doorway), Openings(map, EnOpeningKind.Window));
        Assert.True(doors.Count == 1, $"Seed {seed}: {doors.Count} doorways.");
        Assert.True(windows.Count >= 1, $"Seed {seed}: no window.");
        Assert.True(map.Openings.Count == doors.Count + windows.Count, $"Seed {seed}: {map.Openings.Count} openings in total.");
        doorAxes.Add(doors[0].Rect.Axis);
        windowCounts.Add(windows.Count);
      }

      // Assert: The door goes on both wall axes and the window count varies.
      Assert.True(doorAxes.SetEquals([EnDimension.X, EnDimension.Y]), $"Door axes seen: {string.Join(", ", doorAxes)}.");
      Assert.True(windowCounts.Count >= 2, $"Window counts seen: {string.Join(", ", windowCounts)}.");
    }

    [Fact]
    public void Door_IsOneByTwoOnBottomRowsWithInset()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var room = Room(map);

        // Act: Read the door.
        var door = Openings(map, EnOpeningKind.Doorway).Single();

        // Assert: 1×2 on rows 0–1 of a wall, inset 0.1 m at the sides and top, open both ways, no passage.
        Assert.True(OnWallPlane(room, door.Rect), $"Seed {seed}: door {door.Rect} is not on a wall of {room}.");
        Assert.True(door.Rect is { SizeU: 1, SizeV: 2 } && door.Rect.MinV == room.Min.Z, $"Seed {seed}: door rect {door.Rect}.");
        Assert.True(door.Inset == new LilInset(0.1f, 0f, 0.1f, 0.1f), $"Seed {seed}: door inset {door.Inset}.");
        Assert.True(door is { PassableFrom: EnOpeningPass.Both, PassageId: 0, Secret: false }, $"Seed {seed}: door passage data.");
      }
    }

    [Fact]
    public void Windows_AreOneByOneOnMiddleRowWithInset()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var room = Room(map);

        // Act/Assert: Every window is 1×1 on the middle row of a wall, inset 0.2 m all round.
        foreach (var window in Openings(map, EnOpeningKind.Window))
        {
          Assert.True(OnWallPlane(room, window.Rect), $"Seed {seed}: window {window.Rect} is not on a wall of {room}.");
          Assert.True(window.Rect is { SizeU: 1, SizeV: 1 } && window.Rect.MinV == room.Min.Z + 1, $"Seed {seed}: window rect {window.Rect}.");
          Assert.True(window.Inset == new LilInset(0.2f, 0.2f, 0.2f, 0.2f), $"Seed {seed}: window inset {window.Inset}.");
        }
      }
    }

    [Fact]
    public void Openings_DoNotOverlap()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var space = map.Spaces[0];

        // Act/Assert: Each opening's faces carry its id, so no face is shared.
        foreach (var opening in map.Openings)
          foreach (var face in opening.Rect.Faces())
            Assert.True(space.GetFace(face).Opening == opening.Id,
              $"Seed {seed}: face {face} of opening {opening.Id} carries opening {space.GetFace(face).Opening}.");

        // Assert: No window shares the door's wall column.
        var door = Openings(map, EnOpeningKind.Doorway).Single().Rect;
        Assert.DoesNotContain(Openings(map, EnOpeningKind.Window),
          window => window.Rect.Axis == door.Axis && window.Rect.Plane == door.Plane && window.Rect.MinU == door.MinU);
      }
    }
  }

  #endregion

  #region Window selection

  public sealed class WindowSelectionTests
  {
    /// <summary>Candidates used by the selection tests.</summary>
    private static readonly int[] Candidates = [10, 11, 12, 13, 14, 15];

    [Fact]
    public void PickWindowColumns_WithZeroChance_PicksExactlyOne()
    {
      // Act: No roll can succeed.
      var picked = PlaceholderRoom.PickWindowColumns(new SeededRandom(3), Candidates, 0f);

      // Assert: The fallback picks one candidate.
      Assert.True(picked.Count == 1 && Candidates.Contains(picked[0]), $"Picked: {string.Join(", ", picked)}.");
    }

    [Fact]
    public void PickWindowColumns_WithFullChance_PicksAllInOrder()
    {
      // Act: Every roll succeeds.
      var picked = PlaceholderRoom.PickWindowColumns(new SeededRandom(3), Candidates, 1f);

      // Assert: All candidates, in their order.
      Assert.True(picked.SequenceEqual(Candidates), $"Picked: {string.Join(", ", picked)}.");
    }

    [Fact]
    public void PickWindowColumns_WithSameSeed_PicksSame()
    {
      // Act: Pick twice with the same seed.
      var first = PlaceholderRoom.PickWindowColumns(new SeededRandom(9), Candidates, 0.35f);
      var second = PlaceholderRoom.PickWindowColumns(new SeededRandom(9), Candidates, 0.35f);

      // Assert: Identical picks.
      Assert.True(first.SequenceEqual(second), $"Picks differ: {string.Join(", ", first)} vs {string.Join(", ", second)}.");
    }

    [Fact]
    public void PickWindowColumns_WithNoCandidates_PicksNothing()
    {
      // Act: Pick from an empty list.
      var picked = PlaceholderRoom.PickWindowColumns(new SeededRandom(1), Array.Empty<int>(), 1f);

      // Assert: Nothing.
      Assert.Empty(picked);
    }
  }

  #endregion

  #region Layout read-back

  public sealed class ReadLayoutTests
  {
    /// <summary>A hand-made sizeX × sizeY room at the origin built by <see cref="PlaceholderRoom.Build"/>.</summary>
    private static (MapBuildContext Context, LilMapArea Inside, PlaceholderRoom.RoomLayout Layout) BuiltRoom(int sizeX, int sizeY, long seed)
    {
      var context = new MapBuildContext(new LilMap(), CnfLevelGeneration.Default, new LilStats(), seed);
      var editor = context.Editor;
      var spaceId = editor.AddSpace();
      var areaId = editor.AddArea(new LilAreaSpec { SpaceId = spaceId, Tags = [MapBuilderPlaceholder.InsideTag] });
      editor.FillOwners(spaceId, new LilBox(new LilPoint(0, 0, 0), new LilPoint(sizeX, sizeY, MapBuilderPlaceholder.InsideHeight)), areaId);
      var inside = context.Map.Areas[areaId - 1];
      return (context, inside, PlaceholderRoom.Build(context, inside));
    }

    [Fact]
    public void ReadLayout_AfterBuild_EqualsBuildResult()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A built room (size varies with the seed).
        var (context, inside, layout) = BuiltRoom(4 + (int)(seed % 5), 4 + (int)(seed / 5 % 5), seed);

        // Act: Read the layout back from the map.
        var read = PlaceholderRoom.ReadLayout(context.Map, inside);

        // Assert: The same room and door.
        Assert.True(read == layout, $"Seed {seed}: read {read}, built {layout}.");
      }
    }

    [Fact]
    public void ReadLayout_WithoutDoorway_Throws()
    {
      // Arrange: A built room whose doorway is removed.
      var (context, inside, _) = BuiltRoom(4, 4, 1);
      var door = context.Map.Openings.Single(opening => opening.Kind == EnOpeningKind.Doorway);
      context.Editor.RemoveOpening(door.Id);

      // Act/Assert: No doorway, refused.
      Assert.Throws<InvalidOperationException>(() => PlaceholderRoom.ReadLayout(context.Map, inside));
    }

    [Fact]
    public void ReadLayout_WithTwoDoorways_Throws()
    {
      // Arrange: A built room with a second doorway on a free wall column (opposite the door's wall).
      var (context, inside, layout) = BuiltRoom(4, 4, 1);
      var walls = PlaceholderRoom.Walls(layout.Room);
      var other = walls.First(wall => wall != layout.Door.Wall);
      foreach (var window in context.Map.Openings.Where(opening => !opening.Removed && opening.Kind == EnOpeningKind.Window).ToList())
        context.Editor.RemoveOpening(window.Id);
      context.Editor.AddOpening(new LilOpeningSpec
      {
        SpaceId = inside.SpaceId, Rect = new LilFaceRect(other.Axis, other.Plane, other.MinU, layout.Room.Min.Z, 1, 2), Kind = EnOpeningKind.Doorway,
      });

      // Act/Assert: Two doorways, refused.
      Assert.Throws<InvalidOperationException>(() => PlaceholderRoom.ReadLayout(context.Map, inside));
    }

    [Fact]
    public void ReadLayout_AreaWithoutCells_Throws()
    {
      // Arrange: An area owning nothing.
      var map = new LilMap();
      var editor = new LevelMapEditor(map, 1);
      var spaceId = editor.AddSpace();
      var inside = map.Areas[editor.AddArea(new LilAreaSpec { SpaceId = spaceId }) - 1];

      // Act/Assert: Refused.
      Assert.Throws<InvalidOperationException>(() => PlaceholderRoom.ReadLayout(map, inside));
    }
  }

  #endregion

  #region Validator

  public sealed class ValidatorTests
  {
    [Fact]
    public void MapValidator_OnCompletedMap_ReportsNoIssues()
    {
      foreach (var seed in Enumerable.Range(0, 10))
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);

        // Act: Validate it.
        var result = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

        // Assert: Neither errors nor warnings.
        Assert.True(result.Success && result.Issues.Count == 0,
          $"Seed {seed}: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");
      }
    }
  }

  #endregion
}
