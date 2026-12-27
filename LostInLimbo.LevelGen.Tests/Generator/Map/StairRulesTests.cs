using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static LostInLimbo.LevelGen.Tests.Helpers.TestMaps;

namespace LostInLimbo.LevelGen.Tests.Generator.Map;

/// <summary>Tests of <see cref="StairRules"/>: the arithmetic, the shape rule, the ends of a box and the rise.</summary>
public sealed class StairRulesTests
{
  /// <summary>Tolerance of meter comparisons.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>The run and the length each shape needs.</summary>
  public sealed class ArithmeticTests
  {
    [Fact]
    public void Run_Of17Risers_Is16Treads()
    {
      // Act/Assert: 16 × 0.28 m.
      Assert.True(MathF.Abs(StairRules.Run(17) - 4.48f) < Tolerance, $"Run {StairRules.Run(17)}.");
    }

    [Theory]
    [InlineData(EnFeatureShape.Straight, 3f, 1, 5)]
    [InlineData(EnFeatureShape.Straight, 4f, 1, 7)]
    [InlineData(EnFeatureShape.Straight, 4.6f, 1, 7)] // 25 treads: exactly 7 m
    [InlineData(EnFeatureShape.UTurn, 3f, 2, 4)]
    [InlineData(EnFeatureShape.UTurn, 4f, 2, 5)]
    [InlineData(EnFeatureShape.Spiral, 3f, 2, 2)]
    [InlineData(EnFeatureShape.Spiral, 4f, 2, 2)]
    public void RequiredLength_PerShape_MatchesTheDesignedBoxes(EnFeatureShape shape, float rise, int width, int expected)
    {
      // Act: The length.
      var length = StairRules.RequiredLength(shape, rise, width);

      // Assert: The lengths of the boxes builders make for each shape.
      Assert.True(length == expected, $"{shape} rising {rise} m, {width} wide: expected {expected}, got {length}.");
    }

    [Fact]
    public void RequiredLength_OfNoShape_Throws()
    {
      // Act/Assert: Not a staircase shape.
      Assert.Throws<ArgumentOutOfRangeException>("shape", () => StairRules.RequiredLength(EnFeatureShape.None, 3f, 1));
    }
  }

  /// <summary>The shape against the kind and the box.</summary>
  public sealed class ShapeTests
  {
    /// <summary>A box at the origin.</summary>
    private static LilBox Sized(int x, int y, int z) => new(new LilPoint(0, 0, 0), new LilPoint(x, y, z));

    [Theory]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.None, 1, 5, 4, EnDir.N, "need a shape")]
    [InlineData(EnFeatureKind.Ladder, EnFeatureShape.Straight, 1, 1, 3, null, "has no shape")]
    [InlineData(EnFeatureKind.Ramp, EnFeatureShape.UTurn, 1, 3, 1, EnDir.N, "has no shape")]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, 5, 1, 4, EnDir.N, "across the box's long side")]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, 4, 3, 3, EnDir.E, "even width")]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Spiral, 3, 2, 3, EnDir.E, "footprint")]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, 1, 5, 1, EnDir.N, "at least 2 layers")]
    public void ShapeProblem_EachCase_IsNamed(EnFeatureKind kind, EnFeatureShape shape, int x, int y, int z, EnDir? direction, string expected)
    {
      // Act: The problem.
      var problem = StairRules.ShapeProblem(kind, shape, Sized(x, y, z), direction);

      // Assert: Named.
      Assert.True(problem is not null && problem.Contains(expected), $"{kind} {shape} {x}×{y}×{z} {direction}: {problem}");
    }

    [Theory]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, 1, 5, 4, EnDir.N)]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Straight, 7, 2, 5, EnDir.W)]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, 2, 4, 3, EnDir.S)]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.UTurn, 4, 4, 3, EnDir.E)]
    [InlineData(EnFeatureKind.Stairs, EnFeatureShape.Spiral, 2, 2, 3, EnDir.N)]
    [InlineData(EnFeatureKind.Ramp, EnFeatureShape.None, 1, 3, 1, EnDir.N)]
    [InlineData(EnFeatureKind.Ladder, EnFeatureShape.None, 1, 1, 3, null)]
    public void ShapeProblem_SuitedShape_IsNull(EnFeatureKind kind, EnFeatureShape shape, int x, int y, int z, EnDir? direction)
    {
      // Act/Assert: No problem.
      var problem = StairRules.ShapeProblem(kind, shape, Sized(x, y, z), direction);
      Assert.True(problem is null, $"{kind} {shape} {x}×{y}×{z} {direction}: {problem}");
    }

    [Theory]
    [InlineData(EnDir.N, 0, -1, 2, 1)]
    [InlineData(EnDir.S, 0, 5, 2, 1)]
    [InlineData(EnDir.E, -1, 0, 1, 5)]
    [InlineData(EnDir.W, 2, 0, 1, 5)]
    public void Approach_IsTheBottomRowBeforeTheNearEnd(EnDir direction, int x, int y, int sizeX, int sizeY)
    {
      // Arrange: A box 2 × 5 × 4 on layer 3.
      var box = new LilBox(new LilPoint(0, 0, 3), new LilPoint(2, 5, 4));

      // Act/Assert: Outside the box, against the direction of ascent, as wide as the box.
      Assert.Equal(new LilBox(new LilPoint(x, y, 3), new LilPoint(sizeX, sizeY, 1)), StairRules.Approach(box, direction));
    }

    [Fact]
    public void Ends_StraightNorth_LowerAtItsStart_ArrivalBeyondItsTopLayer()
    {
      // Arrange: A straight flight 1 × 5 × 4 at the origin, climbing north (+Y).
      var box = Sized(1, 5, 4);

      // Act: Its ends.
      var (lower, arrival) = StairRules.Ends(box, EnDir.N, EnFeatureShape.Straight);

      // Assert: Under its south end at the bottom; north of it, in its top layer.
      Assert.Equal(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 1, 1)), lower);
      Assert.Equal(new LilBox(new LilPoint(0, 5, 3), new LilPoint(1, 1, 1)), arrival);
    }

    [Fact]
    public void Ends_StraightSouth_StartsAtTheNorthEnd()
    {
      // Act: The same box climbing south (−Y).
      var (lower, arrival) = StairRules.Ends(Sized(1, 5, 4), EnDir.S, EnFeatureShape.Straight);

      // Assert: Mirrored.
      Assert.Equal(new LilBox(new LilPoint(0, 4, 0), new LilPoint(1, 1, 1)), lower);
      Assert.Equal(new LilBox(new LilPoint(0, -1, 3), new LilPoint(1, 1, 1)), arrival);
    }

    [Fact]
    public void Ends_UTurnEast_ArrivesBeyondItsNearEnd_InTheLayerAbove()
    {
      // Act: A U-turn 4 × 2 × 3 climbing east (+X).
      var (lower, arrival) = StairRules.Ends(Sized(4, 2, 3), EnDir.E, EnFeatureShape.UTurn);

      // Assert: Both rows span the width (2 on Y); the arrival is west of the box, one layer above it.
      Assert.Equal(new LilBox(new LilPoint(0, 0, 0), new LilPoint(1, 2, 1)), lower);
      Assert.Equal(new LilBox(new LilPoint(-1, 0, 3), new LilPoint(1, 2, 1)), arrival);
    }
  }

  /// <summary>The rise between the floors at both ends.</summary>
  public sealed class RiseTests
  {
    /// <summary>The live feature added by a spec.</summary>
    private static LilFeature Added(LevelMapEditor editor, EnFeatureShape shape, LilBox box, EnDir direction) =>
      editor.Map.Features[editor.AddFeature(Stairs.Spec(shape, box, direction)) - 1];

    [Theory]
    [InlineData(EnFeatureShape.Straight, 1, 5, 4, 3)]
    [InlineData(EnFeatureShape.UTurn, 2, 4, 3, 3)]
    [InlineData(EnFeatureShape.Spiral, 2, 2, 3, 3)]
    [InlineData(EnFeatureShape.Straight, 1, 7, 5, 4)]
    [InlineData(EnFeatureShape.UTurn, 2, 5, 4, 4)]
    public void RiseProblem_DesignedBox_IsNull_AndTheRiseIsTheStorey(EnFeatureShape shape, int width, int length, int height, int storey)
    {
      // Arrange: The storey, and the box climbing north from (2, 2, 0), with room south of it for a U-turn's arrival.
      var editor = Stairs.CreateEditor(storey);
      var feature = Added(editor, shape, new LilBox(new LilPoint(2, 2, 0), new LilPoint(width, length, height)), EnDir.N);

      // Act: The rise and its problem.
      var rise = StairRules.Rise(editor.Map, feature);
      var problem = StairRules.RiseProblem(editor.Map, feature);

      // Assert: Equal slabs, so the rise is the storey; the box fits it.
      Assert.True(rise is { } value && MathF.Abs(value - storey) < Tolerance, $"Rise {rise}, expected {storey}.");
      Assert.True(problem is null, $"{shape} {width}×{length}×{height} in {storey} m: {problem}");
    }

    [Theory]
    [InlineData(EnFeatureShape.Straight, 1, 4, 4, 3)]
    [InlineData(EnFeatureShape.Straight, 1, 6, 5, 4)]
    [InlineData(EnFeatureShape.UTurn, 2, 3, 3, 3)]
    [InlineData(EnFeatureShape.UTurn, 2, 4, 4, 4)]
    public void RiseProblem_BoxOneCellShort_IsNamed(EnFeatureShape shape, int width, int length, int height, int storey)
    {
      // Arrange: The storey and a box one cell shorter than it needs.
      var editor = Stairs.CreateEditor(storey);
      var feature = Added(editor, shape, new LilBox(new LilPoint(2, 2, 0), new LilPoint(width, length, height)), EnDir.N);

      // Act: The problem.
      var problem = StairRules.RiseProblem(editor.Map, feature);

      // Assert: Too short for its risers.
      Assert.True(problem is not null && problem.Contains($"needs {length + 1} cells"), $"{shape} {width}×{length}×{height}: {problem}");
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void Rise_OverAnUnevenFloor_CountsItsHighestTop(int x, bool isArrival)
    {
      // Arrange: Stairs two cells wide, climbing north from (2, 2, 0); one of the two cells they start from, or arrive at, has
      // a slab 0.2 m thicker than the other.
      const int storey = 3;
      const float extra = 0.2f;
      var editor = Stairs.CreateEditor(storey);
      var thick = editor.AddBoundaryType(new LilBoundaryTypeSpec
      {
        Key = "slab.thick", Kind = EnBoundaryKind.Slab, Flags = EnBoundaryFlags.BlocksMovement, Thickness = Stairs.SlabThickness + extra,
      });
      var cell = isArrival ? new LilPoint(x, 7, storey) : new LilPoint(x, 2, 0);
      editor.SetFace(Stairs.Space, new LilFaceRef(cell, EnDimension.Z), new LilFace(thick, 0, 0, 0));
      var feature = Added(editor, EnFeatureShape.Straight, new LilBox(new LilPoint(2, 2, 0), new LilPoint(2, 5, 4)), EnDir.N);

      // Act: The rise.
      var rise = StairRules.Rise(editor.Map, feature);

      // Assert: Measured from, or to, the higher top (half the extra thickness), whichever cell has it.
      var expected = isArrival ? storey + extra / 2 : storey - extra / 2;
      Assert.True(rise is { } value && MathF.Abs(value - expected) < Tolerance, $"Rise {rise}, expected {expected}.");
    }

    [Fact]
    public void RiseProblem_ArrivalNotAboveItsStart_IsNamed()
    {
      // Arrange: A straight flight one layer high, so it arrives on the floor it starts from.
      var editor = Stairs.CreateEditor(3);
      var feature = new LilFeature
      {
        Id = 1, SpaceId = Stairs.Space, Kind = EnFeatureKind.Stairs, Shape = EnFeatureShape.Straight, Direction = EnDir.N,
        Box = new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 5, 1)),
      };

      // Act: The problem.
      var problem = StairRules.RiseProblem(editor.Map, feature);

      // Assert: No rise.
      Assert.True(problem is not null && problem.Contains("not above its lower floor"), $"Problem: {problem}");
    }

    [Fact]
    public void RiseProblem_NoFloorWhereItArrives_IsNamed()
    {
      // Arrange: A 3 m storey with the upper floor removed under the arrival cell (2, 7, 3) of a straight flight.
      var editor = Stairs.CreateEditor(3);
      editor.SetFace(Stairs.Space, new LilFaceRef(new LilPoint(2, 7, 3), EnDimension.Z), default);
      var feature = Added(editor, EnFeatureShape.Straight, new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 5, 4)), EnDir.N);

      // Act: The problem.
      var problem = StairRules.RiseProblem(editor.Map, feature);

      // Assert: No floor at the arrival.
      Assert.True(problem is not null && problem.Contains("where it arrives"), $"Problem: {problem}");
    }

    [Fact]
    public void RiseProblem_NoFloorUnderItsNearEnd_IsNamed()
    {
      // Arrange: A 3 m storey with the floor under the stairs' start removed.
      var editor = Stairs.CreateEditor(3);
      editor.SetFace(Stairs.Space, new LilFaceRef(new LilPoint(2, 2, 0), EnDimension.Z), default);
      var feature = Added(editor, EnFeatureShape.Straight, new LilBox(new LilPoint(2, 2, 0), new LilPoint(1, 5, 4)), EnDir.N);

      // Act: The problem.
      var problem = StairRules.RiseProblem(editor.Map, feature);

      // Assert: No floor at the start.
      Assert.True(problem is not null && problem.Contains("near end"), $"Problem: {problem}");
    }

    [Fact]
    public void RiseProblem_UTurnTooLowForItsStorey_ArrivesWhereThereIsNoFloor()
    {
      // Arrange: A 4 m storey and a U-turn only 3 high: it arrives on layer 3, under the upper slab.
      var editor = Stairs.CreateEditor(4);
      var feature = Added(editor, EnFeatureShape.UTurn, new LilBox(new LilPoint(2, 2, 0), new LilPoint(2, 5, 3)), EnDir.N);

      // Act: The problem.
      var problem = StairRules.RiseProblem(editor.Map, feature);

      // Assert: Reported as a missing floor where it arrives.
      Assert.True(problem is not null && problem.Contains("where it arrives"), $"Problem: {problem}");
    }

    [Fact]
    public void FloorTop_OverSolid_IsThePlane_AndWithoutFloor_IsNull()
    {
      // Arrange: A 3 m storey; a solid cell under (5, 5, 4), and no floor at (5, 5, 1).
      var editor = Stairs.CreateEditor(3);
      editor.SetCell(Stairs.Space, new LilPoint(5, 5, 3), LilCell.Solid());
      var space = editor.Map.Spaces[0];

      // Act: The floors.
      var slab = StairRules.FloorTop(editor.Map, space, new LilPoint(5, 5, 0));
      var overSolid = StairRules.FloorTop(editor.Map, space, new LilPoint(5, 5, 4));
      var none = StairRules.FloorTop(editor.Map, space, new LilPoint(5, 5, 1));

      // Assert: Half the slab above its plane; the plane over a solid; none in mid air.
      Assert.True(slab is { } top && MathF.Abs(top - Stairs.SlabThickness / 2) < Tolerance, $"Slab floor {slab}.");
      Assert.True(overSolid is { } plane && MathF.Abs(plane - 4f) < Tolerance, $"Floor over solid {overSolid}.");
      Assert.True(none is null, $"Mid air floor {none}.");
    }
  }
}
