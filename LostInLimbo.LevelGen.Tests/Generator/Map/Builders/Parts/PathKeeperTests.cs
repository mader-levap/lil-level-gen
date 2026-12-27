using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Config.Map.Validator;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Internal.Generator.Map.Validator;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using LostInLimbo.LevelGen.Tests.Helpers;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps.Paths;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts;

/// <summary>
/// Tests of <see cref="PathKeeper"/> on <see cref="TestMaps.Paths"/>: the runs it reserves, how it routes, what the paths
/// keep out, when it gives up, column heights, determinism and input checks.
/// </summary>
public sealed class PathKeeperTests
{
  /// <summary>Type key prefix the tests pass.</summary>
  private const string Prefix = "test.";

  /// <summary>Tolerance of meter comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>A floor cell of the room.</summary>
  private static LilPoint At(int x, int y) => new(x, y, 0);

  /// <summary>Join targets in the room with the test prefix.</summary>
  private static PathResult Join(LevelMapEditor editor, params LilPoint[] targets) =>
    PathKeeper.Join(editor, Room, targets, Prefix);

  /// <summary>Type key of an entity.</summary>
  private static string KeyOf(LilMap map, LilEntity entity) => map.Strings[map.EntityTypes[entity.Type].Key];

  /// <summary>Live path reservations, by id.</summary>
  private static List<LilEntity> Reservations(LilMap map) =>
    map.Entities.Where(entity => !entity.Removed && KeyOf(map, entity).StartsWith(Prefix + PathKeeper.KeyPrefix, StringComparison.Ordinal)).ToList();

  /// <summary>Footprint of an entity.</summary>
  private static LilBox Footprint(LilMap map, LilEntity entity) => EntityFootprint.Cells(entity, map.EntityTypes[entity.Type]);

  /// <summary>The floor-level cells of an entity's footprint.</summary>
  private static HashSet<LilPoint> FloorCells(LilMap map, LilEntity entity) =>
    Footprint(map, entity).Cells().Where(cell => cell.Z == 0).ToHashSet();

  /// <summary>All floor-level cells covered by path reservations.</summary>
  private static HashSet<LilPoint> PathCells(LilMap map) =>
    Reservations(map).SelectMany(entity => FloorCells(map, entity)).ToHashSet();

  /// <summary>A short description of the reservations, for messages.</summary>
  private static string Describe(LilMap map) =>
    string.Join("; ", Reservations(map).Select(entity => $"{KeyOf(map, entity)} {Footprint(map, entity)}"));

  /// <summary>Lay a slab on a horizontal plane over a box of columns (a lower ceiling).</summary>
  private static void Ceiling(LevelMapEditor editor, int plane, int x0, int y0, int sizeX, int sizeY) =>
    editor.FillFaces(Space, new LilFaceRect(EnDimension.Z, plane, x0, y0, sizeX, sizeY), new LilFace(Slab, 0, 0, 0));

  #region Shapes

  /// <summary>The runs a route is cut into.</summary>
  public sealed class ShapeTests
  {
    [Fact]
    public void OppositeWalls_GiveOneStraightRun()
    {
      // Arrange: Targets at both ends of row 2.
      var editor = CreateEditor();
      var map = editor.Map;

      // Act: Join them.
      var result = Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: One reservation of the full row, 2 cells high, keyed by its size; nothing unjoined.
      var reservation = Assert.Single(Reservations(map));
      Assert.True(result.Unjoined.Count == 0 && result.ReservationIds.SequenceEqual([reservation.Id]),
        $"Ids {string.Join(", ", result.ReservationIds)}, unjoined {string.Join(", ", result.Unjoined)}.");
      Assert.True(reservation.Kind == EnEntityKind.Reserve && KeyOf(map, reservation) == "test.reserve.path.len7.z2",
        $"{reservation.Kind} {KeyOf(map, reservation)}.");
      var footprint = Footprint(map, reservation);
      Assert.True(footprint == TestMaps.Box(0, 2, 0, SizeX - 1, 2, 1), $"Footprint {footprint}.");
    }

    [Fact]
    public void Run_HasTheInsetBodyBox_AlongTheRun()
    {
      // Arrange/Act: A row-long run.
      var editor = CreateEditor();
      var map = editor.Map;
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: Its type is a body box inset on every side, its local +Y turned along +X; its pivot is the run's center.
      var reservation = Assert.Single(Reservations(map));
      var type = map.EntityTypes[reservation.Type];
      var inset = PathKeeper.Inset;
      Assert.True(type.Occupancy == EnOccupancy.Body, $"Occupancy {type.Occupancy}.");
      Assert.True(Near(type.BoxMin, new(-0.5f + inset, -SizeX / 2f + inset, inset)) && Near(type.BoxMax, new(0.5f - inset, SizeX / 2f - inset, 2 - inset)),
        $"Box {type.BoxMin}..{type.BoxMax}.");
      Assert.True(Near(reservation.Position, new(SizeX / 2f, 2.5f, 0f)) && reservation.Anchor == At(SizeX / 2, 2) && reservation.Mount == EnMount.None,
        $"Position {reservation.Position}, anchor {reservation.Anchor}, mount {reservation.Mount}.");
      var along = System.Numerics.Vector3.Transform(System.Numerics.Vector3.UnitY, reservation.Rotation);
      Assert.True(Near(along, System.Numerics.Vector3.UnitX), $"Local +Y points {along}.");
    }

    [Fact]
    public void AdjacentWalls_GiveTwoRunsSharingTheCorner()
    {
      // Arrange: A target on the west wall and one on the south wall.
      var editor = CreateEditor();
      var map = editor.Map;

      // Act: Join them.
      Join(editor, At(0, 2), At(3, 0));

      // Assert: Two straight runs (one turn) over the 6 cells of a shortest route; they share one cell, the corner.
      var reservations = Reservations(map);
      Assert.True(reservations.Count == 2, $"Reservations: {Describe(map)}.");
      var (first, second) = (FloorCells(map, reservations[0]), FloorCells(map, reservations[1]));
      Assert.True(first.Union(second).Count() == 6, $"Cells: {Describe(map)}.");
      var shared = first.Intersect(second).ToList();
      Assert.True(shared.Count == 1, $"Shared cells {string.Join(", ", shared)}.");
      Assert.True(first.All(cell => cell.X == shared[0].X) || first.All(cell => cell.Y == shared[0].Y), $"First run not straight: {Describe(map)}.");
      Assert.True(second.All(cell => cell.X == shared[0].X) || second.All(cell => cell.Y == shared[0].Y), $"Second run not straight: {Describe(map)}.");
    }

    [Fact]
    public void ThirdTarget_JoinsTheNearestCellOfThePath()
    {
      // Arrange: A path along row 2.
      var editor = CreateEditor();
      var map = editor.Map;

      // Act: Join a third target on the north wall above the row's middle.
      Join(editor, At(0, 2), At(SizeX - 1, 2), At(3, SizeY - 1));

      // Assert: The third target adds one straight run of 3 cells down to the row.
      var reservations = Reservations(map);
      Assert.True(reservations.Count == 2, $"Reservations: {Describe(map)}.");
      var branch = FloorCells(map, reservations[1]);
      Assert.True(branch.SetEquals([At(3, 2), At(3, 3), At(3, 4)]) && KeyOf(map, reservations[1]) == "test.reserve.path.len3.z2",
        $"Branch: {Describe(map)}.");
    }

    [Fact]
    public void TargetAlreadyOnThePath_AddsNoRun()
    {
      // Arrange: The room.
      var editor = CreateEditor();
      var map = editor.Map;

      // Act: Join both ends of row 2, then a target in the middle of that row.
      var result = Join(editor, At(0, 2), At(SizeX - 1, 2), At(3, 2));

      // Assert: The middle target is already on the path: it is joined, with no one-cell run of its own.
      var reservation = Assert.Single(Reservations(map));
      Assert.True(result.Unjoined.Count == 0 && result.ReservationIds.SequenceEqual([reservation.Id]), $"Reservations: {Describe(map)}.");
    }

    [Fact]
    public void SingleTarget_AddsNothing()
    {
      // Arrange: The room.
      var editor = CreateEditor();
      var map = editor.Map;

      // Act: Join a single target.
      var result = Join(editor, At(2, 2));

      // Assert: Nothing to join it to: no reservation, no type, nothing unjoined.
      Assert.True(result.ReservationIds.Count == 0 && result.Unjoined.Count == 0 && map.Entities.Count == 0,
        $"{result.ReservationIds.Count} ids, {result.Unjoined.Count} unjoined, {map.Entities.Count} entities.");
      Assert.True(map.EntityTypes.All(type => !map.Strings[type.Key].Contains(PathKeeper.KeyPrefix)), "A path type was added.");
    }
  }

  #endregion

  #region Routing

  /// <summary>Which route is taken.</summary>
  public sealed class RoutingTests
  {
    [Fact]
    public void Route_GoesAroundFurniture_AndStaysShortest()
    {
      // Arrange: A crate in the middle of row 2.
      var editor = CreateEditor();
      var map = editor.Map;
      editor.AddEntity(OnFloor(Crate, At(3, 2)));

      // Act: Join both ends of the row.
      var result = Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: Joined; the path avoids the crate's cell and takes the shortest detour (7 cells + 2 to step aside).
      var cells = PathCells(map);
      Assert.True(result.Unjoined.Count == 0, $"Unjoined {string.Join(", ", result.Unjoined)}.");
      Assert.True(!cells.Contains(At(3, 2)) && cells.Count == SizeX + 2, $"Cells: {Describe(map)}.");
    }

    [Fact]
    public void Route_PrefersFewerTurns()
    {
      // Arrange: Targets in opposite corners of a 4 × 4 square, joinable by many shortest staircases.
      var editor = CreateEditor();
      var map = editor.Map;

      // Act: Join them.
      Join(editor, At(0, 0), At(3, 3));

      // Assert: One turn: two runs of 4 cells.
      var reservations = Reservations(map);
      Assert.True(reservations.Count == 2 && PathCells(map).Count == 7 && reservations.All(entity => KeyOf(map, entity) == "test.reserve.path.len4.z2"),
        $"Reservations: {Describe(map)}.");
    }

    [Fact]
    public void Route_PrefersFewerTurns_OverTheTieBreak()
    {
      // Arrange: A wall on the west side of the root on the north wall, so a shortest route enters it from the south. By
      // the heading tie-break alone (+X before +Y) the route would turn east early and north again late (two turns).
      var editor = CreateEditor();
      var map = editor.Map;
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, 3, SizeY - 1, 0, 1, SizeZ), new LilFace(Brick, 0, 0, 0));

      // Act: Join the root, then a target in the south-west corner.
      Join(editor, At(3, SizeY - 1), At(0, 0));

      // Assert: One turn: east along the south wall, then north (8 cells in two runs).
      var reservations = Reservations(map);
      Assert.True(reservations.Count == 2 && PathCells(map).Count == 8, $"Reservations: {Describe(map)}.");
    }

    /// <summary>
    /// A 0.9 × 1 m box standing in cell (3, 0) against the south wall, after the wall over that column is made
    /// <paramref name="thickness"/> thick: the fit pushes it half that thickness north, into row 1.
    /// </summary>
    internal static void BoxAgainstTheSouthWall(LevelMapEditor editor, float thickness)
    {
      var wall = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "brick.thick", Kind = EnBoundaryKind.Wall, Thickness = thickness,
        Flags = EnBoundaryFlags.BlocksMovement | EnBoundaryFlags.BlocksSight | EnBoundaryFlags.Mountable,
      });
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, 0, 3, 0, 1, SizeZ), new LilFace(wall, 0, 0, 0));
      var deep = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "path.box.deep", BoxMin = new System.Numerics.Vector3(-0.45f, -0.5f, 0f), BoxMax = new System.Numerics.Vector3(0.45f, 0.5f, 0.9f),
        Occupancy = EnOccupancy.Body,
      });
      editor.AddEntity(OnFloor(deep, At(3, 0)));
    }

    [Fact]
    public void Route_GoesAroundASpill_AndTheMapValidatesClean()
    {
      // Arrange: A 0.6 m wall pushes the box 0.3 m into cell (3, 1), past a path's 0.15 m inset.
      var editor = CreateEditor();
      var map = editor.Map;
      BoxAgainstTheSouthWall(editor, 0.6f);

      // Act: Join both ends of row 1.
      var result = Join(editor, At(0, 1), At(SizeX - 1, 1));

      // Assert: Joined around the spilled cell by the shortest detour.
      var cells = PathCells(map);
      Assert.True(result.Unjoined.Count == 0, $"Unjoined {string.Join(", ", result.Unjoined)}.");
      Assert.True(!cells.Contains(At(3, 1)) && cells.Count == SizeX + 2, $"Cells: {Describe(map)}.");

      // Assert: The validator finds nothing.
      var issues = new MapValidator(map, CnfValidMapOpt.Default with { Enabled = true }).Validate().Issues;
      Assert.True(issues.Count == 0, string.Join("; ", issues.Select(issue => $"{issue.Code}: {issue.Message}")));
    }

    [Fact]
    public void Route_ThroughASpillWithinTheInset_StaysStraight()
    {
      // Arrange: A 0.2 m wall pushes the box only 0.1 m into cell (3, 1), within a path's 0.15 m inset.
      var editor = CreateEditor();
      var map = editor.Map;
      BoxAgainstTheSouthWall(editor, 0.2f);

      // Act: Join both ends of row 1.
      var result = Join(editor, At(0, 1), At(SizeX - 1, 1));

      // Assert: One straight run along row 1.
      var reservation = Assert.Single(Reservations(map));
      Assert.True(result.Unjoined.Count == 0 && FloorCells(map, reservation).SetEquals(Enumerable.Range(0, SizeX).Select(x => At(x, 1))),
        $"Cells: {Describe(map)}.");
    }

    [Theory]
    [InlineData(EnMount.XMinus)]
    [InlineData(EnMount.XPlus)]
    [InlineData(EnMount.YMinus)]
    [InlineData(EnMount.YPlus)]
    public void Route_PastASpillWithinTheInset_StaysStraight_OnEverySide(EnMount wallSide)
    {
      // Arrange: A 1 m deep box against the middle of a wall, drawn 0.1 m into the next cell, away from the wall.
      var editor = CreateEditor();
      var map = editor.Map;
      var isAcrossX = wallSide is EnMount.XMinus or EnMount.XPlus;
      var box = editor.AddEntityType(new LilEntityTypeSpec
      {
        Key = "path.box.deep", BoxMin = isAcrossX ? new Vector3(-0.5f, -0.45f, 0f) : new Vector3(-0.45f, -0.5f, 0f),
        BoxMax = isAcrossX ? new Vector3(0.5f, 0.45f, 0.9f) : new Vector3(0.45f, 0.5f, 0.9f), Occupancy = EnOccupancy.Body,
      });
      var (cell, from, to) = wallSide switch
      {
        EnMount.XMinus => (At(0, 2), At(1, 0), At(1, SizeY - 1)),
        EnMount.XPlus => (At(SizeX - 1, 2), At(SizeX - 2, 0), At(SizeX - 2, SizeY - 1)),
        EnMount.YMinus => (At(3, 0), At(0, 1), At(SizeX - 1, 1)),
        _ => (At(3, SizeY - 1), At(0, SizeY - 2), At(SizeX - 1, SizeY - 2)),
      };
      editor.AddEntity(OnFloor(box, cell));

      // Act: Join both ends of the line of cells beside the box.
      var result = Join(editor, from, to);

      // Assert: One straight run past it.
      var reservation = Assert.Single(Reservations(map));
      Assert.True(result.Unjoined.Count == 0 && FloorCells(map, reservation).Count == (isAcrossX ? SizeY : SizeX), $"{wallSide}: {Describe(map)}.");
    }

    [Fact]
    public void Route_AmongRandomSolidCells_IsTheShortest_WithTheFewestTurns()
    {
      var joined = 0;
      for (var seed = 1; seed <= 300; seed++)
      {
        // Arrange: The room with about a third of its floor cells solid, but not the two targets in opposite corners.
        var editor = CreateEditor();
        var map = editor.Map;
        var random = new SeededRandom(seed);
        var (root, target) = (At(0, 0), At(SizeX - 1, SizeY - 1));
        var free = new HashSet<LilPoint> { root, target };
        for (var y = 0; y < SizeY; y++)
        {
          for (var x = 0; x < SizeX; x++)
          {
            if (free.Contains(At(x, y))) continue;
            if (random.NextBool(0.33f)) editor.SetCell(Space, At(x, y), LilCell.Solid());
            else free.Add(At(x, y));
          }
        }

        // Act: Join the targets.
        var result = Join(editor, root, target);

        // Assert: As many cells and runs as the best route has, or no route at all.
        var best = BestRoute(free, root, target);
        Assert.True(result.Unjoined.Count == (best is null ? 1 : 0), $"Seed {seed}: unjoined {string.Join(", ", result.Unjoined)}, best {best}.");
        if (best is not var (cells, turns)) continue;
        joined++;
        Assert.True(PathCells(map).Count == cells && Reservations(map).Count == turns + 1,
          $"Seed {seed}: best has {cells} cells and {turns} turns, but reserved are {Describe(map)}.");
      }

      // Assert: The rooms were not all blocked.
      Assert.True(joined > 50, $"Only {joined} rooms had a route.");
    }

    /// <summary>
    /// Cells and turns of the best route (fewest cells, then fewest turns) between two free cells, found by relaxing every
    /// step until nothing improves; null when there is none.
    /// </summary>
    private static (int Cells, int Turns)? BestRoute(HashSet<LilPoint> free, LilPoint from, LilPoint to)
    {
      var steps = new[] { (X: 1, Y: 0), (X: 0, Y: 1), (X: -1, Y: 0), (X: 0, Y: -1) };
      var best = new Dictionary<(LilPoint Cell, int Heading), (int Cells, int Turns)>();
      for (var heading = 0; heading < steps.Length; heading++) best[(from, heading)] = (1, 0);
      for (var isChanged = true; isChanged;)
      {
        isChanged = false;
        foreach (var ((cell, last), cost) in best.ToList())
        {
          for (var heading = 0; heading < steps.Length; heading++)
          {
            var next = At(cell.X + steps[heading].X, cell.Y + steps[heading].Y);
            var nextCost = (Cells: cost.Cells + 1, Turns: cost.Turns + (heading == last ? 0 : 1));
            if (!free.Contains(next) || (best.TryGetValue((next, heading), out var known) && known.CompareTo(nextCost) <= 0)) continue;
            best[(next, heading)] = nextCost;
            isChanged = true;
          }
        }
      }
      var ends = best.Where(entry => entry.Key.Cell == to).Select(entry => entry.Value).ToList();
      return ends.Count == 0 ? null : ends.Min();
    }

    [Fact]
    public void Route_DoesNotCrossAHoleInTheFloor()
    {
      // Arrange: A hole in the floor under the middle of row 2.
      var editor = CreateEditor();
      var map = editor.Map;
      editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = new LilFaceRect(EnDimension.Z, 0, 3, 2, 1, 1), Kind = EnOpeningKind.Hole });

      // Act: Join both ends of the row.
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: The path steps around the hole.
      var cells = PathCells(map);
      Assert.True(!cells.Contains(At(3, 2)) && cells.Count == SizeX + 2, $"Cells: {Describe(map)}.");
    }
  }

  #endregion

  #region What paths keep out

  /// <summary>The reservations on the map, for later placements.</summary>
  public sealed class KeepOutTests
  {
    [Fact]
    public void AfterJoin_ARugOnThePathIsAllowed_AChairIsRefused()
    {
      // Arrange: A path along row 2.
      var editor = CreateEditor();
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Act: Ask about a rug and a chair on the path.
      var rugIssues = editor.FindEntityConflicts(OnFloor(Rug, At(3, 2)));
      var chairIssues = editor.FindEntityConflicts(OnFloor(Chair, At(3, 2)));

      // Assert: The rug claims only the floor surface, so it fits; the chair claims the volume the path holds.
      Assert.True(rugIssues.Count == 0, $"Rug: {string.Join("; ", rugIssues.Select(issue => issue.Message))}.");
      Assert.True(chairIssues.Count > 0 && chairIssues.All(issue => issue.Code == EnIssueCode.MapEntityOverlap),
        $"Chair: {string.Join("; ", chairIssues.Select(issue => $"{issue.Code} {issue.Message}"))}.");
    }

    [Fact]
    public void AfterJoin_ARugCarriedOverFromBefore_StillAllowsThePath()
    {
      // Arrange: A rug in the middle of row 2.
      var editor = CreateEditor();
      var map = editor.Map;
      editor.AddEntity(OnFloor(Rug, At(3, 2)));

      // Act: Join both ends of the row.
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: The rug holds no volume, so the path runs straight over it.
      Assert.True(PathCells(map).Count == SizeX && PathCells(map).Contains(At(3, 2)), $"Cells: {Describe(map)}.");
    }

    [Fact]
    public void Map_ValidatesClean()
    {
      // Arrange/Act: Paths joining the west, east and north walls and the south-west corner.
      var editor = CreateEditor();
      Join(editor, At(0, 2), At(SizeX - 1, 2), At(3, SizeY - 1), At(0, 0));

      // Assert: No issues.
      var result = LevelMapValidation.Validate(new LilWorld { Map = editor.Map }, CnfValidMapOpt.DefEnabled);
      IssueAssert.Clean(result);
    }
  }

  #endregion

  #region More paths later

  /// <summary>Paths added to those an area already has.</summary>
  public sealed class MorePathsLater
  {
    [Fact]
    public void WithTheOption_ATargetJoinsTheExistingPath()
    {
      // Arrange: A path from west to east.
      var editor = CreateEditor();
      Join(editor, At(0, 2), At(SizeX - 1, 2));
      var before = Reservations(editor.Map).Count;

      // Act: Join a cell at the north wall, and one on the path, in calls of their own.
      var added = PathKeeper.Join(editor, Room, [At(3, SizeY - 1)], Prefix, extendsExisting: true);
      var onPath = PathKeeper.Join(editor, Room, [At(5, 2)], Prefix, extendsExisting: true);

      // Assert: One short run down to the path; nothing for the cell on it.
      Assert.Empty(added.Unjoined);
      Assert.True(Reservations(editor.Map).Count == before + 1, Describe(editor.Map));
      Assert.True(PathCells(editor.Map).SetEquals(Enumerable.Range(0, SizeX).Select(x => At(x, 2)).Concat([At(3, 3), At(3, 4)])), Describe(editor.Map));
      Assert.Empty(onPath.ReservationIds);
    }

    [Fact]
    public void WithoutTheOption_OrWithAnotherPrefix_ExistingPathsDoNotCount()
    {
      // Arrange: A path from west to east.
      var editor = CreateEditor();
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Act: A single target, as a network of its own and as one of another builder.
      var alone = PathKeeper.Join(editor, Room, [At(3, SizeY - 1)], Prefix);
      var foreign = PathKeeper.Join(editor, Room, [At(3, SizeY - 1)], "other.", extendsExisting: true);

      // Assert: It is the root, so nothing is added.
      Assert.Empty(alone.ReservationIds);
      Assert.Empty(foreign.ReservationIds);
    }

    [Fact]
    public void PathsOfAnotherArea_DoNotCount()
    {
      // Arrange: The east half of the room becomes an area of its own after a path was laid there.
      var editor = CreateEditor();
      Join(editor, At(5, 0), At(5, SizeY - 1));
      var other = editor.AddArea(new LilAreaSpec { SpaceId = Space });
      editor.FillOwners(Space, new LilBox(At(4, 0), new LilPoint(3, SizeY, SizeZ)), other);

      // Act: Join a cell of the west half.
      var result = PathKeeper.Join(editor, Room, [At(1, 1)], Prefix, extendsExisting: true);

      // Assert: It has no path to join.
      Assert.Empty(result.ReservationIds);
      Assert.Empty(result.Unjoined);
    }

    [Fact]
    public void AvoidedCells_AreNeverEntered()
    {
      // Arrange: The straight way is to stay free at one cell.
      var editor = CreateEditor();

      // Act: Join west and east, then a cell that is itself to be avoided.
      PathKeeper.Join(editor, Room, [At(0, 2), At(SizeX - 1, 2)], Prefix, avoided: [At(3, 2)]);
      var refused = PathKeeper.Join(editor, Room, [At(0, 2), At(3, 2)], Prefix, avoided: [At(3, 2)]);

      // Assert: The path goes around it.
      Assert.True(PathCells(editor.Map).Count == SizeX + 2 && !PathCells(editor.Map).Contains(At(3, 2)), Describe(editor.Map));
      Assert.Equal([At(3, 2)], refused.Unjoined);
    }
  }

  #endregion

  #region Failures

  /// <summary>Targets that can't be joined.</summary>
  public sealed class FailureTests
  {
    [Fact]
    public void WalledOffTarget_IsUnjoined_AndAddsNothing()
    {
      // Arrange: Walls on the west and south sides of the north-east corner cell close it off.
      var editor = CreateEditor();
      var map = editor.Map;
      var corner = At(SizeX - 1, SizeY - 1);
      editor.FillFaces(Space, new LilFaceRect(EnDimension.X, SizeX - 1, SizeY - 1, 0, 1, SizeZ), new LilFace(Brick, 0, 0, 0));
      editor.FillFaces(Space, new LilFaceRect(EnDimension.Y, SizeY - 1, SizeX - 1, 0, 1, SizeZ), new LilFace(Brick, 0, 0, 0));

      // Act: Join a target in the open room and the closed corner.
      var result = Join(editor, At(0, 0), corner);

      // Assert: The corner is unjoined and no reservation was added.
      Assert.True(result.Unjoined.SequenceEqual([corner]) && result.ReservationIds.Count == 0 && map.Entities.Count == 0,
        $"Unjoined {string.Join(", ", result.Unjoined)}, {result.ReservationIds.Count} ids.");
    }

    [Fact]
    public void SpilledIntoTarget_IsUnjoined()
    {
      // Arrange: A 0.6 m wall pushes the box 0.3 m into cell (3, 1).
      var editor = CreateEditor();
      RoutingTests.BoxAgainstTheSouthWall(editor, 0.6f);

      // Act: Join a root, then the spilled cell.
      var result = Join(editor, At(0, 1), At(3, 1));

      // Assert: The spilled cell is unjoined.
      Assert.True(result.Unjoined.SequenceEqual([At(3, 1)]), $"Unjoined {string.Join(", ", result.Unjoined)}.");
    }

    [Fact]
    public void TargetOverAHole_IsUnjoined()
    {
      // Arrange: A hole in the floor under one cell.
      var editor = CreateEditor();
      editor.AddOpening(new LilOpeningSpec { SpaceId = Space, Rect = new LilFaceRect(EnDimension.Z, 0, 3, 2, 1, 1), Kind = EnOpeningKind.Hole });

      // Act: Join the cell over the hole to another.
      var result = Join(editor, At(0, 2), At(3, 2));

      // Assert: It has no floor, so it is unjoined.
      Assert.True(result.Unjoined.SequenceEqual([At(3, 2)]) && result.ReservationIds.Count == 0, $"Unjoined {string.Join(", ", result.Unjoined)}.");
    }

    [Fact]
    public void SolidTarget_IsUnjoined()
    {
      // Arrange: A solid cell.
      var editor = CreateEditor();
      editor.SetCell(Space, At(3, 2), LilCell.Solid());

      // Act: Join it to another cell.
      var result = Join(editor, At(0, 2), At(3, 2));

      // Assert: It is not walkable, so it is unjoined.
      Assert.True(result.Unjoined.SequenceEqual([At(3, 2)]) && result.ReservationIds.Count == 0, $"Unjoined {string.Join(", ", result.Unjoined)}.");
    }

    [Fact]
    public void TargetInMidAir_IsUnjoined_AndTheNextWalkableTargetIsTheRoot()
    {
      // Arrange: The room.
      var editor = CreateEditor();
      var midAir = new LilPoint(0, 2, 1);

      // Act: Join a cell above the floor, then two floor cells.
      var result = Join(editor, midAir, At(0, 2), At(SizeX - 1, 2));

      // Assert: The mid-air cell is unjoined; the floor cells are joined to each other.
      Assert.True(result.Unjoined.SequenceEqual([midAir]) && PathCells(editor.Map).Count == SizeX,
        $"Unjoined {string.Join(", ", result.Unjoined)}; {Describe(editor.Map)}.");
    }

    [Fact]
    public void HeldTarget_IsUnjoined()
    {
      // Arrange: A crate on a cell.
      var editor = CreateEditor();
      editor.AddEntity(OnFloor(Crate, At(3, 2)));

      // Act: Join that cell to another.
      var result = Join(editor, At(0, 2), At(3, 2));

      // Assert: Its volume is held, so it is unjoined.
      Assert.True(result.Unjoined.SequenceEqual([At(3, 2)]), $"Unjoined {string.Join(", ", result.Unjoined)}.");
    }
  }

  #endregion

  #region Heights

  /// <summary>Column heights.</summary>
  public sealed class HeightTests
  {
    [Fact]
    public void LowStorey_GivesRunsOneCellHigh()
    {
      // Arrange: A ceiling one cell above the whole floor.
      var editor = CreateEditor();
      var map = editor.Map;
      Ceiling(editor, 1, 0, 0, SizeX, SizeY);

      // Act: Join both ends of row 2.
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: One run, one cell high.
      var reservation = Assert.Single(Reservations(map));
      var type = map.EntityTypes[reservation.Type];
      Assert.True(KeyOf(map, reservation) == "test.reserve.path.len7.z1" && MathF.Abs(type.BoxMax.Z - (1 - PathKeeper.Inset)) <= Tolerance,
        $"{KeyOf(map, reservation)}, box top {type.BoxMax.Z}.");
    }

    [Fact]
    public void Run_BreaksWhereTheCeilingDrops()
    {
      // Arrange: A ceiling one cell up over the east three columns.
      var editor = CreateEditor();
      var map = editor.Map;
      Ceiling(editor, 1, 4, 0, 3, SizeY);

      // Act: Join both ends of row 2.
      Join(editor, At(0, 2), At(SizeX - 1, 2));

      // Assert: Two runs: 3 low cells and 4 high cells, not sharing a cell.
      var keys = Reservations(map).Select(entity => KeyOf(map, entity)).Order(StringComparer.Ordinal).ToList();
      Assert.True(keys.SequenceEqual(["test.reserve.path.len3.z1", "test.reserve.path.len4.z2"]) && PathCells(map).Count == SizeX,
        $"Reservations: {Describe(map)}.");
    }

    [Fact]
    public void Run_BreaksOnce_WhereTheCeilingDropsAtACorner()
    {
      // Arrange: A ceiling one cell up from column 3 on, and a crate that leaves one route with a single turn, in cell (3, 0).
      var editor = CreateEditor();
      var map = editor.Map;
      Ceiling(editor, 1, 3, 0, 4, SizeY);
      editor.AddEntity(OnFloor(Crate, At(0, 1)));

      // Act: Join a corner with a cell under the low ceiling.
      Join(editor, At(3, 3), At(0, 0));

      // Assert: Three high cells, then four low ones from the corner on; the corner gets no run of its own.
      var keys = Reservations(map).Select(entity => KeyOf(map, entity)).Order(StringComparer.Ordinal).ToList();
      Assert.True(keys.SequenceEqual(["test.reserve.path.len3.z2", "test.reserve.path.len4.z1"]), $"Reservations: {Describe(map)}.");
    }
  }

  #endregion

  #region Determinism and input

  /// <summary>Same input, same output; bad input.</summary>
  public sealed class ContractTests
  {
    [Fact]
    public void Join_WithSameInput_ProducesIdenticalMaps()
    {
      // Arrange: Two fresh rooms with a crate.
      var first = CreateEditor();
      var second = CreateEditor();
      first.AddEntity(OnFloor(Crate, At(3, 2)));
      second.AddEntity(OnFloor(Crate, At(3, 2)));
      LilPoint[] targets = [At(0, 2), At(SizeX - 1, 2), At(3, SizeY - 1), At(0, 0)];

      // Act: Join the same targets.
      var firstResult = Join(first, targets);
      var secondResult = Join(second, targets);

      // Assert: Same results and maps.
      DeepAssert.Equal(firstResult, secondResult);
      DeepAssert.Equal(first.Map, second.Map);
    }

    [Fact]
    public void Join_WhenCanceled_ThrowsOperationCanceledException()
    {
      // Arrange: A canceled token.
      var editor = CreateEditor();
      using var source = new CancellationTokenSource();
      source.Cancel();

      // Act/Assert: Join throws.
      Assert.Throws<OperationCanceledException>(() => PathKeeper.Join(editor, Room, [At(0, 2), At(SizeX - 1, 2)], Prefix, cancellationToken: source.Token));
    }

    [Fact]
    public void Join_WithUnknownArea_ThrowsArgumentException()
    {
      // Arrange: The room.
      var editor = CreateEditor();

      // Act/Assert: An area id past the end throws, naming the parameter.
      var exception = Assert.Throws<ArgumentException>(() => PathKeeper.Join(editor, Room + 1, [At(0, 2)], Prefix));
      Assert.True(exception.ParamName == "areaId", $"Parameter {exception.ParamName}.");
    }

    [Fact]
    public void Join_WithNullTargets_ThrowsArgumentNullException()
    {
      // Arrange: The room.
      var editor = CreateEditor();

      // Act/Assert: Null targets throw.
      Assert.Throws<ArgumentNullException>(() => PathKeeper.Join(editor, Room, null!, Prefix));
    }
  }

  #endregion

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => System.Numerics.Vector3.Distance(a, b) <= Tolerance;
}
