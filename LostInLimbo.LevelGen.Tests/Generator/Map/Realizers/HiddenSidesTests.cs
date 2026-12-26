using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="HiddenSides"/>, on boxes made by hand and at random.</summary>
public sealed class HiddenSidesTests
{
  /// <summary>A box to add.</summary>
  private sealed record Box(Vector3 Min, Vector3 Max, EnCoverRole Role = EnCoverRole.Opaque, ushort Finish = 0);

  /// <summary>A box between two corners.</summary>
  private static Box Of(float x0, float y0, float z0, float x1, float y1, float z1, EnCoverRole role = EnCoverRole.Opaque, ushort finish = 0) =>
    new(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), role, finish);

  /// <summary>A unit cube at the origin.</summary>
  private static readonly Box Cube = Of(0, 0, 0, 1, 1, 1);

  /// <summary>Hidden sides of every box, in order.</summary>
  private static EnPieceSides[] Hidden(params Box[] boxes)
  {
    var sides = new HiddenSides();
    foreach (var box in boxes) sides.Add(box.Min, box.Max, box.Role, LilPieceMaterials.All(box.Finish));
    return Enumerable.Range(0, boxes.Length).Select(sides.Of).ToArray();
  }

  /// <summary>Assert the hidden sides of every box, for the boxes as given and in reverse order.</summary>
  private static void AssertHidden(Box[] boxes, params EnPieceSides[] expected)
  {
    var actual = Hidden(boxes);
    Assert.True(expected.SequenceEqual(actual), $"Hidden [{string.Join("; ", actual)}], expected [{string.Join("; ", expected)}].");
    var reversed = Hidden([.. boxes.Reverse()]).Reverse().ToArray();
    Assert.True(expected.SequenceEqual(reversed), $"Added in reverse order: hidden [{string.Join("; ", reversed)}], expected [{string.Join("; ", expected)}].");
  }

  /// <summary>Sides covered by boxes beyond them.</summary>
  public sealed class CoveredTests
  {
    [Fact]
    public void LoneBox_HidesNothing() =>
      // Act/Assert: Every side shows.
      AssertHidden([Cube], EnPieceSides.None);

    [Theory]
    [InlineData(-1, 0, 0, EnPieceSides.MinX, EnPieceSides.MaxX)]
    [InlineData(1, 0, 0, EnPieceSides.MaxX, EnPieceSides.MinX)]
    [InlineData(0, -1, 0, EnPieceSides.MinY, EnPieceSides.MaxY)]
    [InlineData(0, 1, 0, EnPieceSides.MaxY, EnPieceSides.MinY)]
    [InlineData(0, 0, -1, EnPieceSides.MinZ, EnPieceSides.MaxZ)]
    [InlineData(0, 0, 1, EnPieceSides.MaxZ, EnPieceSides.MinZ)]
    public void TouchingCubes_HideTheSidesBetweenThem(int x, int y, int z, EnPieceSides ofCube, EnPieceSides ofOther) =>
      // Act/Assert: Each cube hides the side where the other one touches it.
      AssertHidden([Cube, Of(x, y, z, x + 1, y + 1, z + 1)], ofCube, ofOther);

    [Fact]
    public void BoxesTouchingAlongAnEdge_HideNothing() =>
      // Act/Assert: The cube's top and the other one's bottom lie side by side on the plane z = 1.
      AssertHidden([Cube, Of(1, 0, 1, 2, 1, 2)], EnPieceSides.None, EnPieceSides.None);

    [Fact]
    public void SideWithinAThickerBox_IsHidden_TheOthersIsNot() =>
      // Act/Assert: The second box starts inside the cube and is wider, so it buries the cube's +X side but none of its own.
      AssertHidden([Cube, Of(0.5f, -1, -1, 3, 2, 2)], EnPieceSides.MaxX, EnPieceSides.None);

    [Fact]
    public void BoxInsideAnother_IsHiddenCompletely() =>
      // Act/Assert: All sides of the cube lie inside the larger box.
      AssertHidden([Cube, Of(-1, -1, -1, 2, 2, 2)], EnPieceSides.All, EnPieceSides.None);

    [Fact]
    public void SideCoveredByFourBoxesTogether_IsHidden()
    {
      // Arrange: A 2 × 2 pattern of different sizes on the cube's +Z side; each reaches out beyond it.
      Box[] boxes =
      [
        Cube, Of(-1, -1, 1, 0.3f, 0.6f, 2), Of(0.3f, -1, 1, 2, 0.4f, 2), Of(-1, 0.6f, 1, 0.7f, 2, 2), Of(0.7f, 0.4f, 1, 2, 2, 2),
        Of(0.3f, 0.4f, 1, 0.7f, 0.6f, 2),
      ];

      // Act/Assert: Hidden with all five, open without the small one in the middle.
      Assert.True(Hidden(boxes)[0] == EnPieceSides.MaxZ, $"Hidden {Hidden(boxes)[0]}.");
      Assert.True(Hidden(boxes[..5])[0] == EnPieceSides.None, $"With a hole in the middle: hidden {Hidden(boxes[..5])[0]}.");
    }

    [Fact]
    public void SidePartlyCovered_IsNotHidden() =>
      // Act/Assert: The second box is lower than the cube, so the top 10 cm of the cube's +X side stay open.
      AssertHidden([Cube, Of(1, 0, 0, 2, 1, 0.9f)], EnPieceSides.None, EnPieceSides.MinX);

    [Fact]
    public void BoxesOverlappingEachOther_DontCountTwice() =>
      // Act/Assert: Two boxes cover the same 60 %, so their areas add up to more than the side.
      Assert.Equal(EnPieceSides.None, Hidden(Cube, Of(1, -1, -1, 2, 0.6f, 2), Of(1, -1, -1, 3, 0.6f, 3))[0]);

    [Fact]
    public void LongBoxAlongManySmallOnes_IsHiddenOnlyWhenNoneIsMissing()
    {
      // Arrange: A 40 m strip with 40 cubes on it.
      var cubes = Enumerable.Range(-20, 40).Select(x => Of(x, 0, 0.2f, x + 1, 1, 1)).ToArray();
      var strip = Of(-20, 0, 0, 20, 1, 0.2f);

      // Act/Assert: The strip's top is hidden, but not with any one cube missing.
      Assert.True(Hidden([strip, .. cubes])[0] == EnPieceSides.MaxZ, "All cubes: the top should be hidden.");
      foreach (var missing in new[] { 0, 17, 39 })
        Assert.True(Hidden([strip, .. cubes.Where((_, index) => index != missing)])[0] == EnPieceSides.None,
          $"Without cube {missing}: the top should be open.");
    }

    [Theory]
    [InlineData(0.0009f, true)]
    [InlineData(0.0011f, false)]
    public void GapsAndOverhangs_CountOnlyAboveTheTolerance(float gap, bool isHidden)
    {
      // Act/Assert: A gap in front of the side, one at its rim, and one between two covering boxes.
      var expected = isHidden ? EnPieceSides.MaxX : EnPieceSides.None;
      Assert.True(Hidden(Cube, Of(1 + gap, 0, 0, 2, 1, 1))[0] == expected, "Gap in front.");
      Assert.True(Hidden(Cube, Of(1, 0, 0, 2, 1 - gap, 1))[0] == expected, "Gap at the rim.");
      Assert.True(Hidden(Cube, Of(1, 0, 0, 2, 0.5f, 1), Of(1, 0.5f + gap, 0, 2, 1, 1))[0] == expected, "Gap between two.");
    }

    [Fact]
    public void ThinGapsAddingUp_AreNotIgnored() =>
      // Act/Assert: Edges at y 0.5, 0.5008, 0.5009 and 0.5016, each within the tolerance of the one before; above z = 0.5
      // the open strip is 1.6 mm wide.
      Assert.Equal(EnPieceSides.None, Hidden(Cube, Of(1, 0, 0, 2, 0.5f, 1), Of(1, 0.5008f, 0, 2, 0.5009f, 0.5f), Of(1, 0.5016f, 0, 2, 1, 1))[0]);

    [Fact]
    public void SideThinnerThanTheTolerance_IsHidden() =>
      // Act/Assert: A plate 0.5 mm thick shows only its two large sides.
      Assert.Equal(EnPieceSides.All & ~(EnPieceSides.MinZ | EnPieceSides.MaxZ), Hidden(Of(0, 0, 0, 1, 1, 0.0005f))[0]);

    [Theory]
    [InlineData(-37)]
    [InlineData(CoordinateLimits.MaxCoordinate - 3)]
    [InlineData(-CoordinateLimits.MaxCoordinate)]
    public void AwayFromTheOrigin_WorksTheSame(int at) =>
      // Act/Assert: Two touching boxes hide the sides between them, at negative and at the largest coordinates too.
      AssertHidden([Of(at, at, at, at + 1, at + 1, at + 1), Of(at + 1, at, at, at + 1.15f, at + 1, at + 1)], EnPieceSides.MaxX, EnPieceSides.MinX);
  }

  /// <summary>Overlapping sides on one plane.</summary>
  public sealed class SharedPlaneTests
  {
    [Fact]
    public void SmallSideInALargerOne_IsHidden() =>
      // Act/Assert: Both tops lie at z = 1; the small box lies inside the cube otherwise.
      AssertHidden([Cube, Of(0.2f, 0.2f, 0.5f, 0.4f, 0.4f, 1)], EnPieceSides.None, EnPieceSides.All);

    [Fact]
    public void SidesWithinTheTolerance_ShareAPlane() =>
      // Act/Assert: The small box's top lies 0.5 mm above the cube's and counts as on its plane.
      AssertHidden([Cube, Of(0.2f, 0.2f, 0.5f, 0.4f, 0.4f, 1.0005f)], EnPieceSides.None, EnPieceSides.All);

    [Fact]
    public void EqualBoxes_OneStays_ByFinishThenOrder()
    {
      // Act/Assert: The lower finish stays, whatever the order; with equal finishes the first one added.
      AssertHidden([Cube with { Finish = 2 }, Cube with { Finish = 1 }], EnPieceSides.All, EnPieceSides.None);
      Assert.True(Hidden(Cube, Cube).SequenceEqual([EnPieceSides.None, EnPieceSides.All]), "The first of two equal boxes stays.");
    }

    [Theory]
    [InlineData(1, 5, 5, 2, 1, 1)]
    [InlineData(3, 1, 5, 3, 2, 1)]
    [InlineData(3, 3, 1, 3, 3, 2)]
    public void EqualBoxes_OfSeveralFinishes_TheLowerByXThenYThenZStays(ushort lowX, ushort lowY, ushort lowZ, ushort highX, ushort highY, ushort highZ)
    {
      var (low, high) = (new LilPieceMaterials(lowX, lowY, lowZ), new LilPieceMaterials(highX, highY, highZ));
      foreach (var isLowFirst in new[] { true, false })
      {
        // Arrange: The same box twice, in both orders.
        var sides = new HiddenSides();
        foreach (var finishes in isLowFirst ? new[] { low, high } : [high, low]) sides.Add(Cube.Min, Cube.Max, Cube.Role, finishes);

        // Act: The hidden sides of the lower one and the other one.
        var (ofLow, ofHigh) = isLowFirst ? (sides.Of(0), sides.Of(1)) : (sides.Of(1), sides.Of(0));

        // Assert: The first finish that differs decides, not the order.
        Assert.True(ofLow == EnPieceSides.None && ofHigh == EnPieceSides.All, $"{low} added first {isLowFirst}: hidden {ofLow}; {high}: hidden {ofHigh}.");
      }
    }

    [Fact]
    public void EqualSidesOfDifferentBoxes_TheLowerCornerStays() =>
      // Act/Assert: The same top; the second box reaches deeper, so its minimum corner is lower.
      AssertHidden([Cube, Of(0, 0, -1, 1, 1, 1)], EnPieceSides.All, EnPieceSides.None);

    [Fact]
    public void PartlyOverlappingSides_BothStay() =>
      // Act/Assert: Each box hides only its end inside the other; the long sides share half their length and stay.
      AssertHidden([Of(0, 0, 0, 2, 1, 1), Of(1, 0, 0, 3, 1, 1)], EnPieceSides.MaxX, EnPieceSides.MinX);

    [Theory]
    [InlineData(nameof(EnCoverRole.Opaque))]
    [InlineData(nameof(EnCoverRole.Frame))]
    [InlineData(nameof(EnCoverRole.Mass))]
    public void SidesFacingEachOther_AreBothHidden(string role) =>
      // Act/Assert: The cube's top and the other one's bottom are equal and lie on the plane z = 1. They face opposite
      // ways, so neither owns the shared spots: each covers the other, whatever the cube's role.
      AssertHidden([Cube with { Role = Enum.Parse<EnCoverRole>(role) }, Of(0, 0, 1, 1, 1, 2)], EnPieceSides.MaxZ, EnPieceSides.MinZ);

    [Fact]
    public void SharedPlane_AndABoxBeyond_CoverTogether() =>
      // Act/Assert: The small box's top: half of it in the larger top, half under a third box.
      Assert.Equal(EnPieceSides.MaxZ, Hidden(Of(0.5f, 0.2f, 0.5f, 1.5f, 0.4f, 1), Cube, Of(1, 0, 1, 2, 1, 2))[0] & EnPieceSides.MaxZ);
  }

  /// <summary>What each role covers.</summary>
  public sealed class RoleTests
  {
    [Fact]
    public void SeeThroughBox_CoversNothing_ButCanBeCovered() =>
      // Act/Assert: The cube's side shows through the box beside it; that box's own side lies against the cube.
      AssertHidden([Cube, Of(1, 0, 0, 2, 1, 1, EnCoverRole.SeeThrough)], EnPieceSides.None, EnPieceSides.MinX);

    [Fact]
    public void SeeThroughBox_NeverOwnsASharedPlane() =>
      // Act/Assert: Its top contains the small one's; the sides within it show through too.
      AssertHidden([Of(0, 0, 0, 1, 1, 1, EnCoverRole.SeeThrough), Of(0.2f, 0.2f, 0.5f, 0.4f, 0.4f, 1)], EnPieceSides.None, EnPieceSides.None);

    [Fact]
    public void Mass_CoversWhatLiesAgainstOrInsideIt_ButGivesWayOnASharedPlane() =>
      // Act/Assert: A thin box reaching from outside into the mass, their tops on one plane: its end inside is hidden, its
      // top is not.
      AssertHidden([Of(-0.5f, 0.2f, 0.2f, 0.5f, 0.4f, 1), Of(0, 0, 0, 1, 1, 1, EnCoverRole.Mass)], EnPieceSides.MaxX, EnPieceSides.None);

    [Fact]
    public void Frame_ComesBeforeALargerSide() =>
      // Act/Assert: The small frame's top stays; the larger top isn't covered completely, so it stays as well. The frame's other
      // sides lie inside the cube.
      AssertHidden([Cube, Of(0.2f, 0.2f, 0.5f, 0.4f, 0.4f, 1, EnCoverRole.Frame)], EnPieceSides.None, EnPieceSides.All & ~EnPieceSides.MaxZ);

    [Fact]
    public void FrameWithTheSameSides_HidesTheBox() =>
      // Act/Assert: The equal tops belong to the frame, so the box's is hidden; the frame's bottom lies inside the box.
      AssertHidden([Of(0, 0, -1, 1, 1, 1), Cube with { Role = EnCoverRole.Frame }], EnPieceSides.MaxZ, EnPieceSides.MinZ);
  }

  /// <summary>Random boxes against a check of every small square.</summary>
  public sealed class RandomTests
  {
    /// <summary>Extent of the random scenes in grid squares, and the size of a square in meters (exact as a float, so equal areas stay equal).</summary>
    private const int Extent = 7;

    /// <inheritdoc cref="Extent"/>
    private const float Square = 0.375f;

    /// <summary>A box in grid squares.</summary>
    private sealed record GridBox(int[] Min, int[] Max, EnCoverRole Role, ushort Finish)
    {
      /// <summary>Whether it holds a grid cube.</summary>
      public bool Holds(int[] cube) => Enumerable.Range(0, 3).All(axis => cube[axis] >= Min[axis] && cube[axis] < Max[axis]);

      /// <summary>Area of the sides perpendicular to an axis.</summary>
      public int Area(int axis) => Enumerable.Range(0, 3).Where(other => other != axis).Aggregate(1, (area, other) => area * (Max[other] - Min[other]));
    }

    /// <summary>Random boxes, some see-through, mass or frames.</summary>
    private static GridBox[] Boxes(Random random, int count) => Enumerable.Range(0, count).Select(_ =>
    {
      var (min, max) = (new int[3], new int[3]);
      for (var axis = 0; axis < 3; axis++)
      {
        min[axis] = random.Next(Extent);
        max[axis] = random.Next(min[axis] + 1, Extent + 1);
      }
      var role = random.Next(6) switch { 0 => EnCoverRole.SeeThrough, 1 => EnCoverRole.Mass, 2 => EnCoverRole.Frame, _ => EnCoverRole.Opaque };
      return new GridBox(min, max, role, (ushort)random.Next(3));
    }).ToArray();

    /// <summary>Whether a box comes before another where their sides perpendicular to an axis share a plane.</summary>
    private static bool ComesFirst(GridBox[] boxes, int first, int second, int axis)
    {
      if (boxes[first].Role == EnCoverRole.Mass) return false;
      IEnumerable<int> Key(int index) =>
        [boxes[index].Role == EnCoverRole.Frame ? 0 : 1, -boxes[index].Area(axis), .. boxes[index].Min, .. boxes[index].Max, boxes[index].Finish, index];
      foreach (var (a, b) in Key(first).Zip(Key(second)))
        if (a != b) return a < b;
      return false;
    }

    /// <summary>Whether every square of a side is covered; what is see-through covers only its like.</summary>
    private static bool IsHidden(GridBox[] boxes, int box, int axis, bool atMax)
    {
      var (min, max) = (boxes[box].Min, boxes[box].Max);
      var (u, v) = axis switch { 0 => (1, 2), 1 => (0, 2), _ => (0, 1) };
      var inside = new int[3];
      inside[axis] = atMax ? max[axis] - 1 : min[axis];
      for (inside[u] = min[u]; inside[u] < max[u]; inside[u]++)
      for (inside[v] = min[v]; inside[v] < max[v]; inside[v]++)
      {
        var outside = (int[])inside.Clone();
        outside[axis] += atMax ? 1 : -1;
        var isCovered = Enumerable.Range(0, boxes.Length).Any(other => other != box && (boxes[other].Role != EnCoverRole.SeeThrough || boxes[box].Role == EnCoverRole.SeeThrough)
          && (boxes[other].Holds(outside)
            || (boxes[other].Holds(inside) && (atMax ? boxes[other].Max : boxes[other].Min)[axis] == (atMax ? max : min)[axis]
              && ComesFirst(boxes, other, box, axis))));
        if (!isCovered) return false;
      }
      return true;
    }

    [Theory]
    [InlineData(1, 3)]
    [InlineData(2, 6)]
    [InlineData(3, 12)]
    [InlineData(4, 25)]
    public void RandomBoxes_AgreeWithEverySmallSquare(int seed, int count)
    {
      // Arrange: A seeded generator; scenes lie around the origin, so coordinates are negative too.
      var random = new Random(seed);
      var origin = new Vector3(-1.5f, -0.75f, -1.125f);
      var hiddenCount = 0;
      for (var round = 0; round < 300; round++)
      {
        // Act: Random boxes and their hidden sides.
        var boxes = Boxes(random, count);
        Vector3 Corner(int[] at) => origin + new Vector3(at[0], at[1], at[2]) * Square;
        var actual = Hidden(boxes.Select(box => new Box(Corner(box.Min), Corner(box.Max), box.Role, box.Finish)).ToArray());

        // Assert: The same as looking at every square.
        for (var box = 0; box < count; box++)
        {
          var expected = EnPieceSides.None;
          for (var axis = 0; axis < 3; axis++)
          {
            if (IsHidden(boxes, box, axis, false)) expected |= (EnPieceSides)(1 << (2 * axis));
            if (IsHidden(boxes, box, axis, true)) expected |= (EnPieceSides)(2 << (2 * axis));
          }
          Assert.True(expected == actual[box], $"Round {round}, box {box}: hidden {actual[box]}, expected {expected}.");
          if (expected != EnPieceSides.None) hiddenCount++;
        }
      }
      Assert.True(hiddenCount > 100, $"Only {hiddenCount} boxes hide a side; the scenes test too little.");
    }
  }

  [Fact]
  public void Of_NotABox_Throws()
  {
    // Arrange: One box.
    var sides = new HiddenSides();
    sides.Add(Vector3.Zero, Vector3.One, EnCoverRole.Opaque);

    // Act/Assert: Other indices are refused.
    Assert.Throws<ArgumentOutOfRangeException>(() => sides.Of(-1));
    Assert.Throws<ArgumentOutOfRangeException>(() => sides.Of(1));
  }
}
