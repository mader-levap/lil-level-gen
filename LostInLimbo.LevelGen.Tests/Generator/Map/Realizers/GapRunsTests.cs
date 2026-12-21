using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.HousePlan;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="GapRuns"/>: which rims and wall ends border a gap, and the wall it stands in for.</summary>
public sealed class GapRunsTests
{
  /// <summary>A house, its missing faces, and the rim edges and wall ends expected to border a gap (all in the house's frame).</summary>
  private sealed record Case(IEnumerable<LilFaceRef> Whole, LilFaceRef[] Gaps, LilFaceRef[] Rims, params LilPoint[] Ends);

  /// <summary>Faces stacked over layers.</summary>
  private static LilFaceRef[] Over(int minZ, int sizeZ, params LilFaceRef[] faces) =>
    [.. from face in faces from z in Enumerable.Range(minZ, sizeZ) select new LilFaceRef(new LilPoint(face.Cell.X, face.Cell.Y, z), face.Axis)];

  /// <summary>The same faces on the floor's and the roof's plane of a house 2 high.</summary>
  private static LilFaceRef[] Both(params LilFaceRef[] faces) => [.. Over(-2, 1, faces), .. Over(0, 1, faces)];

  /// <summary>An L-shaped slab: 4×4 cells without those at x and y 2 and 3.</summary>
  private static readonly LilFaceRef[] LSlab = [.. SlabOn(0, 4, 4).Where(face => face.Cell.X < 2 || face.Cell.Y < 2)];

  /// <summary>The walls along the inner corner of <see cref="LSlab"/>.</summary>
  private static readonly LilFaceRef[] LWalls = [X(2, 2, -1), X(2, 3, -1), Y(2, 2, -1), Y(3, 2, -1)];

  /// <summary>The single wall blocks that carry the canopy.</summary>
  private static readonly LilFaceRef[] Posts = Over(-2, 2, X(3, 1, 0), Y(1, 3, 0));

  /// <summary>Two walls under a roof that meet at the corner (2, 2) of a 1×1 hole at (2, 2) in it, the one on x = 2 first.</summary>
  private static readonly LilFaceRef[] HoleCorner = [X(2, 0, -1), X(2, 1, -1), Y(0, 2, -1), Y(1, 2, -1)];

  /// <summary>Two walls that meet at the next corner, (3, 2), of the same hole.</summary>
  private static readonly LilFaceRef[] NextHoleCorner = [X(3, 0, -1), X(3, 1, -1), Y(3, 2, -1), Y(4, 2, -1)];

  /// <summary>A hole in the roof from (2, 2).</summary>
  private static LilFaceRef[] HoleOf(int sizeX, int sizeY) => [.. SlabOn(0, sizeX, sizeY).Select(face => Z(face.Cell.X + 2, face.Cell.Y + 2, 0))];

  /// <summary>The side of such a hole on x = 2, of a length.</summary>
  private static LilFaceRef[] HoleSideX(int length) => [.. Enumerable.Range(2, length).Select(y => X(2, y, 0))];

  /// <summary>The side of such a hole on y = 2, of a length.</summary>
  private static LilFaceRef[] HoleSideY(int length) => [.. Enumerable.Range(2, length).Select(x => Y(x, 2, 0))];

  /// <summary>Four wall blocks in line, the longest run that borders a gap.</summary>
  private static readonly LilFaceRef[] FourInLine = [X(3, 1, 0), X(3, 2, 0), X(3, 3, 0), X(3, 4, 0)];

  /// <summary>Cases by name.</summary>
  private static readonly Dictionary<string, Case> Cases = new()
  {
    ["block under the roof"] = new(House(), [X(3, 1, -1)], [X(3, 1, 0)]),
    ["passage"] = new(House(), Over(-2, 2, X(3, 1, 0)), Both(X(3, 1, 0))),
    ["passage at the corner"] = new(House(), Over(-2, 2, X(3, 2, 0)), Both(X(3, 2, 0)), new(3, 3, -2), new(3, 3, -1)),
    ["gate"] = new(House(sizeY: 4), Over(-2, 2, X(3, 1, 0), X(3, 2, 0)), Both(X(3, 1, 0), X(3, 2, 0))),
    ["gate with a partition"] = new(House(sizeY: 4).Concat(Over(-2, 2, Y(2, 2, 0))), Over(-2, 2, X(3, 1, 0), X(3, 2, 0)),
      Both(X(3, 1, 0), X(3, 2, 0)), new(3, 2, -2), new(3, 2, -1)),
    ["entrance under an upper storey"] = new(House().Concat(Walls(0, 1)), Over(-2, 2, X(3, 1, 0)), [X(3, 1, -2)]),
    ["whole side open"] = new(House(), Over(-2, 2, X(3, 0, 0), X(3, 1, 0), X(3, 2, 0)), []),
    ["open corner"] = new(House(), Over(-2, 2, X(3, 2, 0), Y(2, 3, 0)), Both(X(3, 2, 0), Y(2, 3, 0))),
    ["canopy on single blocks"] = new(Walls(-2, 2).Concat(SlabOn(0)), [.. Walls(-2, 2).Except(Posts)], [X(3, 2, 0), Y(2, 3, 0)]),
    ["passage, walls above and below"] = new(House().Concat(Walls(-3, 1)).Concat(Walls(0, 1)), Over(-2, 2, X(3, 1, 0)), []),
    ["slabs go on outside"] = new(House().Concat(Both([.. Enumerable.Range(0, 3).Select(y => Z(3, y, 0))])), Over(-2, 2, X(3, 1, 0)), []),
    ["no slabs"] = new(Walls(-2, 2), [X(3, 1, -1)], []),

    ["three blocks"] = new(House(sizeY: 5), Over(-2, 2, X(3, 1, 0), X(3, 2, 0), X(3, 3, 0)), Both(X(3, 1, 0), X(3, 2, 0), X(3, 3, 0))),
    ["four blocks, the limit"] = new(House(sizeY: 6), Over(-2, 2, FourInLine), Both(FourInLine)),
    ["four blocks under the roof, one high"] = new(House(sizeY: 6), Over(-1, 1, FourInLine), Over(0, 1, FourInLine)),
    ["five blocks, over the limit"] = new(House(sizeY: 7), Over(-2, 2, [.. FourInLine, X(3, 5, 0)]), []),
    ["four blocks with a partition"] = new(House(sizeY: 6).Concat(Over(-2, 2, Y(2, 3, 0))), Over(-2, 2, FourInLine), Both(FourInLine),
      new(3, 3, -2), new(3, 3, -1)),
    ["five blocks with a partition"] = new(House(sizeY: 7).Concat(Over(-2, 2, Y(2, 3, 0))), Over(-2, 2, [.. FourInLine, X(3, 5, 0)]), []),
    ["three blocks round a corner"] = new(House(), Over(-2, 2, X(3, 1, 0), X(3, 2, 0), Y(2, 3, 0)), Both(X(3, 1, 0), X(3, 2, 0), Y(2, 3, 0))),
    ["four blocks round a corner"] = new(House(sizeY: 4), Over(-2, 2, X(3, 1, 0), X(3, 2, 0), X(3, 3, 0), Y(2, 4, 0)),
      Both(X(3, 1, 0), X(3, 2, 0), X(3, 3, 0), Y(2, 4, 0))),
    ["five blocks round a corner"] = new(House(sizeY: 5), Over(-2, 2, [.. FourInLine, Y(2, 5, 0)]), []),
    ["four blocks round two corners"] = new(House(sizeY: 2), Over(-2, 2, Y(2, 0, 0), X(3, 0, 0), X(3, 1, 0), Y(2, 2, 0)),
      Both(Y(2, 0, 0), X(3, 0, 0), X(3, 1, 0), Y(2, 2, 0))),
    ["a whole short side and a block"] = new(House(sizeY: 2), Over(-2, 2, X(3, 0, 0), X(3, 1, 0), Y(2, 2, 0)), []),
    ["open end of a strip"] = new(House(sizeY: 1), Over(-2, 2, Y(2, 0, 0), X(3, 0, 0), Y(2, 1, 0)), Both(Y(2, 0, 0), X(3, 0, 0), Y(2, 1, 0))),
    ["inner corner"] = new(LSlab.Concat(LWalls), [X(2, 2, -1), Y(2, 2, -1)], [X(2, 2, 0), Y(2, 2, 0)]),
    ["inner corner, a wall leads to it"] = new(LSlab.Concat(LWalls).Append(X(2, 1, -1)), [X(2, 2, -1), Y(2, 2, -1)], [X(2, 2, 0), Y(2, 2, 0)]),
    ["inner corner, a wall leads to it, one side open"] = new(LSlab.Concat(LWalls).Append(X(2, 1, -1)).Append(Y(1, 4, -1)),
      [X(2, 2, -1), X(2, 3, -1), Y(2, 2, -1)], [X(2, 2, 0), X(2, 3, 0), Y(2, 2, 0)]),
    ["whole side open, a yard wall in line"] = new(House().Concat(Over(-2, 2, X(3, 3, 0), X(3, -1, 0))),
      Over(-2, 2, X(3, 0, 0), X(3, 1, 0), X(3, 2, 0)), []),
    ["balcony at the corner"] = new(House().Append(Z(3, 2, 0)), [], []),
    ["slabs touching at a corner"] = new([Z(0, 0, 0), Z(0, 1, 0), Z(1, 2, 0), Z(1, 3, 0), X(1, 0, -1), X(1, 1, -1), X(1, 2, -1), X(1, 3, -1)], [X(1, 1, -1)], []),
    ["roof hole by the outer wall"] = new(House(), [Z(2, 1, 0)], []),
    ["roof hole in the corner"] = new(House(), [Z(2, 2, 0)], []),
    ["roof hole, two walls meet at its corner"] = new(SlabOn(0, 4, 4).Concat(HoleCorner), [Z(2, 2, 0)], [X(2, 2, 0), Y(2, 2, 0)]),
    ["roof hole, one wall leads to its corner"] = new(SlabOn(0, 4, 4).Concat(HoleCorner[..2]), [Z(2, 2, 0)], []),
    ["roof hole, two walls on the roof meet at its corner"] = new(SlabOn(0, 4, 4).Concat(Over(0, 1, HoleCorner)), [Z(2, 2, 0)], [X(2, 2, 0), Y(2, 2, 0)]),
    ["roof hole, walls meet at two of its corners"] = new(SlabOn(0, 5, 4).Concat(HoleCorner).Concat(NextHoleCorner), [Z(2, 2, 0)],
      [X(2, 2, 0), Y(2, 2, 0), X(3, 2, 0)]),
    ["roof hole, walls meet at opposite corners"] = new(SlabOn(0, 5, 5).Concat(HoleCorner).Concat([X(3, 3, -1), X(3, 4, -1), Y(3, 3, -1), Y(4, 3, -1)]),
      [Z(2, 2, 0)], [X(2, 2, 0), Y(2, 2, 0), X(3, 2, 0), Y(2, 3, 0)]),
    ["roof hole by a wall, others cross it at both corners"] = new(SlabOn(0, 5, 4).Concat(HoleCorner).Concat(NextHoleCorner).Append(Y(2, 2, -1)),
      [Z(2, 2, 0)], []),
    ["roof hole 2 by 2, two walls meet at its corner"] = new(SlabOn(0, 5, 5).Concat(HoleCorner), HoleOf(2, 2), [.. HoleSideX(2), .. HoleSideY(2)]),
    ["roof hole 2 by 2, one wall leads to its corner"] = new(SlabOn(0, 5, 5).Concat(HoleCorner[..2]), HoleOf(2, 2), []),
    ["roof hole 2 by 2, walls meet at two of its corners"] = new(SlabOn(0, 6, 5).Concat(HoleCorner)
      .Concat([X(4, 0, -1), X(4, 1, -1), Y(4, 2, -1), Y(5, 2, -1)]), HoleOf(2, 2), [.. HoleSideX(2), .. HoleSideY(2), X(4, 2, 0), X(4, 3, 0)]),
    ["roof hole 4 by 4, the limit"] = new(SlabOn(0, 7, 7).Concat(HoleCorner), HoleOf(4, 4), [.. HoleSideX(4), .. HoleSideY(4)]),
    ["roof hole 2 by 5, its long side over the limit"] = new(SlabOn(0, 5, 8).Concat(HoleCorner), HoleOf(2, 5), HoleSideY(2)),
    ["roof hole 5 by 5, over the limit"] = new(SlabOn(0, 8, 8).Concat(HoleCorner), HoleOf(5, 5), []),
    ["inner corner of the roof's outline, two walls meet there"] = new(LSlab.Concat(HoleCorner), [], []),

    ["corner passage 3 high"] = new(House(height: 3), Over(-3, 3, X(3, 2, 0)), [X(3, 2, -3), X(3, 2, 0)], new(3, 3, -3), new(3, 3, -2), new(3, 3, -1)),
    ["corner passage 4 high"] = new(House(height: 4), Over(-4, 4, X(3, 2, 0)), [X(3, 2, -4), X(3, 2, 0)]),
    ["corner block under the roof"] = new(House(), [X(3, 2, -1)], [X(3, 2, 0)], new LilPoint(3, 3, -1)),
    ["corner block on the floor"] = new(House(), [X(3, 2, -2)], [X(3, 2, -2)], new LilPoint(3, 3, -2)),
    ["corner passage under an upper storey"] = new(House().Concat(Walls(0, 1)), Over(-2, 2, X(3, 2, 0)), [X(3, 2, -2)],
      new(3, 3, -2), new(3, 3, -1)),
    ["corner passage over a lower storey"] = new(House().Concat(Walls(-3, 1)), Over(-2, 2, X(3, 2, 0)), [X(3, 2, 0)],
      new(3, 3, -2), new(3, 3, -1)),
    ["corner passage, the floor goes on outside"] = new(House().Concat(SlabOn(-2, 4).Except(SlabOn(-2))), Over(-2, 2, X(3, 2, 0)), [X(3, 2, 0)],
      new(3, 3, -2), new(3, 3, -1)),
    ["corner passage, the roof goes on outside"] = new(House().Concat(SlabOn(0, 4).Except(SlabOn(0))), Over(-2, 2, X(3, 2, 0)), [X(3, 2, -2)],
      new(3, 3, -2), new(3, 3, -1)),
    ["gate with a partition under an upper storey"] = new(House(sizeY: 4).Concat(Walls(0, 1, sizeY: 4)).Concat(Over(-2, 2, Y(2, 2, 0))),
      Over(-2, 2, X(3, 1, 0), X(3, 2, 0)), [X(3, 1, -2), X(3, 2, -2)], new(3, 2, -2), new(3, 2, -1)),
    ["corner passage 4 high under an upper storey"] = new(House(height: 4).Concat(Walls(0, 1)), Over(-4, 4, X(3, 2, 0)), [X(3, 2, -4)]),
    ["corner passage, the wall stops in mid-air"] = new(Walls(-1, 1).Concat(SlabOn(0)), [X(3, 2, -1)], [X(3, 2, 0)]),
    ["corner passage, the wall stops above the floor"] = new(Walls(-2, 1).Concat(SlabOn(-2)), [X(3, 2, -2)], [X(3, 2, -2)]),
    ["corner passage, the rim below too long"] = new(House(), [X(3, 2, -1), .. Over(-2, 1, X(3, 0, 0), X(3, 1, 0), X(3, 2, 0))], [X(3, 2, 0)]),
    ["corner passage, a shelf of slab halfway up"] = new(House().Append(Z(2, 2, -1)), Over(-2, 2, X(3, 2, 0)), Both(X(3, 2, 0))),
    ["corner passage, walls above and below"] = new(House().Concat(Walls(-3, 1)).Concat(Walls(0, 1)), Over(-2, 2, X(3, 2, 0)), []),
    ["gate, a yard wall ends at it"] = new(House(sizeY: 4).Concat(Over(-2, 2, Y(3, 2, 0))), Over(-2, 2, X(3, 1, 0), X(3, 2, 0)),
      Both(X(3, 1, 0), X(3, 2, 0))),
    ["gate, a wall passes through it"] = new(House(sizeY: 4).Concat(Over(-2, 2, Y(2, 2, 0), Y(3, 2, 0))), Over(-2, 2, X(3, 1, 0), X(3, 2, 0)),
      Both(X(3, 1, 0), X(3, 2, 0))),
  };

  /// <summary>Every case name.</summary>
  public static TheoryData<string> Names() => [.. Cases.Keys];

  /// <summary>The stand-in at a placed horizontal edge, named like the wall that would stand on it.</summary>
  private static (bool Found, LilFace Wall, float Half) AskRim(HousePlan plan, LilFaceRef edge)
  {
    var faces = plan.Space.CreateAccessor();
    var axis = edge.Axis == EnDimension.X ? EnDimension.Y : EnDimension.X;
    var found = GapRuns.TryGetRimWall(plan.Map, ref faces, edge.Cell, axis, out var wall, out var half);
    return (found, wall, half);
  }

  /// <summary>The stand-in at a placed vertical edge.</summary>
  private static (bool Found, LilFace Wall, float Half) AskEnd(HousePlan plan, LilPoint start)
  {
    var faces = plan.Space.CreateAccessor();
    var found = GapRuns.TryGetEndWall(plan.Map, ref faces, start, out var wall, out var half);
    return (found, wall, half);
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void TryGet_House_FindsExactlyTheGapsRimsAndWallEnds_InEveryVariant(string name)
  {
    var house = Cases[name];
    for (var variant = 0; variant < 8; variant++)
    {
      // Arrange: The house in four rotations, its missing faces open or cut by holes.
      var plan = new HousePlan(house.Whole, house.Gaps, variant & 3, (variant & 4) != 0);
      var rims = house.Rims.Select(plan.At).ToHashSet();
      var ends = house.Ends.Select(plan.Vertex).ToHashSet();

      for (var z = -5; z <= 2; z++)
      for (var y = -8; y <= 8; y++)
      for (var x = -8; x <= 8; x++)
      {
        // Act/Assert: At every edge, the walls' own ones and the surroundings included.
        var at = new LilPoint(x, y, z);
        foreach (var axis in new[] { EnDimension.X, EnDimension.Y })
        {
          var edge = new LilFaceRef(at, axis);
          AssertAnswer(plan, rims.Contains(edge), AskRim(plan, edge), $"{name}, variant {variant}: rim {edge}");
        }
        AssertAnswer(plan, ends.Contains(at), AskEnd(plan, at), $"{name}, variant {variant}: wall end {at}");
      }
    }
  }

  /// <summary>Assert an answer: the plan's wall, or nothing.</summary>
  private static void AssertAnswer(HousePlan plan, bool expected, (bool Found, LilFace Wall, float Half) answer, string what)
  {
    Assert.True(expected == answer.Found, $"{what}: {(expected ? "not found" : "found")}.");
    Assert.True((expected ? (plan.WallType, Wall / 2) : ((ushort)0, 0f)) == (answer.Wall.BoundaryType, answer.Half), $"{what}: {answer}.");
  }

  [Fact]
  public void TryGetRimWall_WallsOfTwoThicknesses_GivesEachPartTheWallInLineWithIt()
  {
    for (var turns = 0; turns < 4; turns++)
    {
      // Arrange: An open corner 3 blocks long; the wall at one end, or at the other, is thin.
      foreach (var thin in new[] { X(3, 0, -1), Y(1, 3, -1) })
      {
        var plan = new HousePlan(House(), [X(3, 1, -1), X(3, 2, -1), Y(2, 3, -1)], turns);
        plan.Set(plan.At(thin), thin: true);

        // Act/Assert: Every block of the part in line with it takes the thin one, the other part the thick one.
        foreach (var edge in new[] { X(3, 1, 0), X(3, 2, 0), Y(2, 3, 0) })
        {
          var (found, _, half) = AskRim(plan, plan.At(edge));
          Assert.True((found, half) == (true, (edge.Axis == thin.Axis ? ThinWall : Wall) / 2), $"{turns} turns, thin {thin}, {edge}: {found}, {half}.");
        }
      }
    }
  }

  [Fact]
  public void TryGetRimWall_PartWithoutAWallInLine_GivesTheThinnestOfAll()
  {
    for (var turns = 0; turns < 4; turns++)
    {
      // Arrange: The open end of a strip: the part across it meets no wall in line; one of the two others is thin.
      var plan = new HousePlan(House(sizeY: 1), [Y(2, 0, -1), X(3, 0, -1), Y(2, 1, -1)], turns);
      plan.Set(plan.At(Y(1, 1, -1)), thin: true);

      // Act/Assert: The part in line with the thin wall takes it, the part across takes the thinnest of all, the third the thick wall.
      foreach (var (edge, thickness) in new[] { (Y(2, 0, 0), Wall), (X(3, 0, 0), ThinWall), (Y(2, 1, 0), ThinWall) })
        Assert.True(AskRim(plan, plan.At(edge)).Half == thickness / 2, $"{turns} turns, {edge}: {AskRim(plan, plan.At(edge))}.");
    }
  }

  [Fact]
  public void TryGetRimWall_ThinWallRoundTheCorner_DoesNotCount()
  {
    // Arrange: A passage at the corner; the wall it turns into there is thin, the one in line with it isn't.
    var plan = new HousePlan(House(), [X(3, 2, -1)]);
    plan.Set(Y(2, 3, -1), thin: true);

    // Act/Assert: As thick as the one in line.
    Assert.Equal(Wall / 2, AskRim(plan, X(3, 2, 0)).Half);
  }

  [Fact]
  public void TryGetRimWall_WallsOfEqualThickness_GivesTheLowestXThenY()
  {
    for (var turns = 0; turns < 4; turns++)
    {
      // Arrange: A gate 2 blocks wide; the walls at its two ends have finishes of their own.
      var plan = new HousePlan(House(sizeY: 4), [X(3, 1, -1), X(3, 2, -1)], turns);
      var ends = new[] { plan.At(X(3, 0, -1)), plan.At(X(3, 3, -1)) };
      foreach (var (end, index) in ends.Select((end, index) => (end, index)))
        plan.Editor.SetFace(1, end, new LilFace(plan.WallType, (ushort)(index + 1), (ushort)(index + 1), 0));
      var first = ends.OrderBy(end => end.Cell.X).ThenBy(end => end.Cell.Y).First();

      // Act/Assert: The same one from every block.
      foreach (var edge in new[] { X(3, 1, 0), X(3, 2, 0) })
        Assert.True(plan.Space.GetFace(first) == AskRim(plan, plan.At(edge)).Wall, $"{turns} turns, {edge}.");
    }
  }

  [Fact]
  public void TryGetRimWall_HoleWhereTwoWallsMeet_GivesEachSideTheWallInLineWithIt()
  {
    for (var turns = 0; turns < 4; turns++)
    {
      // Arrange: A hole in the roof where a thin wall on x = 2 and a thick one on y = 2 meet.
      var plan = new HousePlan(SlabOn(0, 4, 4).Concat(HoleCorner), [Z(2, 2, 0)], turns);
      foreach (var wall in HoleCorner[..2]) plan.Set(plan.At(wall), thin: true);

      // Act/Assert: Each side from the walls' corner goes on as thick as its own wall; the other two sides are left.
      Assert.True(AskRim(plan, plan.At(X(2, 2, 0))) is (true, _, ThinWall / 2), $"{turns} turns, beside the thin wall: {AskRim(plan, plan.At(X(2, 2, 0)))}.");
      Assert.True(AskRim(plan, plan.At(Y(2, 2, 0))) is (true, _, Wall / 2), $"{turns} turns, beside the thick wall: {AskRim(plan, plan.At(Y(2, 2, 0)))}.");
      foreach (var far in new[] { X(3, 2, 0), Y(2, 3, 0) }) Assert.False(AskRim(plan, plan.At(far)).Found, $"{turns} turns, {far} is filled.");
    }
  }

  [Fact]
  public void TryGetRimWall_WallPartsOfTwoThicknesses_CountsTheThickerPart()
  {
    // Arrange: A passage under the roof; at both ends a thin parapet stands on the wall, or the wall is thin under a thick one.
    foreach (var thinZ in new[] { -1, 0 })
    {
      var plan = new HousePlan(House().Concat([X(3, 0, 0), X(3, 2, 0)]), [X(3, 1, -1)]);
      foreach (var y in new[] { 0, 2 }) plan.Set(X(3, y, thinZ), thin: true);

      // Act/Assert: The rim beside the gap is as wide as the thicker part makes it.
      Assert.Equal(Wall / 2, AskRim(plan, X(3, 1, 0)).Half);
    }
  }

  [Theory]
  [InlineData(-2)]
  [InlineData(-1)]
  public void TryGetEndWall_RimsOfTwoWalls_GivesTheThinner(int thinZ)
  {
    // Arrange: A corner passage 2 high; the wall beside it is thin in one of its layers.
    var plan = new HousePlan(House(), [X(3, 2, -2), X(3, 2, -1)]);
    plan.Set(X(3, 1, thinZ), thin: true);

    // Act/Assert: The whole end takes the thin one.
    foreach (var z in new[] { -2, -1 })
      Assert.Equal((true, plan.ThinType, ThinWall / 2), (AskEnd(plan, new LilPoint(3, 3, z)).Found, AskEnd(plan, new LilPoint(3, 3, z)).Wall.BoundaryType, AskEnd(plan, new LilPoint(3, 3, z)).Half));
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public void TryGetEndWall_RimAtOneEndOnly_GivesItsWall(bool isRimBelow)
  {
    // Arrange: A corner passage whose only rim is below (an upper storey) or above (a lower one); the wall beside it is
    // thin, those of the other storey aren't.
    var plan = new HousePlan(House().Concat(Walls(isRimBelow ? 0 : -3, 1)), [X(3, 2, -2), X(3, 2, -1)]);
    foreach (var z in new[] { -2, -1 }) plan.Set(X(3, 1, z), thin: true);

    // Act/Assert: The whole end takes the rim's wall.
    foreach (var z in new[] { -2, -1 })
    {
      var (found, wall, half) = AskEnd(plan, new LilPoint(3, 3, z));
      Assert.True((found, wall.BoundaryType, half) == (true, plan.ThinType, ThinWall / 2), $"Layer {z}: {found}, {wall}, {half}.");
    }
  }

  /// <summary>Thicknesses of the panels crossing a followed plane, by their normal in the scene, metres.</summary>
  private const float CrossingX = 0.5f, CrossingY = 0.3f;

  /// <summary>
  /// A gap drawn at a slab of cells from (0, 0) on Z = 0: its missing blocks are the edges without a wall that the run
  /// follows; the number of its ends in line, and whether it turns.
  /// </summary>
  private sealed record Run(int SizeX, int SizeY, LilFaceRef[] Crossing, LilFaceRef[] Edges, int Ends, bool Turns = false);

  /// <summary>Walls under x = 8 over a range of y.</summary>
  private static IEnumerable<LilFaceRef> SideX(int from, int to) => Enumerable.Range(from, to - from).Select(y => X(8, y, 0));

  /// <summary>Walls under y = 8 over a range of x.</summary>
  private static IEnumerable<LilFaceRef> SideY(int from, int to) => Enumerable.Range(from, to - from).Select(x => Y(x, 8, 0));

  /// <summary>A gap round the corner (8, 8), of a length on each side.</summary>
  private static Run Corner(int onX, int onY) =>
    new(8, 8, [.. SideX(0, 8 - onX), .. SideY(0, 8 - onY)], [.. SideX(8 - onX, 8), .. SideY(8 - onY, 8)], 2, Turns: true);

  /// <summary>A gap round both ends of a strip 2 or 3 wide, 1 long on each side.</summary>
  private static Run StripEnd(int width) =>
    new(8, width, [.. Enumerable.Range(0, 7).SelectMany(x => new[] { Y(x, 0, 0), Y(x, width, 0) })], [Y(7, 0, 0), .. SideX(0, width), Y(7, width, 0)], 2, Turns: true);

  /// <summary>Gaps by name.</summary>
  private static readonly Dictionary<string, Run> Runs = new()
  {
    ["1 block"] = new(8, 8, [.. SideX(0, 3), .. SideX(4, 8)], [.. SideX(3, 4)], 2),
    ["3 blocks"] = new(8, 8, [.. SideX(0, 3), .. SideX(6, 8)], [.. SideX(3, 6)], 2),
    ["4 blocks"] = new(8, 8, [.. SideX(0, 2), .. SideX(6, 8)], [.. SideX(2, 6)], 2),
    ["5 blocks"] = new(8, 8, [.. SideX(0, 2), .. SideX(7, 8)], [.. SideX(2, 7)], 2),
    ["corner, 1 and 1"] = Corner(1, 1),
    ["corner, 2 and 2"] = Corner(2, 2),
    ["corner, 3 and 1"] = Corner(3, 1),
    ["corner, 4 and 1"] = Corner(4, 1),
    ["end of a strip 2 wide"] = StripEnd(2),
    ["end of a strip 3 wide"] = StripEnd(3),
    ["from a panel in line to one from the side"] = new(8, 8, [.. SideX(0, 6), .. SideY(0, 8)], [.. SideX(6, 8)], 1),
    ["between two panels from the side"] = new(8, 3, [.. Enumerable.Range(0, 8).SelectMany(x => new[] { Y(x, 0, 0), Y(x, 3, 0) })], [.. SideX(0, 3)], 0),
    ["from a panel in line to a free corner"] = new(8, 8, [.. SideX(0, 6)], [.. SideX(6, 8), .. SideY(0, 8)], 1, Turns: true),
  };

  /// <summary>Every gap's name.</summary>
  public static TheoryData<string> RunNames() => [.. Runs.Keys];

  [Theory]
  [MemberData(nameof(RunNames))]
  public void TryGetPanel_GapFollowedOnEveryPlane_AnswersAlike_FromEveryBlock(string name)
  {
    var run = Runs[name];
    for (var variant = 0; variant < 3 * TurnedMap.Orientations; variant++)
    {
      // Arrange: The gap in an orientation; its crossing panels on one side of the followed plane, the other, or both.
      var map = new TurnedMap(variant / 3);
      foreach (var face in SlabOn(0, run.SizeX, run.SizeY)) map.Set(face, Slab);
      foreach (var face in run.Crossing)
      foreach (var z in variant % 3 == 0 ? [-1] : variant % 3 == 1 ? [0] : new[] { -1, 0 })
        map.Set(new LilFaceRef(new LilPoint(face.Cell.X, face.Cell.Y, z), face.Axis), face.Axis == EnDimension.X ? CrossingX : CrossingY);
      var faces = map.Space.CreateAccessor();

      // Two ends in line, or one along a slab's side; at most 4 blocks and 3 layers.
      var isSlab = map.Axis(EnDimension.Z) == EnDimension.Z;
      var layers = run.Edges.Select(edge => (edge, axis: Along(edge)))
        .SelectMany(edge => new[] { map.Edge(edge.edge.Cell, edge.axis), map.Edge(edge.edge.Cell, edge.axis).Move(map.Axis(edge.axis), 1) }).Select(point => point.Z).ToList();
      var isGap = run.Ends >= (isSlab && !run.Turns ? 1 : 2) && run.Edges.Length <= 4 && layers.Max() - layers.Min() <= 3;

      for (var y = -1; y <= 9; y++)
      for (var x = -1; x <= 9; x++)
      foreach (var edge in new[] { X(x, y, 0), Y(x, y, 0) })
      {
        // Act: Ask at every edge of the plane.
        var found = GapRuns.TryGetPanel(map.Map, ref faces, map.Edge(edge.Cell, Along(edge)), map.Axis(Along(edge)), map.Axis(EnDimension.Z), EnCrossingSides.Both, out _, out var half);

        // Assert: The gap's edges only; each as thick as the panel in line, the thinnest one where none is.
        var expected = !isGap || !run.Edges.Contains(edge) ? 0 : run.Crossing.Any(panel => panel.Axis == edge.Axis) && edge.Axis == EnDimension.X ? CrossingX / 2 : CrossingY / 2;
        Assert.True((expected > 0, expected) == (found, half), $"{name}, variant {variant}, {edge}: {found}, {half}, expected {expected}.");
      }
    }
  }

  /// <summary>Direction of an edge named like a wall.</summary>
  private static EnDimension Along(LilFaceRef edge) => edge.Axis == EnDimension.X ? EnDimension.Y : EnDimension.X;

  [Theory]
  // Blocks missing above a wall 8 long from y = 2; walls standing on it before and after them; a wall that meets its far end.
  [InlineData(1, true, true, false, true)]
  [InlineData(4, true, true, false, true)]
  [InlineData(5, true, true, false, false)]
  [InlineData(6, true, false, true, false)]
  [InlineData(2, false, true, false, false)]
  public void TryGetWallBeside_BlocksMissingOnAWall_FindsItsParts(int missing, bool isBefore, bool isAfter, bool isMet, bool expected)
  {
    AssertWallBeside(missing, 2, isBefore, isAfter, isMet, expected);
  }

  [Theory]
  [InlineData(1)]
  [InlineData(4)]
  public void TryGetWallBeside_BlocksMissingOpenBeyond_FindsNone(int missing)
  {
    // Assert: Without a slab closing them beyond the walls standing on the wall, as beside a lower part's roof.
    AssertWallBeside(missing, 2, true, true, false, false, isClosed: false);
  }

  [Theory]
  [InlineData(3, true, true, true)]
  [InlineData(3, true, false, false)]
  [InlineData(3, false, true, false)]
  public void TryGetWallBeside_BlocksMissingUpToTheWallsEnd_NeedAWallThere(int missing, bool isBefore, bool isMet, bool expected)
  {
    AssertWallBeside(missing, 8 - missing, isBefore, false, isMet, expected);
  }

  /// <summary>
  /// Ask at every missing block on a wall on x = 3 from y = 0 to 8, above it and, upside down, below it; a slab beyond the
  /// walls that stand on it closes the missing blocks unless told otherwise.
  /// </summary>
  private static void AssertWallBeside(int missing, int first, bool isBefore, bool isAfter, bool isMet, bool expected, bool isClosed = true)
  {
    for (var turns = 0; turns < 4; turns++)
    foreach (var side in new[] { -1, 1 })
    {
      // Arrange: The wall, what stands on it (or hangs from it) beside the missing blocks, and a wall across its end there.
      var layer = side > 0 ? 0 : -1;
      var wall = Enumerable.Range(0, 8).Select(y => X(3, y, -1 - layer));
      var standing = Enumerable.Range(0, 8).Where(y => isBefore && y < first || isAfter && y >= first + missing).Select(y => X(3, y, layer));
      var closing = Enumerable.Range(0, 8).Where(_ => isClosed).Select(y => Z(2, y, side > 0 ? 1 : -1));
      var plan = new HousePlan(wall.Concat(standing).Concat(closing).Concat(isMet ? [Y(2, 8, layer)] : []), [], turns);
      var faces = plan.Space.CreateAccessor();

      // Act/Assert: The same from every block.
      for (var y = first; y < first + missing; y++)
      {
        var edge = plan.At(X(3, y, 0));
        var found = GapRuns.TryGetWallBeside(plan.Map, ref faces, edge.Cell, Along(edge), side, out var face);
        Assert.True((expected, expected ? plan.WallType : (ushort)0) == (found, face.BoundaryType), $"{turns} turns, side {side}, y {y}: {found}, {face}.");
      }
    }
  }

  [Theory]
  // Height of the house and of the gap under its roof, which the floor closes within reach or not.
  [InlineData(2, true)]
  [InlineData(3, true)]
  [InlineData(4, false)]
  public void TryGetPanel_OneSideOfASlab_NeedsTheMissingWallClosedBeyond_BothSidesDoNot(int height, bool isClosed)
  {
    // Arrange: A gap 2 long under the roof, from the floor up.
    var gap = from z in Enumerable.Range(-height, height) from y in new[] { 1, 2 } select X(3, y, z);
    var plan = new HousePlan(House(sizeY: 4, height: height), gap);
    var faces = plan.Space.CreateAccessor();

    // Act
    var below = GapRuns.TryGetPanel(plan.Map, ref faces, new LilPoint(3, 1, 0), EnDimension.Y, EnDimension.Z, EnCrossingSides.Minus, out _, out _);
    var either = GapRuns.TryGetPanel(plan.Map, ref faces, new LilPoint(3, 1, 0), EnDimension.Y, EnDimension.Z, EnCrossingSides.Both, out _, out _);

    // Assert: Below the roof a wall is missing only where the floor closes the gap; the stand-in doesn't ask.
    Assert.True(below == isClosed, $"Height {height}: below {below}.");
    Assert.True(either, $"Height {height}: no gap on either side.");
  }

  [Fact]
  public void Reaches_StayWithinANeighbouringChunk()
  {
    // Assert: A realizer looks for fillers one chunk around a change; a search plus the edge's own cell must fit.
    Assert.True(GapFaces.MaxLength + 1 < Math.Min(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY), $"Length {GapFaces.MaxLength}.");
    Assert.True(GapFaces.MaxHeight + 1 <= ChunkAddressing.ChunkSizeZ, $"Height {GapFaces.MaxHeight}.");
  }
}
