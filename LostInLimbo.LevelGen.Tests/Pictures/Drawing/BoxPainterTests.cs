using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Drawing;

/// <summary>Tests of <see cref="BoxPainter"/>: which sides and lines are drawn.</summary>
public sealed class BoxPainterTests
{
  /// <summary>A unit cube with its minimum corner at (x, y, z), in a finish (null for the wall's).</summary>
  private static SceneBox Cube(float x, float y, float z, string? finish = null)
  {
    finish ??= SceneFinish.Wall;
    return new(EnBoxKind.Panel, new Vector3(x, y, z), new Vector3(x + 1, y + 1, z + 1), finish, finish, finish);
  }

  /// <summary>Draw boxes; returns the SVG's elements.</summary>
  private static string[] Draw(EnView view, params SceneBox[] boxes)
  {
    var canvas = new SvgCanvas();
    BoxPainter.Draw(canvas, boxes, new BoxView(view, 10, Vector2.Zero));
    return canvas.ToSvg(100, 100).Split('\n');
  }

  /// <summary>Number of elements of a kind, with a text in them.</summary>
  private static int Count(string[] svg, string element, string with = "") => svg.Count(line => line.StartsWith($"<{element} ", StringComparison.Ordinal) && line.Contains(with, StringComparison.Ordinal));

  [Fact]
  public void Draw_Cube_HasThreeOutlinedSidesInTheirShades()
  {
    // Act
    var svg = Draw(EnView.Isometric, Cube(0, 0, 0));

    // Assert
    var shades = Palette.Of(SceneFinish.Wall);
    Assert.True(Count(svg, "polygon") == 3, "Top, left and right side are drawn, nothing else.");
    foreach (var shade in new[] { shades.Top, shades.Left, shades.Right }) Assert.True(Count(svg, "polygon", $"fill=\"{shade}\"") == 1, $"One side is {shade}.");
    Assert.True(Count(svg, "line") == 12, "Every side has its four edges.");
  }

  [Theory]
  [InlineData(1, 0, 0)]
  [InlineData(0, 1, 0)]
  [InlineData(0, 0, 1)]
  public void Draw_TwoTouchingCubes_LeavesOutTheSideBetweenThem(int x, int y, int z)
  {
    // Act
    var svg = Draw(EnView.Isometric, Cube(0, 0, 0), Cube(x, y, z));

    // Assert: 6 sides less the one between; no line where the two go on in one plane (2 planes, seen from both cubes).
    Assert.True(Count(svg, "polygon") == 5, $"Expected 5 sides, got {Count(svg, "polygon")}.");
    Assert.True(Count(svg, "line") == 5 * 4 - 4, $"Expected 16 lines, got {Count(svg, "line")}.");
  }

  [Fact]
  public void Draw_TwoTouchingCubesOfTwoColours_HasALineBetweenThem()
  {
    // Act
    var svg = Draw(EnView.Isometric, Cube(0, 0, 0), Cube(1, 0, 0, SceneFinish.Floor));

    // Assert: 5 sides, each with all four edges.
    Assert.True(Count(svg, "line") == 5 * 4, $"Expected 20 lines, got {Count(svg, "line")}.");
  }

  [Fact]
  public void Draw_Step_HasALineWhereTheHigherPartStands()
  {
    // Act: a cube on another, and one in front of them on the ground, all of one colour.
    var svg = Draw(EnView.Isometric, Cube(0, 0, 0), Cube(0, 0, 1), Cube(1, 0, 0));

    // Assert: on the right the three go on in one plane (3 + 2 + 3 lines); the other two tops and two fronts have all four.
    Assert.True(Count(svg, "line") == 4 * 4 + 8, $"Expected 24 lines, got {Count(svg, "line")}.");
  }

  [Fact]
  public void Draw_FinishPerAxis_ColoursEachSide()
  {
    // Arrange
    var box = Cube(0, 0, 0) with { FinishZ = SceneFinish.Floor, FinishY = "door" };

    // Act
    var svg = Draw(EnView.Isometric, box);

    // Assert
    Assert.True(Count(svg, "polygon", Palette.Of(SceneFinish.Floor).Top) == 1, "The top is the floor's.");
    Assert.True(Count(svg, "polygon", Palette.Of(SceneFinish.Wall).Left) == 1, "The side toward X is the wall's.");
    Assert.True(Count(svg, "polygon", Palette.Of("door").Right) == 1, "The side toward Y is the door's.");
  }

  [Fact]
  public void Draw_CubeInFront_IsPaintedLater()
  {
    // Arrange: the second cube hides the first from this view, though they don't touch.
    var (behind, front) = (Cube(0, 0, 0), Cube(2, 2, 2, "door"));

    // Act: in both orders.
    foreach (var svg in new[] { Draw(EnView.Isometric, behind, front), Draw(EnView.Isometric, front, behind) })
    {
      var last = Array.FindLastIndex(svg, line => line.Contains(Palette.Of(SceneFinish.Wall).Top, StringComparison.Ordinal));
      var first = Array.FindIndex(svg, line => line.Contains(Palette.Of("door").Top, StringComparison.Ordinal));

      // Assert
      Assert.True(last < first, "The cube in front must be painted over the one behind.");
    }
  }

  [Fact]
  public void Draw_OverlappingBoxes_ShowTheFirst()
  {
    // Act: two boxes in the same place.
    var svg = Draw(EnView.Isometric, Cube(0, 0, 0, "door"), Cube(0, 0, 0));

    // Assert: three sides, in the first one's finish.
    Assert.True(Count(svg, "polygon", Palette.Of("door").Top) == 1 && Count(svg, "polygon") == 3, "Only the first box is seen.");
  }

  [Fact]
  public void Draw_FromAbove_HasTopsOnly()
  {
    // Act: two cubes apart, seen from above.
    var svg = Draw(EnView.Top, Cube(0, 0, 0), Cube(3, 0, 0));

    // Assert: nothing but their tops.
    Assert.True(Count(svg, "polygon") == 2 && Count(svg, "polygon", Palette.Of(SceneFinish.Wall).Top) == 2, "One top per cube.");
  }

  [Fact]
  public void Draw_UnknownFinish_Throws() => Assert.Contains("velvet", Assert.Throws<ArgumentException>(() => Draw(EnView.Isometric, Cube(0, 0, 0, "velvet"))).Message);
}
