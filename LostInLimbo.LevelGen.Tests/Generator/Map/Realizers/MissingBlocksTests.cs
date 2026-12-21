using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Realizers;

/// <summary>Tests of <see cref="MissingBlocks"/>: which missing positions are gaps, and the slab they stand in for.</summary>
public sealed class MissingBlocksTests
{
  /// <summary>Plans by name; <c>x</c> positions are gaps, every other position is not (see <see cref="PlatformPlan"/>).</summary>
  private static readonly Dictionary<string, string[]> Plans = new()
  {
    ["corner block"] = ["+-+-+-+", "|# # #|", "+ + + +", "|# # #|", "+ + + +", "|# # x|", "+-+-+-+"],
    ["side block"] = ["+-+-+-+", "|# # #|", "+ + + +", "|# # x|", "+ + + +", "|# # #|", "+-+-+-+"],
    ["end of a strip"] = ["+-+-+-+", "|# # x|", "+-+-+-+"],
    ["corner, wall on one side"] = ["+ + + +", " # # # ", "+ + + +", " # # # ", "+ + + +", " # # x ", "+-+-+-+"],
    ["corner, a yard wall joins it"] = ["+-+-+-+ + +", "|# # #|", "+ + + + + +", "|# # #|", "+ + + + + +", "|# # x|", "+-+-+-+-+-+"],
    ["two blocks, slab on exactly half"] = ["+-+-+-+", "|# # #|", "+ + + +", "|# # x|", "+ + + +", "|# # x|", "+-+-+-+"],
    ["three side blocks"] = ["+-+-+-+", "|# # #|", "+ + + +", "|# # x|", "+ + + +", "|# # x|", "+ + + +", "|# # x|", "+ + + +", "|# # #|", "+-+-+-+"],
    ["2x2 corner"] = ["+-+-+-+-+", "|# # # #|", "+ + + + +", "|# # # #|", "+ + + + +", "|# # x x|", "+ + + + +", "|# # x x|", "+-+-+-+-+"],
    ["whole end row, slab on less than half"] = ["+-+-+-+", "|# # .|", "+ + + +", "|# # .|", "+ + + +", "|# # .|", "+-+-+-+"],
    ["walled yard"] = ["+-+-+-+", "|# # .|", "+ + + +", "|. . .|", "+ + + +", "|. . .|", "+-+-+-+"],
    ["wall runs on past the platform"] = ["+-+-+-+", "|# # #|", "+ + + +", "|# # #|", "+-+-+-+-+-+"],
    ["wall runs on one block"] = ["+-+-+-+", "|# # #|", "+ + + +", "|# # #|", "+-+-+-+-+"],
    ["corner, its one wall runs on"] = ["+ + + +", " # # # ", "+ + + +", " # # x ", "+-+-+-+-+-+"],
    ["middle of a strip, one wall"] = ["+ + + +", " # x # ", "+-+-+-+"],
    ["long roofless corridor"] = ["+-+-+-+-+-+-+", "|# . . . . .|", "+-+-+-+-+-+-+"],
    ["end of a strip, one side wall"] = ["+ + + +", " # # . ", "+-+-+-+"],
    ["inner block"] = ["+ + + +", " # # # ", "+ + + +", " # x # ", "+ + + +", " # # # ", "+ + + +"],
    ["four in a row, the limit"] = ["+-+-+-+-+-+-+", "|# x x x x #|", "+ + + + + + +", "|# # # # # #|", "+-+-+-+-+-+-+"],
    ["five in a row, over the limit"] = ["+-+-+-+-+-+-+-+", "|# . . . . . #|", "+ + + + + + + +", "|# # # # # # #|", "+-+-+-+-+-+-+-+"],
    ["two blocks with a leak"] = ["+-+-+-+-+", "|# # # #|", "+ + + + +", "|# # . . ", "+-+-+-+-+"],
    ["slab across walls"] = ["+-+-+-+", "|#|x|#|", "+-+-+-+"],
  };

  /// <summary>Every plan name.</summary>
  public static TheoryData<string> Names() => [.. Plans.Keys];

  /// <summary>Whether a position stands in for a slab, with that slab.</summary>
  private static (bool Found, LilFace Slab, float Half) Ask(PlatformPlan plan, LilPoint position)
  {
    var faces = plan.Space.CreateAccessor();
    var found = MissingBlocks.TryGetPanel(plan.Map, ref faces, position, EnDimension.Z, out var slab, out var half);
    return (found, slab, half);
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void TryGetPanel_Plan_FindsExactlyTheGaps_InEveryVariant(string name)
  {
    // Arrange: The plan in four rotations, its missing blocks open or cut by holes, its walls under or on the platform.
    for (var variant = 0; variant < 16; variant++)
    {
      var plan = new PlatformPlan(Plans[name], variant & 3, (variant & 4) != 0, (variant & 8) != 0);

      foreach (var position in plan.Positions)
      {
        // Act: Ask at every position, the slabs and the surroundings included.
        var (found, slab, half) = Ask(plan, position);

        // Assert: Only the drawn gaps answer, with the platform's slab.
        var expected = plan.Gaps.Contains(position);
        Assert.True(found == expected, $"{name}, variant {variant}, {position}: {found}, expected {expected}.");
        Assert.True(half == (expected ? PlatformPlan.Slab / 2 : 0), $"{name}, variant {variant}, {position}: half {half}.");
        if (expected) Assert.Equal((plan.Bottom, plan.Top), (slab.GetFinish(EnFaceSide.A), slab.GetFinish(EnFaceSide.B)));
      }
    }
  }

  [Theory]
  [MemberData(nameof(Names))]
  public void TryGetPanel_PlanOnAnyPlane_FindsTheSameGaps_UpToThreeLayersHigh(string name)
  {
    // Arrange: The plan's panels, in its own frame.
    var plan = new PlatformPlan(Plans[name]);
    var panels = new List<(LilFaceRef Face, float Thickness)>();
    foreach (var position in plan.Positions)
    foreach (var face in new[] { new LilFaceRef(position, EnDimension.Z), new LilFaceRef(position.Move(EnDimension.Z, -1), EnDimension.X), new LilFaceRef(position.Move(EnDimension.Z, -1), EnDimension.Y) })
    {
      var half = NotchFillers.PanelHalf(plan.Map, plan.Space.GetFace(face));
      if (half > 0) panels.Add((face, 2 * half));
    }

    for (var orientation = 0; orientation < TurnedMap.Orientations; orientation++)
    {
      var map = new TurnedMap(orientation);
      foreach (var (face, thickness) in panels) map.Set(face, thickness);
      var faces = map.Space.CreateAccessor();
      // Only the row of four is higher than three layers, when it stands upright.
      var isTooHigh = name == "four in a row, the limit" && map.Axis(EnDimension.X) == EnDimension.Z;

      foreach (var position in plan.Positions)
      {
        // Act: Ask at every position.
        var placed = map.Face(new LilFaceRef(position, EnDimension.Z));
        var found = MissingBlocks.TryGetPanel(map.Map, ref faces, placed.Cell, placed.Axis, out _, out var half);

        // Assert: The drawn gaps answer, with the platform's thickness.
        var expected = plan.Gaps.Contains(position) && !isTooHigh;
        Assert.True((expected, expected ? PlatformPlan.Slab / 2 : 0) == (found, half), $"{name}, orientation {orientation}, {position}: {found}, {half}.");
      }
    }
  }

  [Theory]
  [InlineData(0)]
  [InlineData(1)]
  [InlineData(2)]
  [InlineData(3)]
  public void TryGetPanel_MixedThicknesses_GivesTheThinnest_AtEveryPositionOfThePocket(int turns)
  {
    // Arrange: A two-block gap with one thin slab beside its far end.
    var plan = new PlatformPlan(["+-+-+-+", "|# # #|", "+ + + +", "|# # x|", "+ + + +", "|# t x|", "+-+-+-+"], turns);

    // Act/Assert: Both positions stand in for the thin slab.
    Assert.Equal(2, plan.Gaps.Count);
    foreach (var gap in plan.Gaps)
    {
      var (found, slab, half) = Ask(plan, gap);
      Assert.True(found && half == PlatformPlan.ThinSlab / 2 && slab.GetFinish(EnFaceSide.B) == plan.ThinTop, $"{gap}: {found}, half {half}.");
    }
  }

  [Fact]
  public void TryGetPanel_OpenSidedCornerByAThinSlab_GivesTheThinnest()
  {
    // Arrange: A corner block with one open side (the single-block rule) and a thin slab on one side.
    var plan = new PlatformPlan(["+ + +", " # # ", "+ + +", " t x ", "+-+-+-+"]);

    // Act/Assert: The thin slab.
    Assert.Equal(PlatformPlan.ThinSlab / 2, Ask(plan, plan.At(1, 1)).Half);
  }

  [Fact]
  public void TryGetPanel_EqualSlabs_TakesTheLowestXThenY()
  {
    // Arrange: An inner gap; each slab around it with a finish of its own.
    var plan = new PlatformPlan(Plans["inner block"]);
    var finishes = new Dictionary<(int X, int Y), ushort>();
    foreach (var (x, y) in new[] { (2, 1), (1, 2), (1, 0), (0, 1) })
    {
      var finish = plan.Editor.AddFinish($"top.{x}.{y}");
      finishes.Add((x, y), finish);
      plan.Editor.SetFace(1, new LilFaceRef(plan.At(x, y), EnDimension.Z), new LilFace(plan.SlabType, plan.Bottom, finish, 0));
    }

    // Act/Assert: The lowest X wins.
    Assert.Equal(finishes[(0, 1)], Ask(plan, plan.At(1, 1)).Slab.GetFinish(EnFaceSide.B));

    // Act/Assert: With that slab thicker than the rest, the lower Y of the two at the next X.
    var thick = plan.Type("slab.thick", EnBoundaryKind.Slab, 0.6f);
    plan.Editor.SetFace(1, new LilFaceRef(plan.At(0, 1), EnDimension.Z), new LilFace(thick, 0, 0, 0));
    Assert.Equal(finishes[(1, 0)], Ask(plan, plan.At(1, 1)).Slab.GetFinish(EnFaceSide.B));
  }

  [Fact]
  public void Limits_StayBelowAChunk()
  {
    // Assert: A realizer that scans the chunks next to a change sees every position whose answer depends on it.
    Assert.True(GapFaces.MaxLength + 1 < Math.Min(ChunkAddressing.ChunkSizeX, ChunkAddressing.ChunkSizeY), $"Length {GapFaces.MaxLength}.");
    Assert.True(GapFaces.MaxHeight + 1 <= ChunkAddressing.ChunkSizeZ, $"Height {GapFaces.MaxHeight}.");
  }

  [Fact]
  public void TryGetPanel_SlabAtTheFarEndOfAFullPocket_LiesWithinReach()
  {
    // Arrange: Four blocks in a row; the slab at the far end is thin.
    var plan = new PlatformPlan(["+-+-+-+-+-+-+", "|# x x x x t|", "+ + + + + + +", "|# # # # # #|", "+-+-+-+-+-+-+"]);

    // Act/Assert: The near end depends on it, and it lies exactly GapFaces.MaxLength away.
    Assert.Equal(PlatformPlan.ThinSlab / 2, Ask(plan, plan.At(1, 0)).Half);
    Assert.Equal(GapFaces.MaxLength, plan.At(5, 0).X - plan.At(1, 0).X);
  }

  [Fact]
  public void TryGetPanel_SlabChangesBeyondReach_NeverChangeTheAnswer()
  {
    var gaps = 0;
    for (var seed = 0; seed < 300; seed++)
    {
      // Arrange: A random platform and the answer at its middle.
      var plan = PlatformPlan.Random(new Random(seed), 12);
      var position = plan.At(6, 6);
      var before = Ask(plan, position);
      if (before.Found) gaps++;

      // Act: Flip every slab farther than GapFaces.MaxLength along X or Y.
      foreach (var other in plan.Positions)
      {
        if (Math.Max(Math.Abs(other.X - position.X), Math.Abs(other.Y - position.Y)) <= GapFaces.MaxLength) continue;
        var open = plan.Space.GetFace(new LilFaceRef(other, EnDimension.Z)).BoundaryType == 0;
        plan.SetSlab(other, open ? plan.ThinType : (ushort)0);
      }

      // Assert: The same answer.
      Assert.True(before == Ask(plan, position), $"Seed {seed}: the answer changed.");
    }
    Assert.True(gaps > 10, $"Only {gaps} gaps were tried.");
  }
}
