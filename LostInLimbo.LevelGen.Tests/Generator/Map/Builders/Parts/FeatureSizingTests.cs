using System.Numerics;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;
using LostInLimbo.LevelGen.Tests.Helpers;

namespace LostInLimbo.LevelGen.Tests.Generator.Map.Builders.Parts;

/// <summary>Tests of <see cref="FeatureSizing"/> on hand-made walls in <see cref="TestMaps.Stairs"/>.</summary>
public sealed class FeatureSizingTests
{
  /// <summary>Tolerance of comparisons, meters.</summary>
  private const float Tolerance = 1e-5f;

  /// <summary>Whether two vectors are equal within <see cref="Tolerance"/>.</summary>
  private static bool Near(Vector3 a, Vector3 b) => Vector3.Distance(a, b) <= Tolerance;

  /// <summary>Stairs between walls.</summary>
  public sealed class StairsTests
  {
    /// <summary>Column or row the stairs start in: off the origin, so absolute and relative coordinates differ.</summary>
    private const int First = 3;

    /// <summary>
    /// A hall with walls beside the stairs' box (4 cells long, 3 high, at <see cref="First"/> on the axis across their
    /// direction); a thickness of 0 leaves that side open.
    /// </summary>
    private static (LilMap Map, LilBox Box) Hall(EnDir direction, int width, float low, float high, EnBoundaryFlags flags = EnBoundaryFlags.BlocksMovement)
    {
      var editor = TestMaps.Stairs.CreateEditor(2);
      var axis = Across(direction);
      foreach (var (plane, thickness) in new[] { (First, low), (First + width, high) })
      {
        if (thickness == 0f) continue;
        var type = editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = $"wall.{plane}", Kind = EnBoundaryKind.Wall, Flags = flags, Thickness = thickness });
        editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(axis, plane, 0, 0, 4, 3), new LilFace(type, 0, 0, 0));
      }
      var box = axis == EnDimension.X
        ? new LilBox(new LilPoint(First, 0, 0), new LilPoint(width, 4, 3))
        : new LilBox(new LilPoint(0, First, 0), new LilPoint(4, width, 3));
      return (editor.Map, box);
    }

    /// <summary>The axis across a direction.</summary>
    private static EnDimension Across(EnDir direction) => direction is EnDir.N or EnDir.S ? EnDimension.X : EnDimension.Y;

    [Theory]
    [InlineData(1, 0f, 0f, 0f, 1f)] // open on both sides
    [InlineData(1, 0.5f, 0f, 0.25f, 1f)]
    [InlineData(1, 0f, 0.5f, 0f, 0.75f)]
    [InlineData(1, 0.5f, 0.2f, 0.25f, 0.9f)] // unequal walls
    [InlineData(2, 0.5f, 0.2f, 0.25f, 1.9f)] // two cells wide
    public void StairsBetweenWalls_ReachFromSurfaceToSurface_WithinTheirCells(int width, float low, float high, float min, float max)
    {
      foreach (var direction in new[] { EnDir.N, EnDir.E, EnDir.S, EnDir.W })
      {
        // Arrange: The hall for this direction, the axis across it and the size of the stairs' box.
        var (map, box) = Hall(direction, width, low, high);
        var (axis, size) = (Across(direction), DrawnFit.ToVector(box.Size));

        // Act: Size the stairs.
        var outer = FeatureSizing.StairsBetweenWalls(map, TestMaps.Stairs.Space, box, direction);

        // Assert: Narrowed across the direction only.
        Assert.True(outer is { } found && Near(found.Min, DrawnFit.With(Vector3.Zero, axis, min)) && Near(found.Max, DrawnFit.With(size, axis, max)),
          $"{direction}: {outer}.");
      }
    }

    [Fact]
    public void StairsBetweenWalls_StairsSizedByIt_AreNotShifted()
    {
      // Arrange: Between a thick and a thin wall.
      var (map, box) = Hall(EnDir.N, 1, 0.5f, 0.15f);
      var (min, max) = FeatureSizing.StairsBetweenWalls(map, TestMaps.Stairs.Space, box, EnDir.N)!.Value;
      var stairs = new LilFeature
      {
        Id = 1, SpaceId = TestMaps.Stairs.Space, Kind = EnFeatureKind.Stairs, Shape = EnFeatureShape.Straight, Direction = EnDir.N, Box = box,
        OuterMin = min, OuterMax = max, InnerMin = min, InnerMax = max,
      };

      // Act: Fit the stairs.
      var fit = DrawnFit.OfFeature(map, stairs);

      // Assert: They fit without clipping, where they are.
      Assert.True(fit.Feasible && Near(fit.Shift, Vector3.Zero), $"Feasible {fit.Feasible}, shift {fit.Shift}.");
    }

    [Fact]
    public void StairsBetweenWalls_ThickestPartOfAWall_Counts()
    {
      // Arrange: A 0.2 m wall whose last cell is 0.6 m thick.
      var editor = TestMaps.Stairs.CreateEditor(2);
      foreach (var (thickness, start, length) in new[] { (0.2f, 0, 3), (0.6f, 3, 1) })
      {
        var type = editor.AddBoundaryType(new LilBoundaryTypeSpec
        {
          Key = $"wall.{start}", Kind = EnBoundaryKind.Wall, Flags = EnBoundaryFlags.BlocksMovement, Thickness = thickness,
        });
        editor.FillFaces(TestMaps.Stairs.Space, new LilFaceRect(EnDimension.X, 0, start, 0, length, 3), new LilFace(type, 0, 0, 0));
      }

      // Act: Size stairs beside the wall, on its east side.
      var outer = FeatureSizing.StairsBetweenWalls(editor.Map, TestMaps.Stairs.Space, new LilBox(default, new LilPoint(1, 4, 3)), EnDir.N);

      // Assert: Off the thickest part: half of 0.6 m.
      Assert.True(outer is { } found && Near(found.Min, new Vector3(0.3f, 0f, 0f)), $"{outer}.");
    }

    [Fact]
    public void StairsBetweenWalls_BesideAWindow_EndAtItsFrame()
    {
      // Arrange: A 0.5 m wall with a window in one cell, whose frame stands out 0.02 m.
      var (map, box) = Hall(EnDir.N, 1, 0.5f, 0f);
      new LevelMapEditor(map, 1L).AddOpening(new LilOpeningSpec
      {
        SpaceId = TestMaps.Stairs.Space, Rect = new LilFaceRect(EnDimension.X, First, 2, 1, 1, 1), Kind = EnOpeningKind.Window, FrameProtrusion = 0.02f,
      });

      // Act: Size the stairs.
      var outer = FeatureSizing.StairsBetweenWalls(map, TestMaps.Stairs.Space, box, EnDir.N);

      // Assert: Half the wall plus the frame.
      Assert.True(outer is { } found && Near(found.Min, new Vector3(0.27f, 0f, 0f)), $"{outer}.");
    }

    [Fact]
    public void StairsBetweenWalls_ABoundaryThatLetsThePlayerThrough_TakesNoWidth()
    {
      // Arrange: A 0.5 m boundary that blocks only sight.
      var (map, box) = Hall(EnDir.N, 1, 0.5f, 0f, EnBoundaryFlags.BlocksSight);

      // Act: Size the stairs.
      var outer = FeatureSizing.StairsBetweenWalls(map, TestMaps.Stairs.Space, box, EnDir.N);

      // Assert: The whole cell.
      Assert.True(outer is { } found && Near(found.Min, Vector3.Zero) && Near(found.Max, new Vector3(1f, 4f, 3f)), $"{outer}.");
    }

    [Fact]
    public void StairsBetweenWalls_NoWidthLeft_IsNull()
    {
      // Arrange: Two 0.9 m walls, then one made 1.1 m thick raw, so their surfaces meet.
      var (map, box) = Hall(EnDir.N, 1, 0.9f, 0.9f);
      map.BoundaryTypes[^1].Thickness = 1.1f;

      // Act: Size the stairs.
      var outer = FeatureSizing.StairsBetweenWalls(map, TestMaps.Stairs.Space, box, EnDir.N);

      // Assert: 0.45 + 0.55 m leave nothing.
      Assert.True(outer is null, $"{outer}.");
    }
  }

  /// <summary>Ladders on a wall.</summary>
  public sealed class LadderTests
  {
    /// <summary>A three-cell ladder column.</summary>
    private static readonly LilBox Column = new(new LilPoint(4, -2, 1), new LilPoint(1, 1, 3));

    [Theory]
    [InlineData(EnMount.XMinus, 0f, 0.3f, 0.2f, 0.7f)]
    [InlineData(EnMount.XPlus, 0.8f, 0.3f, 1f, 0.7f)]
    [InlineData(EnMount.YMinus, 0.3f, 0f, 0.7f, 0.2f)]
    [InlineData(EnMount.YPlus, 0.3f, 0.8f, 0.7f, 1f)]
    public void LadderOnWall_IsCenteredAlongTheWall_AndStartsAtIt(EnMount mount, float minX, float minY, float maxX, float maxY)
    {
      // Act: 0.4 m wide, 0.2 m deep.
      var (min, max) = FeatureSizing.LadderOnWall(Column, mount, 0.4f, 0.2f);

      // Assert: Centered in the 1 m cell, its back on the wall's plane, as high as the column.
      Assert.True(Near(min, new Vector3(minX, minY, 0f)) && Near(max, new Vector3(maxX, maxY, 3f)), $"{mount}: {min}..{max}.");
    }

    [Fact]
    public void LadderOnWall_AsWideAndDeepAsItsBox_FillsIt()
    {
      // Act: 1 m wide, 1 m deep.
      var (min, max) = FeatureSizing.LadderOnWall(Column, EnMount.XPlus, 1f, 1f);

      // Assert: The largest measures are allowed.
      Assert.True(Near(min, Vector3.Zero) && Near(max, new Vector3(1f, 1f, 3f)), $"{min}..{max}.");
    }

    [Theory]
    [InlineData(EnMount.Floor, 0.4f, 0.2f)]
    [InlineData(EnMount.Ceiling, 0.4f, 0.2f)]
    [InlineData(EnMount.XMinus, 0f, 0.2f)]
    [InlineData(EnMount.XMinus, 1.1f, 0.2f)]
    [InlineData(EnMount.XMinus, float.NaN, 0.2f)]
    [InlineData(EnMount.XMinus, 0.4f, 0f)]
    [InlineData(EnMount.XMinus, 0.4f, 1.1f)]
    public void LadderOnWall_BadInput_Throws(EnMount mount, float width, float depth)
    {
      // Act/Assert: A mount that is no wall, or a width or depth outside the cell, is refused.
      Assert.Throws<ArgumentOutOfRangeException>(() => FeatureSizing.LadderOnWall(Column, mount, width, depth));
    }
  }
}
