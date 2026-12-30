using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Placeholder;
using LostInLimbo.LevelGen.Internal.Generator.Map.Meta;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Internal.Theme.Debug;
using LostInLimbo.LevelGen.Support.DebugCatalog;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Placeholder;

/// <summary>
/// Tests the placeholder room's geometry: debug tables, shell, doors, windows and their joins, curtains and padlocks, door
/// thresholds and the climb onto the roof.
/// </summary>
public sealed class PlaceholderRoomTests
{
  /// <summary>Seeds swept by most tests.</summary>
  private static readonly long[] Seeds = Enumerable.Range(0, 20).Select(seed => (long)seed).ToArray();

  /// <summary>A completed placeholder map for a world seed.</summary>
  private static LilMap CompletedMap(long seed)
  {
    var world = MapRunHelpers.NewWorld();
    var generator = new MapGenerator(CnfLevelGeneration.Default with { General = new CnfGeneral { Seed = seed } }, world,
      new MapBuilderPlaceholder(), name => MapBuilderRegistry.TryGet(name, out var builder) ? builder : null);
    MapRunHelpers.RunToCompletion(generator);
    return world.Map;
  }

  /// <summary>Whether two insets are equal within 1e-5 m on every margin.</summary>
  private static bool NearInset(LilInset a, LilInset b) =>
    MathF.Abs(a.MinU - b.MinU) < 1e-5f && MathF.Abs(a.MinV - b.MinV) < 1e-5f && MathF.Abs(a.MaxU - b.MaxU) < 1e-5f && MathF.Abs(a.MaxV - b.MaxV) < 1e-5f;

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
  /// walls -X, +X, -Y, +Y. A wall's key is the thin wall's; one wall is thick instead (<see cref="ThickWallIndex"/>).
  /// </summary>
  private static (string Name, LilFaceRect Rect, string Boundary, string FinishA, string FinishB)[] Surfaces(LilBox room)
  {
    var (min, size) = (room.Min, room.Size);
    return
    [
      ("floor", new(EnDimension.Z, min.Z, min.X, min.Y, size.X, size.Y), "debug.geo.slab", "debug.fin.fundament", "debug.fin.floor.wood"),
      ("ceiling", new(EnDimension.Z, min.Z + size.Z, min.X, min.Y, size.X, size.Y), "debug.geo.slab", "debug.fin.ceiling", "debug.fin.roof"),
      ("-X wall", new(EnDimension.X, min.X, min.Y, min.Z, size.Y, size.Z), "debug.geo.wall", "debug.fin.facade", "debug.fin.wallpaper"),
      ("+X wall", new(EnDimension.X, min.X + size.X, min.Y, min.Z, size.Y, size.Z), "debug.geo.wall", "debug.fin.wallpaper", "debug.fin.facade"),
      ("-Y wall", new(EnDimension.Y, min.Y, min.X, min.Z, size.X, size.Z), "debug.geo.wall", "debug.fin.facade", "debug.fin.wallpaper"),
      ("+Y wall", new(EnDimension.Y, min.Y + size.Y, min.X, min.Z, size.X, size.Z), "debug.geo.wall", "debug.fin.wallpaper", "debug.fin.facade"),
    ];
  }

  /// <summary>
  /// Index of the thick wall in <see cref="PlaceholderRoom.Walls"/> order (−X, +X, −Y, +Y), read from the boundary type
  /// of each wall's first face; −1 when no wall is thick.
  /// </summary>
  private static int ThickWallIndex(LilMap map)
  {
    var walls = Surfaces(Room(map)).Skip(2).ToArray();
    for (var index = 0; index < walls.Length; index++)
    {
      var face = map.Spaces[0].GetFace(walls[index].Rect.Faces().First());
      if (BoundaryKey(map, face.BoundaryType) == DebugKeys.ThickWall) return index;
    }
    return -1;
  }

  /// <summary>Live doorways' rects.</summary>
  private static List<LilFaceRect> DoorRects(LilMap map) => Openings(map, EnOpeningKind.Doorway).Select(opening => opening.Rect).ToList();

  /// <summary>
  /// Whether a face lies inside a live feature's box (both its cells in the box): adding the stairs cleared it, which is
  /// how the stairs get their way through the roof.
  /// </summary>
  private static bool InsideFeature(LilMap map, LilFaceRef face) =>
    MapObjects.Live(map.Features).Any(feature => feature.Box.Contains(face.GetCell(EnFaceSide.A)) && feature.Box.Contains(face.GetCell(EnFaceSide.B)));

  /// <summary>Whether a rect lies on one of the room's four wall planes.</summary>
  private static bool OnWallPlane(LilBox room, LilFaceRect rect) => rect.Axis switch
  {
    EnDimension.X => rect.Plane == room.Min.X || rect.Plane == room.Min.X + room.Size.X,
    EnDimension.Y => rect.Plane == room.Min.Y || rect.Plane == room.Min.Y + room.Size.Y,
    _ => false,
  };

  #region Shell

  /// <summary>The room's floor, ceiling and walls, and the debug tables.</summary>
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

        // Act/Assert: Every face of every surface, except those the stairs cleared, carries the expected boundary type
        // (the thick wall's on the thick wall) and side finishes.
        var thick = ThickWallIndex(map);
        var surfaces = Surfaces(Room(map));
        for (var index = 0; index < surfaces.Length; index++)
          foreach (var faceRef in surfaces[index].Rect.Faces().Where(faceRef => !InsideFeature(map, faceRef)))
          {
            var (name, _, wallBoundary, finishA, finishB) = surfaces[index];
            var boundary = index - 2 == thick ? DebugKeys.ThickWall : wallBoundary;
            var face = space.GetFace(faceRef);
            var actual = (BoundaryKey(map, face.BoundaryType), FinishKey(map, face.FinishA), FinishKey(map, face.FinishB));
            Assert.True(actual == (boundary, finishA, finishB),
              $"Seed {seed}, {name} face {faceRef}: {actual}, expected {(boundary, finishA, finishB)}.");
          }
      }
    }

    [Fact]
    public void Shell_HasOneThickWall_EachWallSometimes()
    {
      // Arrange/Act: The thick wall of each seed.
      var thick = new List<int>();
      foreach (var seed in SweepSeeds.Until(Seeds.Length, 500, () => thick.Distinct().Count() == 4)) thick.Add(ThickWallIndex(CompletedMap(seed)));

      // Assert: Always one; over the seeds, every wall.
      Assert.True(thick.All(index => index >= 0), $"Thick walls by seed: {string.Join(", ", thick)}.");
      Assert.True(thick.Distinct().Count() == 4, $"Thick walls by seed: {string.Join(", ", thick)}.");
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

        // Assert: Exactly the perimeter faces are set, but those the stairs cleared.
        var expected = Surfaces(room).Sum(surface => surface.Rect.Faces().Count(faceRef => !InsideFeature(map, faceRef)));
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

      // Assert: The three boundary types as specified, the finishes picked, and the default ones.
      Assert.True(types.TryGetValue("debug.geo.wall", out var wall)
        && wall is { Kind: EnBoundaryKind.Wall, Thickness: 0.15f } && wall.Flags == flags, "Wall type missing or wrong.");
      Assert.True(types.TryGetValue("debug.geo.slab", out var slab)
        && slab is { Kind: EnBoundaryKind.Slab, Thickness: 0.2f } && slab.Flags == flags, "Slab type missing or wrong.");
      Assert.True(types.TryGetValue("debug.geo.wall.thick", out var thickWall)
        && thickWall is { Kind: EnBoundaryKind.Wall, Thickness: 0.5f } && thickWall.Flags == flags, "Thick wall type missing or wrong.");
      Assert.True(types.Count == 3, $"Boundary types: {string.Join(", ", types.Keys)}.");
      string[] expectedFinishes =
        ["debug.fin.wallpaper", "debug.fin.ceiling", "debug.fin.floor.wood", "debug.fin.roof", "debug.fin.facade", "debug.fin.fundament",
          "debug.fin.railing", "debug.fin.mass"];
      Assert.True(finishes.SetEquals(expectedFinishes), $"Finishes: {string.Join(", ", finishes)}.");
    }
  }

  #endregion

  #region Openings

  /// <summary>Doors, windows and holes of completed rooms.</summary>
  public sealed class OpeningTests
  {
    /// <summary>Seeds swept by the opening count test.</summary>
    private static readonly long[] ManySeeds = Enumerable.Range(0, 50).Select(seed => (long)seed).ToArray();

    [Fact]
    public void Openings_OneOrTwoDoorwaysAndAtLeastOneWindow()
    {
      // Arrange: Door axes, door counts and window counts seen.
      var doorAxes = new HashSet<EnDimension>();
      var doorCounts = new HashSet<int>();
      var windowCounts = new HashSet<int>();

      foreach (var seed in Enumerable.Range(0, 300))
      {
        // Act: Complete a map.
        var map = CompletedMap(seed);
        var room = Room(map);

        // Assert: One doorway, or two in a room at least 7 × 7; at least one window; one hole per ladder; nothing else.
        var (doors, windows, holes) = (DoorRects(map), Openings(map, EnOpeningKind.Window), Openings(map, EnOpeningKind.Hole));
        var maxDoors = room.Size.X >= 7 && room.Size.Y >= 7 ? 2 : 1;
        Assert.True(doors.Count >= 1 && doors.Count <= maxDoors, $"Seed {seed}: {doors.Count} doorways in room {room}.");
        Assert.True(windows.Count >= 1, $"Seed {seed}: no window.");
        var ladders = map.Features.Count(feature => feature.Kind == EnFeatureKind.Ladder);
        Assert.True(holes.Count == ladders, $"Seed {seed}: {holes.Count} holes for {ladders} ladders.");
        Assert.True(map.Openings.Count == doors.Count + windows.Count + holes.Count, $"Seed {seed}: {map.Openings.Count} openings in total.");

        // Assert: Two doors are on different walls.
        if (doors.Count == 2)
          Assert.True((doors[0].Axis, doors[0].Plane) != (doors[1].Axis, doors[1].Plane), $"Seed {seed}: doors {doors[0]} and {doors[1]} share a wall.");
        doorAxes.UnionWith(doors.Select(door => door.Axis));
        doorCounts.Add(doors.Count);
        windowCounts.Add(windows.Count);
      }

      // Assert: Doors go on both wall axes, both door counts occur and the window count varies.
      Assert.True(doorAxes.SetEquals([EnDimension.X, EnDimension.Y]), $"Door axes seen: {string.Join(", ", doorAxes)}.");
      Assert.True(doorCounts.SetEquals([1, 2]), $"Door counts seen: {string.Join(", ", doorCounts)}.");
      Assert.True(windowCounts.Count >= 2, $"Window counts seen: {string.Join(", ", windowCounts)}.");
    }

    [Fact]
    public void Doors_AreNotOnCorners()
    {
      foreach (var seed in ManySeeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var room = Room(map);

        // Act/Assert: No door is in the first or last column of its wall.
        foreach (var door in DoorRects(map))
        {
          var (min, size) = door.Axis == EnDimension.X ? (room.Min.Y, room.Size.Y) : (room.Min.X, room.Size.X);
          Assert.True(door.MinU > min && door.MinU < min + size - 1, $"Seed {seed}: door {door} is on a corner of {room}.");
        }
      }
    }

    [Fact]
    public void Door_IsOneByTwoOnBottomRowsWithInset()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var room = Room(map);

        // Act/Assert: Every door.
        foreach (var door in Openings(map, EnOpeningKind.Doorway))
        {
          // Assert: 1×2 on rows 0–1 of a wall, inset 0.1 m at the sides and top past what the boundaries around cover,
          // open both ways, no passage.
          Assert.True(OnWallPlane(room, door.Rect), $"Seed {seed}: door {door.Rect} is not on a wall of {room}.");
          Assert.True(door.Rect is { SizeU: 1, SizeV: 2 } && door.Rect.MinV == room.Min.Z, $"Seed {seed}: door rect {door.Rect}.");
          var trim = OpeningTrims.Of(map, map.Spaces[door.SpaceId - 1], door.Rect);
          Assert.True(NearInset(door.Inset with { MinV = 0 },
              new LilInset(trim.MinU + DebugOpenings.DoorFrameWidth, 0, trim.MaxU + DebugOpenings.DoorFrameWidth, trim.MaxV + DebugOpenings.DoorFrameWidth)),
            $"Seed {seed}: door inset {door.Inset}, trims {trim}.");
          Assert.True(door.FrameProtrusion == DebugOpenings.FrameProtrusion, $"Seed {seed}: door frame {door.FrameProtrusion}.");

          // Assert: The threshold sits just above the inside floor (the outside has none).
          var threshold = DebugStructure.SlabThickness / 2 + OpeningMargins.ThresholdLift;
          Assert.True(MathF.Abs(door.Inset.MinV - threshold) < 1e-5f, $"Seed {seed}: threshold {door.Inset.MinV}, expected {threshold}.");
          Assert.True(door is { PassableFrom: EnOpeningPass.Both, PassageId: 0, Secret: false }, $"Seed {seed}: door passage data.");
        }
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

        // Act/Assert: Every window is 1×1 on the middle row of a wall, with its asset's clear area in the middle of what the
        // boundaries around leave, and up to the edge where it is joined to another; beside a corner it is the narrow one, which
        // leaves no space on the side of a neighbor.
        var joined = JoinedSides.In(map);
        var windows = Openings(map, EnOpeningKind.Window);
        foreach (var window in windows)
        {
          Assert.True(OnWallPlane(room, window.Rect), $"Seed {seed}: window {window.Rect} is not on a wall of {room}.");
          Assert.True(window.Rect is { SizeU: 1, SizeV: 1 } && window.Rect.MinV == room.Min.Z + 1, $"Seed {seed}: window rect {window.Rect}.");
          var trim = OpeningTrims.Of(map, map.Spaces[window.SpaceId - 1], window.Rect);
          var isByCorner = trim.MinU + trim.MaxU > 1e-5f;
          Assert.True(map.Strings[window.Asset] == (isByCorner ? DebugKeys.NarrowWindow : DebugKeys.Window),
            $"Seed {seed}: window {window.Rect} is {map.Strings[window.Asset]} with trims {trim}.");
          var spareU = (1f - trim.MinU - trim.MaxU - (isByCorner ? DebugOpenings.NarrowWindowClearWidth : DebugOpenings.WindowClearSize)) / 2;
          var frame = DebugOpenings.WindowFrameWidth;
          var (before, after) = (spareU, spareU);
          if (isByCorner && windows.SingleOrDefault(other => ObjectLinkRules.JoinedProblem(window, other) is null) is { } neighbor) (before, after) = neighbor.Rect.MinU < window.Rect.MinU ? (frame, 2 * spareU - frame) : (2 * spareU - frame, frame);
          var sides = joined.GetValueOrDefault(window.Id);
          Assert.True(NearInset(window.Inset, new LilInset(sides.Min ? 0 : trim.MinU + before, frame, sides.Max ? 0 : trim.MaxU + after, frame)),
            $"Seed {seed}: window inset {window.Inset}, trims {trim}.");
          Assert.True(window.FrameProtrusion == DebugOpenings.FrameProtrusion, $"Seed {seed}: window frame {window.FrameProtrusion}.");
        }
      }
    }

    [Fact]
    public void NeighborWindows_MeetFrameToFrame_WithoutWallBetweenThem()
    {
      // Arrange/Act: Every pair of windows in neighboring columns of one wall.
      var (alike, unlike) = (0, 0);
      foreach (var seed in ManySeeds)
      {
        var map = CompletedMap(seed);
        var windows = Openings(map, EnOpeningKind.Window);
        var joined = JoinedSides.In(map);
        foreach (var low in windows)
        {
          var high = windows.SingleOrDefault(other => ObjectLinkRules.JoinedProblem(low, other) is null && other.Rect.MinU == low.Rect.MaxU);
          if (high is null) continue;
          if (low.Asset == high.Asset) alike++;
          else unlike++;

          // Assert: Up to the edge they share there are only their frames, and nothing where they are joined.
          var margin = joined.GetValueOrDefault(low.Id).Max ? 0 : DebugOpenings.WindowFrameWidth;
          Assert.True(MathF.Abs(low.Inset.MaxU - margin) < 1e-5f && MathF.Abs(high.Inset.MinU - margin) < 1e-5f,
            $"Seed {seed}: windows {low.Rect} and {high.Rect} have margins {low.Inset.MaxU} and {high.Inset.MinU} between them, expected {margin}.");
        }
      }

      // Assert: The sweep met pairs of ordinary windows, and ordinary ones beside a narrow one.
      Assert.True(alike > 0 && unlike > 0, $"{alike} pairs of one asset, {unlike} of two.");
    }

    [Fact]
    public void CornerWindows_ByTheThickWall_HaveTheirInsetGrownByHalfIt()
    {
      // Arrange/Act: Windows of completed maps whose min-U or max-U end meets the thick wall.
      var found = 0;
      foreach (var seed in ManySeeds)
      {
        var map = CompletedMap(seed);
        foreach (var window in Openings(map, EnOpeningKind.Window))
        {
          var trim = OpeningTrims.Of(map, map.Spaces[window.SpaceId - 1], window.Rect);
          foreach (var (edgeTrim, margin) in new[] { (trim.MinU, window.Inset.MinU), (trim.MaxU, window.Inset.MaxU) })
          {
            if (MathF.Abs(edgeTrim - DebugStructure.ThickWallThickness / 2) > 1e-5f) continue;
            found++;

            // Assert: The margin is half the thick wall plus the frame.
            Assert.True(MathF.Abs(margin - (DebugStructure.ThickWallThickness / 2 + DebugOpenings.WindowFrameWidth)) < 1e-5f,
              $"Seed {seed}: window {window.Rect} margin {margin} by the thick wall.");
          }
        }
      }

      // Assert: The sweep met such windows.
      Assert.True(found > 0, "No window by the thick wall in the sweep.");
    }

    [Fact]
    public void DoorsAndWindows_HaveTheirFrontOutside()
    {
      foreach (var seed in Seeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);
        var room = Room(map);

        foreach (var opening in map.Openings.Where(opening => opening.Kind != EnOpeningKind.Hole))
        {
          // Act: The cells the front looks at.
          var front = opening.Rect.GetCells(opening.Front);

          // Assert: They lie outside the room; the asset is set, and it is not mirrored.
          Assert.False(room.Contains(front.Min), $"Seed {seed}: the front of {opening.Kind} {opening.Rect} looks into the room.");
          Assert.True(opening.Kind != EnOpeningKind.Doorway || map.Strings[opening.Asset] == DebugKeys.Door, $"Seed {seed}: door asset {map.Strings[opening.Asset]}.");
          Assert.False(opening.Mirrored, $"Seed {seed}: {opening.Kind} {opening.Rect} is mirrored.");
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

        // Assert: No window shares a door's wall column.
        foreach (var door in DoorRects(map))
          Assert.DoesNotContain(Openings(map, EnOpeningKind.Window),
            window => window.Rect.Axis == door.Axis && window.Rect.Plane == door.Plane && window.Rect.MinU == door.MinU);
      }
    }

    [Fact]
    public void Windows_AreNotBesideTheDoor()
    {
      foreach (var seed in ManySeeds)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);

        // Act/Assert: No window is on a door's wall within one column of that door.
        foreach (var door in DoorRects(map))
          foreach (var window in Openings(map, EnOpeningKind.Window))
            Assert.False(window.Rect.Axis == door.Axis && window.Rect.Plane == door.Plane && Math.Abs(window.Rect.MinU - door.MinU) <= 1,
              $"Seed {seed}: window {window.Rect} is beside door {door}.");
      }
    }
  }

  #endregion

  #region Window selection

  /// <summary>Which wall columns get windows.</summary>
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

    [Theory]
    [InlineData(false, 4, true)]
    [InlineData(false, 5, true)]
    [InlineData(false, 6, true)]
    [InlineData(false, 3, false)]
    [InlineData(false, 7, false)]
    [InlineData(true, 5, false)]
    public void IsAtOrBesideDoor_ByWallAndColumn(bool otherWall, int u, bool expected)
    {
      // Arrange: A door at U = 5 on the -X wall; the other wall is the -Y wall with the same U range.
      var doorWall = new PlaceholderRoom.RoomWall(EnDimension.X, 0, 0, 10, IsPlus: false);
      var sideWall = new PlaceholderRoom.RoomWall(EnDimension.Y, 0, 0, 10, IsPlus: false);
      var door = new PlaceholderRoom.WallColumn(doorWall, 5);

      // Act: Test the column.
      var actual = PlaceholderRoom.IsAtOrBesideDoor(new PlaceholderRoom.WallColumn(otherWall ? sideWall : doorWall, u), door);

      // Assert: Only the door's column and its neighbors on the same wall are excluded.
      Assert.True(actual == expected, $"Other wall {otherWall}, U {u}: {actual}, expected {expected}.");
    }
  }

  #endregion

  #region Door selection

  /// <summary>Where doors go and how many: never on a corner, a second one only in large rooms.</summary>
  public sealed class DoorSelectionTests
  {
    /// <summary>Seeds swept by the selection tests.</summary>
    private static readonly IEnumerable<int> ManySeeds = Enumerable.Range(0, 500);

    /// <summary>A room box of sizeX × sizeY × 3 cells, away from the origin.</summary>
    private static LilBox Box(int sizeX, int sizeY) => new(new LilPoint(-3, 2, 0), new LilPoint(sizeX, sizeY, 3));

    /// <summary>Doors picked for a room from a seed.</summary>
    private static IReadOnlyList<PlaceholderRoom.WallColumn> Doors(LilBox room, int seed) =>
      PlaceholderRoom.PickDoors(new SeededRandom(seed), room, PlaceholderRoom.Walls(room));

    [Theory]
    [InlineData(4, 1, new[] { 2, 3 })]
    [InlineData(8, -2, new[] { -1, 0, 1, 2, 3, 4 })]
    public void DoorColumns_ExcludeBothEnds(int sizeU, int minU, int[] expected)
    {
      // Arrange: A wall of sizeU columns from minU.
      var wall = new PlaceholderRoom.RoomWall(EnDimension.X, 0, minU, sizeU, IsPlus: false);

      // Act: Its door columns.
      var columns = PlaceholderRoom.DoorColumns(wall).Select(column => column.U).ToArray();

      // Assert: Every column except the first and the last, ascending, all on the wall.
      Assert.True(columns.SequenceEqual(expected), $"Door columns: {string.Join(", ", columns)}.");
      Assert.True(PlaceholderRoom.DoorColumns(wall).All(column => column.Wall == wall), "A door column is on another wall.");
    }

    [Theory]
    [InlineData(7, 7, true)]
    [InlineData(8, 7, true)]
    [InlineData(8, 8, true)]
    [InlineData(6, 8, false)]
    [InlineData(7, 6, false)]
    [InlineData(4, 4, false)]
    public void AllowsSecondDoor_BySize(int sizeX, int sizeY, bool expected)
    {
      // Act: Ask for a room of that size.
      var actual = PlaceholderRoom.AllowsSecondDoor(Box(sizeX, sizeY));

      // Assert: Only rooms at least 7 × 7 allow a second door.
      Assert.True(actual == expected, $"Room {sizeX} × {sizeY}: {actual}, expected {expected}.");
    }

    [Theory]
    [InlineData(4, 4)]
    [InlineData(4, 8)]
    [InlineData(8, 8)]
    public void PickDoors_NeverOnCorner(int sizeX, int sizeY)
    {
      var room = Box(sizeX, sizeY);
      foreach (var seed in ManySeeds)
      {
        // Act: Pick doors.
        var doors = Doors(room, seed);

        // Assert: Every door is on a door column of its wall, so neither in the first nor in the last column.
        foreach (var door in doors)
          Assert.True(PlaceholderRoom.DoorColumns(door.Wall).Contains(door) && door.U > door.Wall.MinU && door.U < door.Wall.MinU + door.Wall.SizeU - 1,
            $"Seed {seed}: door at U {door.U} on wall {door.Wall} is on a corner.");
      }
    }

    [Fact]
    public void PickDoors_LargeRoom_SometimesAddsSecondDoorOnDifferentWall()
    {
      // Arrange: An 8 × 8 room.
      var room = Box(8, 8);
      var twoDoors = 0;

      foreach (var seed in ManySeeds)
      {
        // Act: Pick doors.
        var doors = Doors(room, seed);

        // Assert: One or two doors; two are on different walls.
        Assert.True(doors.Count is 1 or 2, $"Seed {seed}: {doors.Count} doors.");
        if (doors.Count < 2) continue;
        Assert.True(doors[0].Wall != doors[1].Wall, $"Seed {seed}: both doors on wall {doors[0].Wall}.");
        twoDoors++;
      }

      // Assert: About one room in five gets a second door (loose bounds around 20%).
      var share = twoDoors / (float)ManySeeds.Count();
      Assert.True(share is > 0.1f and < 0.3f, $"Share of rooms with two doors: {share}.");
    }

    [Theory]
    [InlineData(6, 8)]
    [InlineData(8, 6)]
    [InlineData(4, 4)]
    public void PickDoors_SmallRoom_HasOneDoor(int sizeX, int sizeY)
    {
      var room = Box(sizeX, sizeY);
      foreach (var seed in ManySeeds)
      {
        // Act: Pick doors.
        var doors = Doors(room, seed);

        // Assert: Exactly one.
        Assert.True(doors.Count == 1, $"Seed {seed}: {doors.Count} doors in a {sizeX} × {sizeY} room.");
      }
    }

    [Fact]
    public void PickDoors_WithSameSeed_PicksSame()
    {
      var room = Box(8, 7);
      foreach (var seed in Enumerable.Range(0, 50))
      {
        // Act: Pick twice with the same seed.
        var (first, second) = (Doors(room, seed), Doors(room, seed));

        // Assert: Identical doors.
        Assert.True(first.SequenceEqual(second), $"Seed {seed}: doors differ.");
      }
    }
  }

  #endregion

  #region Joined windows

  /// <summary>Which neighboring windows become one wide window.</summary>
  public sealed class JoinTests
  {
    /// <summary>The −X wall and the −Y wall of a 10-column room.</summary>
    private static readonly PlaceholderRoom.RoomWall WallX = new(EnDimension.X, 0, 0, 10, IsPlus: false),
      WallY = new(EnDimension.Y, 0, 0, 10, IsPlus: false);

    /// <summary>Window columns: a run of three on the −X wall (U 2–4), a lone one (U 7), and a pair on the −Y wall
    /// (U 8–9), whose U 8 follows −X U 7 in the list but lies on another wall.</summary>
    private static readonly PlaceholderRoom.WallColumn[] Columns =
      [new(WallX, 2), new(WallX, 3), new(WallX, 4), new(WallX, 7), new(WallY, 8), new(WallY, 9)];

    /// <summary>Every window of <see cref="Columns"/> can be joined.</summary>
    private static readonly bool[] AllJoinable = Columns.Select(_ => true).ToArray();

    [Fact]
    public void PickJoins_WithFullChance_JoinsEveryNeighborPairOnOneWall()
    {
      // Act: Join with certainty.
      var joins = PlaceholderRoom.PickJoins(new SeededRandom(1), Columns, AllJoinable, 1f);

      // Assert: Pairs (2, 3), (3, 4) on −X and (8, 9) on −Y; never across a gap or a wall change.
      Assert.Equal([0, 1, 4], joins);
    }

    [Fact]
    public void PickJoins_WithAWindowThatCantBeJoined_SkipsItsPairs_WithoutARoll()
    {
      // Arrange: The middle window of the run can't be joined, so only the pair on the other wall is left.
      var random = new SeededRandom(1);
      var expected = new SeededRandom(1);
      expected.NextBool(1f);

      // Act: Join with certainty.
      var joins = PlaceholderRoom.PickJoins(random, Columns, [true, false, true, true, true, true], 1f);

      // Assert: That pair alone, after one roll.
      Assert.Equal([4], joins);
      Assert.True(random.NextInt(1 << 30) == expected.NextInt(1 << 30), "A pair that can't be joined made a roll.");
    }

    [Fact]
    public void PickJoins_WithZeroChance_JoinsNothing()
    {
      // Act: Never join.
      var joins = PlaceholderRoom.PickJoins(new SeededRandom(1), Columns, AllJoinable, 0f);

      // Assert: No pair.
      Assert.Empty(joins);
    }

    [Fact]
    public void PickJoins_WithSameSeed_JoinsSame()
    {
      // Act: Two picks from the same seed.
      var first = PlaceholderRoom.PickJoins(new SeededRandom(7), Columns, AllJoinable, PlaceholderRoom.JoinChance);
      var second = PlaceholderRoom.PickJoins(new SeededRandom(7), Columns, AllJoinable, PlaceholderRoom.JoinChance);

      // Assert: Identical.
      Assert.Equal(first, second);
    }

    [Fact]
    public void CompletedMaps_JoinOnlyNeighborWindows_AndSometimesLeaveNeighborsApart()
    {
      var joinedPairs = 0;
      var separatePairs = 0;
      foreach (var seed in Enumerable.Range(0, 100))
      {
        // Arrange: A completed map and its windows.
        var map = CompletedMap(seed);
        var windows = Openings(map, EnOpeningKind.Window);

        // Act: The live links and the neighbor pairs of windows.
        var links = MapObjects.Live(map.ObjectLinks).Where(link => link.Kind == EnObjectLinkKind.Joined).ToList();
        var neighborPairs = windows.SelectMany(a => windows.Where(b => a.Id < b.Id && ObjectLinkRules.JoinedProblem(a, b) is null), (a, b) => (a.Id, b.Id))
          .ToList();

        // Assert: Every joined link joins two neighboring windows.
        foreach (var link in links)
        {
          var pair = (Math.Min(link.A.Id, link.B.Id), Math.Max(link.A.Id, link.B.Id));
          Assert.True(link.A.Kind == EnMapObjectKind.Opening && link.B.Kind == EnMapObjectKind.Opening && neighborPairs.Contains(pair),
            $"Seed {seed}: joined link {link.Id} ({link.A}, {link.B}) is not a pair of neighboring windows.");
          Assert.True(new[] { link.A.Id, link.B.Id }.All(id => map.Strings[map.Openings[id - 1].Asset] == DebugKeys.Window),
            $"Seed {seed}: joined link {link.Id} joins a window without joined parts.");
        }
        joinedPairs += links.Count;
        separatePairs += neighborPairs.Count - links.Count;
      }

      // Assert: Over the seeds both outcomes occur.
      Assert.True(joinedPairs > 0 && separatePairs > 0, $"Joined pairs {joinedPairs}, separate neighbor pairs {separatePairs}.");
    }
  }

  #endregion

  #region Curtains and padlocks

  /// <summary>Which windows have curtains and which doors a padlock.</summary>
  public sealed class DressingTests
  {
    /// <summary>Seeds swept to compare how often a dressing occurs with its chance.</summary>
    private const int ChanceSeeds = 400;

    /// <summary>How far such a share may be from its chance: more than 4 standard deviations of the at least 400 rolls.</summary>
    private const float ShareTolerance = 0.09f;

    [Fact]
    public void PickCurtains_WithFullAndZeroChance_PicksAllOrNone()
    {
      // Act/Assert: Five windows, of which 1 and 2 are joined.
      Assert.Equal([true, true, true, true, true], PlaceholderRoom.PickCurtains(new SeededRandom(1), 5, [1], 1f));
      Assert.Equal([false, false, false, false, false], PlaceholderRoom.PickCurtains(new SeededRandom(1), 5, [1], 0f));
    }

    [Fact]
    public void PickCurtains_RollsOncePerRow()
    {
      for (var seed = 0; seed < 20; seed++)
      {
        // Arrange: A row of three windows (0-2), a lone one (3) and a pair (4, 5): three rolls.
        var expected = new SeededRandom(seed);
        var (row, lone, pair) = (expected.NextBool(0.5f), expected.NextBool(0.5f), expected.NextBool(0.5f));

        // Act: Pick.
        var random = new SeededRandom(seed);
        var curtains = PlaceholderRoom.PickCurtains(random, 6, [0, 1, 4], 0.5f);

        // Assert: Every window of a row has what its row rolled, and nothing else was drawn.
        Assert.Equal([row, row, row, lone, pair, pair], curtains);
        Assert.True(random.NextInt(1 << 30) == expected.NextInt(1 << 30), $"Seed {seed}: not one roll per row.");
      }
    }

    [Fact]
    public void PickCurtains_WithoutWindows_PicksNothing()
    {
      // Act/Assert: No window, no curtain.
      Assert.Empty(PlaceholderRoom.PickCurtains(new SeededRandom(1), 0, [], 1f));
    }

    [Fact]
    public void Windows_HaveCurtainsInTheRoom_AllOfARowOrNone_AsOftenAsTheirChance()
    {
      var (rows, curtained, wideCurtained, wideBare) = (0, 0, 0, 0);
      for (var seed = 0; seed < ChanceSeeds; seed++)
      {
        // Arrange: A completed map, its windows, and to which one each is joined on its lower side.
        var map = CompletedMap(seed);
        var windows = Openings(map, EnOpeningKind.Window);
        var joined = JoinedSides.In(map);

        foreach (var window in windows)
        {
          // Assert: Nothing outside (the front); in the room a curtain or nothing.
          var hasCurtain = window.DressingBack != 0;
          Assert.True(window.DressingFront == 0, $"Seed {seed}: window {window.Rect} is dressed outside.");
          Assert.True(!hasCurtain || map.Strings[window.DressingBack] == DebugKeys.Curtain, $"Seed {seed}: window {window.Rect} has {map.Strings[window.DressingBack]}.");
          Assert.True((window.DressingFrontDepth, window.DressingBackDepth) == (0f, hasCurtain ? DebugOpenings.DressingDepth : 0f),
            $"Seed {seed}: dressings of window {window.Rect} are {window.DressingFrontDepth} and {window.DressingBackDepth} m deep.");

          var sides = joined.GetValueOrDefault(window.Id);
          if (sides.Min)
          {
            // Assert: As the window it is joined to.
            var low = windows.Single(other => ObjectLinkRules.JoinedProblem(other, window) is null && other.Rect.MaxU == window.Rect.MinU);
            Assert.True(low.DressingBack == window.DressingBack, $"Seed {seed}: only one of the joined windows {low.Rect} and {window.Rect} has a curtain.");
            continue;
          }

          // Act: Count the row that starts here.
          rows++;
          if (hasCurtain) curtained++;
          if (sides.Max && hasCurtain) wideCurtained++;
          if (sides.Max && !hasCurtain) wideBare++;
        }
      }

      // Assert: A quarter of the rows, wide ones among them.
      var share = (float)curtained / rows;
      Assert.True(rows >= 400 && MathF.Abs(share - 0.25f) < ShareTolerance, $"{curtained} of {rows} windows have a curtain.");
      Assert.True(wideCurtained > 0 && wideBare > 0, $"{wideCurtained} wide windows with a curtain, {wideBare} without.");
    }

    [Fact]
    public void Doors_HaveAPadlockOutsideOnly_AsOftenAsItsChance()
    {
      var (doors, locked) = (0, 0);
      for (var seed = 0; seed < ChanceSeeds; seed++)
      {
        // Arrange: A completed map.
        var map = CompletedMap(seed);

        foreach (var door in Openings(map, EnOpeningKind.Doorway))
        {
          // Assert: Nothing in the room, where the leaf lies deep in the wall; outside (the front) a padlock or nothing.
          Assert.True(door.DressingBack == 0, $"Seed {seed}: door {door.Rect} is dressed in the room.");
          Assert.True(door.DressingFront == 0 || map.Strings[door.DressingFront] == DebugKeys.Lock, $"Seed {seed}: door {door.Rect} has {map.Strings[door.DressingFront]}.");
          Assert.True((door.DressingFrontDepth, door.DressingBackDepth) == (door.DressingFront != 0 ? DebugOpenings.DressingDepth : 0f, 0f),
            $"Seed {seed}: dressings of door {door.Rect} are {door.DressingFrontDepth} and {door.DressingBackDepth} m deep.");

          // Assert: Only a look: no condition that nothing could meet.
          Assert.True(door.Locks.Count == 0, $"Seed {seed}: door {door.Rect} has {door.Locks.Count} locks.");
          doors++;
          if (door.DressingFront != 0) locked++;
        }
      }

      // Assert: As often as the chance says.
      var share = (float)locked / doors;
      Assert.True(MathF.Abs(share - PlaceholderRoom.LockChance) < ShareTolerance, $"{locked} of {doors} doors have a padlock.");
    }
  }

  #endregion

  #region Climb

  /// <summary>The climb onto the roof: stairs or a ladder.</summary>
  public sealed class ClimbTests
  {
    /// <summary>Seeds swept by the climb tests.</summary>
    private static readonly long[] ClimbSeeds = Enumerable.Range(0, 150).Select(seed => (long)seed).ToArray();

    /// <summary>Completed maps of <see cref="ClimbSeeds"/>, made once for all tests of the class.</summary>
    private static readonly Lazy<IReadOnlyList<(long Seed, LilMap Map)>> Maps =
      new(() => ClimbSeeds.Select(seed => (seed, CompletedMap(seed))).ToList());

    /// <summary>Completed maps whose room has a climb of a kind, with it.</summary>
    private static IEnumerable<(long Seed, LilMap Map, LilFeature Climb)> WithClimb(EnFeatureKind kind) =>
      Maps.Value.SelectMany(entry => entry.Map.Features.Where(feature => feature.Kind == kind).Select(feature => (entry.Seed, entry.Map, feature)));

    [Fact]
    public void Climbs_StairsOnlyInLongRooms_LaddersOnlyInWideRooms_NeverBoth()
    {
      var (stairs, ladders) = (0, 0);
      foreach (var (seed, map) in Maps.Value)
      {
        // Arrange: The room and its climbs.
        var room = Room(map);
        var climbs = map.Features.Where(feature => !feature.Removed).ToList();

        // Act/Assert: At most one climb; stairs need a side of StairsMinRoomLength, a ladder both sides of LadderMinRoomSize.
        Assert.True(climbs.Count <= 1, $"Seed {seed}: {climbs.Count} climbs.");
        if (climbs.Count == 0) continue;
        if (climbs[0].Kind == EnFeatureKind.Stairs)
        {
          stairs++;
          Assert.True(Math.Max(room.Size.X, room.Size.Y) >= PlaceholderRoom.StairsMinRoomLength, $"Seed {seed}: stairs in room {room}.");
        }
        else
        {
          ladders++;
          Assert.True(climbs[0].Kind == EnFeatureKind.Ladder, $"Seed {seed}: a {climbs[0].Kind}.");
          Assert.True(Math.Min(room.Size.X, room.Size.Y) >= PlaceholderRoom.LadderMinRoomSize, $"Seed {seed}: a ladder in room {room}.");
        }
      }

      // Assert: Both kinds occur.
      Assert.True(stairs > 0 && ladders > 0, $"{stairs} stairs, {ladders} ladders.");
    }

    [Fact]
    public void Stairs_RunAlongAWall_FromTheFloorThroughTheRoof()
    {
      foreach (var (seed, map, stairs) in WithClimb(EnFeatureKind.Stairs))
      {
        // Arrange: The room and the stairs' extents.
        var room = Room(map);
        var space = map.Spaces[stairs.SpaceId - 1];
        var box = stairs.Box;
        var direction = stairs.Direction!.Value;
        var (length, width) = StairRules.Extents(box, direction);

        // Act/Assert: A Straight one cell wide, StairsLength long, from the room's floor to the layer above the roof; inside
        // the room's columns, along one of its walls.
        Assert.True(stairs.Shape == EnFeatureShape.Straight && width == PlaceholderRoom.StairsWidth && length == PlaceholderRoom.StairsLength,
          $"Seed {seed}: {stairs.Shape} {length} × {width}.");
        Assert.True(box.Min.Z == room.Min.Z && box.Size.Z == room.Size.Z + 1, $"Seed {seed}: box {box} in room {room}.");
        var columns = new LilBox(new LilPoint(room.Min.X, room.Min.Y, box.Min.Z), new LilPoint(room.Size.X, room.Size.Y, box.Size.Z));
        Assert.True(columns.Contains(box), $"Seed {seed}: box {box} leaves room {room}.");
        var alongWall = direction is EnDir.N or EnDir.S
          ? box.Min.X == room.Min.X || box.Max.X == room.Max.X
          : box.Min.Y == room.Min.Y || box.Max.Y == room.Max.Y;
        Assert.True(alongWall, $"Seed {seed}: box {box} heading {direction} is off the walls of room {room}.");

        // Assert: The roof faces over the box are cleared; the landing is a room cell; the rise is the storey's.
        foreach (var cell in box.Cells().Where(cell => cell.Z == room.Max.Z))
          Assert.True(space.GetFace(new LilFaceRef(cell, EnDimension.Z)).IsEmpty, $"Seed {seed}: roof face over {cell} not cleared.");
        var (dx, dy) = direction.GetOffset();
        var (lower, _) = StairRules.Ends(box, direction, stairs.Shape);
        var landing = new LilPoint(lower.Min.X - dx, lower.Min.Y - dy, lower.Min.Z);
        Assert.True(room.Contains(landing), $"Seed {seed}: landing {landing} outside room {room}.");
        Assert.True(StairRules.Rise(map, stairs) is { } rise && MathF.Abs(rise - MapBuilderPlaceholder.InsideHeight) <= 1e-4f,
          $"Seed {seed}: rise {StairRules.Rise(map, stairs)}.");
      }
    }

    [Fact]
    public void Ladder_StandsOnAWall_UnderABoundHoleInTheRoof()
    {
      foreach (var (seed, map, ladder) in WithClimb(EnFeatureKind.Ladder))
      {
        // Arrange: The room and the ladder's wall face.
        var room = Room(map);
        var space = map.Spaces[ladder.SpaceId - 1];
        var box = ladder.Box;

        // Act/Assert: One room column high, from the floor; mounted on a wall face with a boundary.
        Assert.True(box.Size == new LilPoint(1, 1, room.Size.Z) && box.Min.Z == room.Min.Z && room.Contains(box), $"Seed {seed}: box {box} in room {room}.");
        Assert.True(ladder.Mount.IsWall() && ladder.Shape == EnFeatureShape.None, $"Seed {seed}: mount {ladder.Mount}, shape {ladder.Shape}.");
        foreach (var cell in box.Cells())
        {
          var (face, _) = FaceAddressing.FaceOf(cell, ladder.Mount);
          Assert.True(space.GetFace(face).BoundaryType != 0 && space.GetFace(face).Opening == 0,
            $"Seed {seed}: the ladder's wall face {face} is missing or open.");
        }

        // Assert: One hole on its column's roof face, passable both ways, bound to the ladder.
        var hole = Assert.Single(Openings(map, EnOpeningKind.Hole));
        Assert.True(hole.Rect == new LilFaceRect(EnDimension.Z, room.Max.Z, box.Min.X, box.Min.Y, 1, 1) && hole.PassableFrom == EnOpeningPass.Both,
          $"Seed {seed}: hole {hole.Rect} {hole.PassableFrom} over ladder {box}.");
        var links = LevelMapQueries.GetLinks(map, LilMapObjectRef.Opening(hole.Id));
        Assert.True(links.Any(link => link.Kind == EnObjectLinkKind.Bound
          && new[] { link.A, link.B }.ToHashSet().SetEquals([LilMapObjectRef.Opening(hole.Id), LilMapObjectRef.Feature(ladder.Id)])),
          $"Seed {seed}: the hole is not bound to the ladder.");
      }
    }

    [Fact]
    public void Climb_HasNoOpeningInTheWallsBesideIt()
    {
      foreach (var (seed, map) in Maps.Value)
      {
        // Arrange: The room, and the faces on its wall planes beside the climb's room cells.
        var room = Room(map);
        var space = map.Spaces[0];
        foreach (var climb in map.Features)
          foreach (var cell in climb.Box.Cells().Where(room.Contains))
            foreach (var mount in new[] { EnMount.XMinus, EnMount.XPlus, EnMount.YMinus, EnMount.YPlus })
            {
              var (face, _) = FaceAddressing.FaceOf(cell, mount);
              var rect = new LilFaceRect(face.Axis, face.Plane, face.Axis == EnDimension.X ? cell.Y : cell.X, cell.Z, 1, 1);
              if (!OnWallPlane(room, rect)) continue;

              // Act/Assert: No opening there.
              Assert.True(space.GetFace(face).Opening == 0, $"Seed {seed}: an opening in face {face} beside the {climb.Kind} {climb.Box}.");
            }
      }
    }

    [Fact]
    public void Climbs_AreDrawnClearOfEveryFrame_AndTheRoofHoleHasNone()
    {
      var ladderHoles = 0;
      foreach (var (seed, map, climb) in WithClimb(EnFeatureKind.Stairs).Concat(WithClimb(EnFeatureKind.Ladder)))
      {
        // Arrange: The climb's drawn box.
        var (min, max) = FeatureFitRules.DrawnBoxOf(map, climb)!.Value;

        foreach (var opening in map.Openings)
        {
          // Act/Assert: A hole has no frame; no other opening's frame reaches into the climb.
          if (opening.Kind == EnOpeningKind.Hole)
          {
            ladderHoles++;
            Assert.True(opening.FrameProtrusion == 0f, $"Seed {seed}: hole with a frame {opening.FrameProtrusion}.");
            continue;
          }
          var (frameMin, frameMax) = FrameBoxes.Of(map, opening);
          Assert.False(FrameBoxes.Overlap(min, max, frameMin, frameMax), $"Seed {seed}: {climb.Kind} {min}..{max} in the frame {frameMin}..{frameMax}.");
        }
      }

      // Assert: There were holes to look at.
      Assert.True(ladderHoles > 0, "No hole in any map.");
    }

    [Fact]
    public void Climbs_AreDrawnInsideTheirCells_FromTheirWallsSurface()
    {
      var thick = 0;
      foreach (var (seed, map, climb) in WithClimb(EnFeatureKind.Stairs).Concat(WithClimb(EnFeatureKind.Ladder)))
      {
        // Arrange: The climb's drawn box, and the side of its box its wall stands on.
        var room = Room(map);
        var box = climb.Box;
        var isStairs = climb.Kind == EnFeatureKind.Stairs;
        var drawn = FeatureFitRules.DrawnBoxOf(map, climb);
        Assert.True(drawn is not null, $"Seed {seed}: the {climb.Kind} has no drawn box.");
        var (min, max) = drawn!.Value;
        var axis = isStairs ? DrawnFit.FittedAxis(climb)!.Value : DrawnFit.MountAxis(climb.Mount);
        var onMinus = isStairs ? DrawnFit.Get(box.Min, axis) == DrawnFit.Get(room.Min, axis) : !DrawnFit.IsPositive(climb.Mount);
        var side = axis == EnDimension.X ? (onMinus ? EnMount.XMinus : EnMount.XPlus) : onMinus ? EnMount.YMinus : EnMount.YPlus;
        var (face, _) = FaceAddressing.FaceOf(onMinus ? box.Min : new LilPoint(box.Max.X - 1, box.Max.Y - 1, box.Min.Z), side);
        var thickness = map.BoundaryTypes[map.Spaces[0].GetFace(face).BoundaryType].Thickness;
        if (thickness == DebugStructure.ThickWallThickness) thick++;

        // Act/Assert: Within its cells, so nothing spills into the room.
        var (cornerMin, cornerMax) = (DrawnFit.ToVector(box.Min), DrawnFit.ToVector(box.Max));
        var slack = new System.Numerics.Vector3(1e-4f);
        Assert.True(System.Numerics.Vector3.Min(min + slack, cornerMin) == cornerMin && System.Numerics.Vector3.Max(max - slack, cornerMax) == cornerMax,
          $"Seed {seed}: {climb.Kind} {box} is drawn {min}..{max}.");

        // Assert: It starts at its wall's surface; the stairs reach their cells' other edge, the ladder has its size.
        var gap = onMinus ? DrawnFit.Get(min, axis) - DrawnFit.Get(cornerMin, axis) : DrawnFit.Get(cornerMax, axis) - DrawnFit.Get(max, axis);
        Assert.True(MathF.Abs(gap - thickness / 2) <= 1e-4f, $"Seed {seed}: {climb.Kind} starts {gap} m off the plane of a {thickness} m wall.");
        var depth = DrawnFit.Get(max, axis) - DrawnFit.Get(min, axis);
        var expected = isStairs ? 1f - thickness / 2 : PlaceholderRoom.LadderDepth;
        Assert.True(MathF.Abs(depth - expected) <= 1e-4f, $"Seed {seed}: {climb.Kind} reaches {depth} m off a {thickness} m wall, expected {expected}.");
        if (isStairs) continue;
        var along = axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
        var width = DrawnFit.Get(max, along) - DrawnFit.Get(min, along);
        Assert.True(MathF.Abs(width - PlaceholderRoom.LadderWidth) <= 1e-4f, $"Seed {seed}: the ladder is {width} m wide.");
      }

      // Assert: Some climbs stand by the thick wall, so the rule is exercised.
      Assert.True(thick > 0, "No climb stands by the thick wall.");
    }

    [Fact]
    public void CompletedMapsWithClimbs_ValidateClean_IncludingTheRise()
    {
      foreach (var (seed, map) in Maps.Value.Where(entry => entry.Map.Features.Count > 0))
      {
        // Act: Validate it.
        var result = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate();

        // Assert: Neither errors nor warnings.
        Assert.True(result.Success && result.Issues.Count == 0,
          $"Seed {seed}: {string.Join("; ", result.Issues.Select(issue => $"{issue.Severity} {issue.Code}: {issue.Message}"))}");
      }
    }

    [Theory]
    [InlineData(EnFeatureKind.Stairs)]
    [InlineData(EnFeatureKind.Ladder)]
    public void Climb_WithSameSeed_ProducesIdenticalMaps(EnFeatureKind kind)
    {
      // Arrange: The first seed whose room has a climb of the kind.
      var seed = WithClimb(kind).First().Seed;

      // Act: Complete it twice.
      var (first, second) = (CompletedMap(seed), CompletedMap(seed));

      // Assert: Identical maps.
      DeepAssert.Equal(first, second);
    }
  }

  #endregion

  #region Climb spots

  /// <summary>
  /// The climb spot lists skip what the editor would refuse (<see cref="LevelMapEditor.FindFeatureConflicts"/>), on a hand
  /// map: a room box in the open hall of <see cref="TestMaps.Stairs"/>, no walls unless a test adds them.
  /// </summary>
  public sealed class ClimbSpotTests
  {
    /// <summary>Storey height, cells: the placeholder's inside height.</summary>
    private const int Storey = MapBuilderPlaceholder.InsideHeight;

    /// <summary>A room just long enough for stairs along X, 4 cells deep, a storey high.</summary>
    private static readonly LilBox Room = new(new LilPoint(0, 0, 0), new LilPoint(PlaceholderRoom.StairsMinRoomLength, 4, Storey));

    [Fact]
    public void StairsSpots_SkipEverySpotOverASolidCell_AndKeepTheOthers()
    {
      // Arrange: The spots of the open room; then a solid cell beside the first spot's wall, at its first column.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var before = PlaceholderRoom.StairsSpots(editor, TestMaps.Stairs.Space, Room, []);
      Assert.True(before.Count > 0, "The open room has no stairs spots.");
      var (wall, u) = (before[0].Wall, before[0].FirstU);
      editor.SetCell(TestMaps.Stairs.Space, PlaceholderRoom.CellBeside(new PlaceholderRoom.WallColumn(wall, u), Room.Min.Z + 1), LilCell.Solid());

      // Act: List the spots again.
      var after = PlaceholderRoom.StairsSpots(editor, TestMaps.Stairs.Space, Room, []);

      // Assert: Exactly the spots whose box covers that column of that wall are gone, in the same order otherwise.
      var expected = before.Where(spot => !(spot.Wall == wall && spot.FirstU <= u && u < spot.FirstU + PlaceholderRoom.StairsLength)).ToList();
      Assert.True(expected.Count < before.Count && expected.Count > 0, $"{before.Count} spots, {expected.Count} expected to remain.");
      Assert.True(after.SequenceEqual(expected), $"Remaining: {string.Join(", ", after)}.");
    }

    [Fact]
    public void LadderSpots_OnlyOnAWallTheLadderCanHangOn()
    {
      // Arrange: A mountable wall on the room's −X plane only.
      var editor = TestMaps.Stairs.CreateEditor(Storey);
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "wall", Kind = EnBoundaryKind.Wall, Thickness = 0.15f,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, Room.Min.X, Room.Min.Y, Room.Min.Z, Room.Size.Y, Room.Size.Z),
        new LilFace(wall, 0, 0, 0));

      // Act: List the ladder spots.
      var spots = PlaceholderRoom.LadderSpots(editor, TestMaps.Stairs.Space, Room, []);

      // Assert: Some spots, all on that wall: a ladder elsewhere would have nothing to hang on.
      Assert.True(spots.Count > 0 && spots.All(column => column.Wall.Axis == EnDimension.X && !column.Wall.IsPlus),
        $"Spots: {string.Join(", ", spots)}.");
    }
  }

  #endregion

  #region Validator

  /// <summary>Completed rooms pass map validation.</summary>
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
