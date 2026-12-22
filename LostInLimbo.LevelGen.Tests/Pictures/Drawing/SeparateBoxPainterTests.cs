using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Drawing;

/// <summary>Tests of <see cref="SeparateBoxPainter"/>: which sides are drawn, and in which order.</summary>
public sealed class SeparateBoxPainterTests
{
  /// <summary>A unit cube with its minimum corner at (x, y, z), in a finish (null for the wall's).</summary>
  private static SceneBox Cube(float x, float y, float z, string? finish = null)
  {
    finish ??= SceneFinish.Wall;
    return new(EnBoxKind.Panel, new Vector3(x, y, z), new Vector3(x + 1, y + 1, z + 1), finish, finish, finish);
  }

  /// <summary>Draw boxes from above at an angle; returns the polygons of the SVG.</summary>
  private static string[] Draw(params SceneBox[] boxes)
  {
    var canvas = new SvgCanvas();
    SeparateBoxPainter.Draw(canvas, boxes, new BoxView(EnView.Isometric, 10, Vector2.Zero));
    return canvas.ToSvg(100, 100).Split('\n').Where(line => line.StartsWith("<polygon ", StringComparison.Ordinal)).ToArray();
  }

  [Fact]
  public void Draw_TouchingCubes_KeepsTheSideBetweenThem()
  {
    // Act
    var polygons = Draw(Cube(0, 0, 0), Cube(1, 0, 0));

    // Assert: three sides each, none dashed.
    Assert.True(polygons.Length == 6, $"Expected 6 sides, got {polygons.Length}.");
    Assert.DoesNotContain(polygons, polygon => polygon.Contains("dash", StringComparison.Ordinal));
  }

  [Theory]
  [InlineData(EnPieceSides.MaxX)]
  [InlineData(EnPieceSides.MaxY)]
  [InlineData(EnPieceSides.MaxZ)]
  public void Draw_HiddenSide_IsADashedOutline(EnPieceSides side)
  {
    // Arrange: the shade that only this side has.
    var shades = Palette.Of(SceneFinish.Wall);
    var shade = side switch { EnPieceSides.MaxX => shades.Left, EnPieceSides.MaxY => shades.Right, _ => shades.Top };

    // Act
    var polygons = Draw(Cube(0, 0, 0) with { HiddenSides = side });

    // Assert
    Assert.True(polygons.Length == 3, $"Expected 3 sides, got {polygons.Length}.");
    var hidden = Assert.Single(polygons, polygon => polygon.Contains("dash", StringComparison.Ordinal));
    Assert.Contains("fill=\"none\"", hidden);
    Assert.DoesNotContain(polygons, polygon => polygon.Contains(shade, StringComparison.Ordinal));
  }

  [Fact]
  public void Draw_SidesHiddenOnTheFarEnd_ChangeNothing() =>
    Assert.True(Draw(Cube(0, 0, 0)).SequenceEqual(Draw(Cube(0, 0, 0) with { HiddenSides = EnPieceSides.MinX | EnPieceSides.MinY | EnPieceSides.MinZ })), "Sides away from the viewer aren't seen anyway.");

  [Theory]
  [InlineData(2, 0, 0)]
  [InlineData(0, 2, 0)]
  [InlineData(0, 0, 2)]
  [InlineData(1, -1, 0)]
  public void Draw_CubeInFront_IsPaintedLater(int x, int y, int z)
  {
    // Arrange: the door is in front, or beside (last case, where either order is right).
    var (behind, front) = (Cube(0, 0, 0), Cube(x, y, z, "door"));

    // Act: in both orders.
    foreach (var polygons in new[] { Draw(behind, front), Draw(front, behind) })
    {
      var isDoor = polygons.Select(polygon => new[] { Palette.Of("door").Top, Palette.Of("door").Left, Palette.Of("door").Right }.Any(shade => polygon.Contains(shade, StringComparison.Ordinal))).ToList();

      // Assert
      Assert.True(isDoor.Count(value => value) == 3 && isDoor.Count == 6, "Both cubes are drawn.");
      if (y >= 0) Assert.True(isDoor.IndexOf(true) == 3, "The one in front comes last.");
    }
  }

  [Fact]
  public void Draw_OverlappingBoxes_Throws() =>
    Assert.Contains("overlap", Assert.Throws<ArgumentException>(() => Draw(Cube(0, 0, 0), Cube(0.5f, 0.5f, 0.5f))).Message);
}
