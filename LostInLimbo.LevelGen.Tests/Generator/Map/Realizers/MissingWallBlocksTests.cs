using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using static LostInLimbo.LevelGen.Tests.Generator.Map.Realizers.HousePlan;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="MissingWallBlocks"/>: which rims and wall ends border a gap, and the wall it stands in for.</summary>
public sealed class MissingWallBlocksTests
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
    var found = MissingWallBlocks.TryGetRimWall(plan.Map, ref faces, edge.Cell, axis, out var wall, out var half);
    return (found, wall, half);
  }

  /// <summary>The stand-in at a placed vertical edge.</summary>
  private static (bool Found, LilFace Wall, float Half) AskEnd(HousePlan plan, LilPoint start)
  {
    var faces = plan.Space.CreateAccessor();
    var found = MissingWallBlocks.TryGetEndWall(plan.Map, ref faces, start, out var wall, out var half);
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
  public void TryGetRimWall_WallsOfTwoThicknesses_GivesTheThinnestAtTheStraightEnds_FromEveryBlock()
  {
    for (var turns = 0; turns < 4; turns++)
    {
      // Arrange: An open corner 3 blocks long; the wall at one end, or at the other, is thin.
      foreach (var thin in new[] { X(3, 0, -1), Y(1, 3, -1) })
      {
        var plan = new HousePlan(House(), [X(3, 1, -1), X(3, 2, -1), Y(2, 3, -1)], turns);
        plan.Set(plan.At(thin), thin: true);

        // Act/Assert: Every block of the run takes the thin one.
        foreach (var edge in new[] { X(3, 1, 0), X(3, 2, 0), Y(2, 3, 0) })
        {
          var (found, wall, half) = AskRim(plan, plan.At(edge));
          Assert.True((found, wall.BoundaryType, half) == (true, plan.ThinType, ThinWall / 2), $"{turns} turns, thin {thin}, {edge}: {wall}, {half}.");
        }
      }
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
      // Arrange: An open corner; the walls at its two ends have finishes of their own.
      var plan = new HousePlan(House(), [X(3, 1, -1), X(3, 2, -1), Y(2, 3, -1)], turns);
      var ends = new[] { plan.At(X(3, 0, -1)), plan.At(Y(1, 3, -1)) };
      foreach (var (end, index) in ends.Select((end, index) => (end, index)))
        plan.Editor.SetFace(1, end, new LilFace(plan.WallType, (ushort)(index + 1), (ushort)(index + 1), 0));
      var first = ends.OrderBy(end => end.Cell.X).ThenBy(end => end.Cell.Y).First();

      // Act/Assert: The same one from every block.
      foreach (var edge in new[] { X(3, 1, 0), X(3, 2, 0), Y(2, 3, 0) })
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

  [Fact]
  public void Reaches_StayWithinANeighbouringChunk()
  {
    // Assert: A realizer looks for fillers one chunk around a change; a search plus the edge's own cell must fit.
    Assert.True(MissingWallBlocks.Reach + 1 < Math.Min(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY), $"Reach {MissingWallBlocks.Reach}.");
    Assert.True(MissingWallBlocks.EndReach + 1 <= ChunkAddressing.ChunkSizeZ, $"End reach {MissingWallBlocks.EndReach}.");
  }
}
