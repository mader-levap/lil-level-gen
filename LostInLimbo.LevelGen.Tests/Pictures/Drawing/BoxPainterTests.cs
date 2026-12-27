using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Pictures.TopDown;

namespace LostInLimbo.LevelGen.Tests.Pictures.Drawing;

/// <summary>Tests of <see cref="BoxPainter"/>: which sides and lines are drawn.</summary>
public sealed class BoxPainterTests
{
  /// <summary>The view of most tests.</summary>
  private static readonly BoxView Isometric = new IsometricView(10, Vector2.Zero);

  /// <summary>A unit cube with its minimum corner at (x, y, z), in a finish (null for the wall's).</summary>
  private static SceneBox Cube(float x, float y, float z, string? finish = null)
  {
    finish ??= SceneFinish.Wall;
    return new(EnBoxKind.Panel, new Vector3(x, y, z), new Vector3(x + 1, y + 1, z + 1), finish, finish, finish);
  }

  /// <summary>Draw boxes; returns the SVG's elements.</summary>
  private static string[] Draw(BoxView view, params SceneBox[] boxes)
  {
    var canvas = new SvgCanvas();
    BoxPainter.Draw(canvas, boxes, view);
    return canvas.ToSvg(100, 100).Split('\n');
  }

  /// <summary>Number of elements of a kind, with a text in them.</summary>
  private static int Count(string[] svg, string element, string with = "") =>
    svg.Count(line => line.StartsWith($"<{element} ", StringComparison.Ordinal) && line.Contains(with, StringComparison.Ordinal));

  [Fact]
  public void Draw_Cube_HasThreeOutlinedSidesInTheirShades()
  {
    // Act: Draw one cube.
    var svg = Draw(Isometric, Cube(0, 0, 0));

    // Assert: Three sides, one per shade, with four edges each.
    var shades = Palette.Of(SceneFinish.Wall);
    Assert.True(Count(svg, "polygon") == 3, "Top, left and right side are drawn, nothing else.");
    foreach (var shade in new[] { shades.Top, shades.Left, shades.Right })
      Assert.True(Count(svg, "polygon", $"fill=\"{shade}\"") == 1, $"One side is {shade}.");
    Assert.True(Count(svg, "line") == 12, "Every side has its four edges.");
  }

  [Theory]
  [InlineData(1, 0, 0)]
  [InlineData(0, 1, 0)]
  [InlineData(0, 0, 1)]
  public void Draw_TwoTouchingCubes_LeavesOutTheSideBetweenThem(int x, int y, int z)
  {
    // Act: Draw two cubes that share a side.
    var svg = Draw(Isometric, Cube(0, 0, 0), Cube(x, y, z));

    // Assert: 6 sides less the one between; no line where the two go on in one plane (2 planes, seen from both cubes).
    Assert.True(Count(svg, "polygon") == 5, $"Expected 5 sides, got {Count(svg, "polygon")}.");
    Assert.True(Count(svg, "line") == 5 * 4 - 4, $"Expected 16 lines, got {Count(svg, "line")}.");
  }

  [Fact]
  public void Draw_TwoTouchingCubesOfTwoColors_HasALineBetweenThem()
  {
    // Act: Draw two cubes side by side, each in its own finish.
    var svg = Draw(Isometric, Cube(0, 0, 0), Cube(1, 0, 0, SceneFinish.Floor));

    // Assert: 5 sides, each with all four edges.
    Assert.True(Count(svg, "line") == 5 * 4, $"Expected 20 lines, got {Count(svg, "line")}.");
  }

  [Fact]
  public void Draw_Step_HasALineWhereTheHigherPartStands()
  {
    // Act: A cube on another, and one in front of them on the ground, all of one color.
    var svg = Draw(Isometric, Cube(0, 0, 0), Cube(0, 0, 1), Cube(1, 0, 0));

    // Assert: On the right the three go on in one plane (3 + 2 + 3 lines); the other two tops and two fronts have all four.
    Assert.True(Count(svg, "line") == 4 * 4 + 8, $"Expected 24 lines, got {Count(svg, "line")}.");
  }

  [Fact]
  public void Draw_FinishPerAxis_ColorsEachSide()
  {
    // Arrange: A wall cube with the floor's finish on Z and the door's on Y.
    var box = Cube(0, 0, 0) with { FinishZ = SceneFinish.Floor, FinishY = "door" };

    // Act: Draw it.
    var svg = Draw(Isometric, box);

    // Assert: Each side has the finish of its axis.
    Assert.True(Count(svg, "polygon", Palette.Of(SceneFinish.Floor).Top) == 1, "The top is the floor's.");
    Assert.True(Count(svg, "polygon", Palette.Of(SceneFinish.Wall).Left) == 1, "The side toward X is the wall's.");
    Assert.True(Count(svg, "polygon", Palette.Of("door").Right) == 1, "The side toward Y is the door's.");
  }

  [Fact]
  public void Draw_CubeInFront_IsPaintedLater()
  {
    // Arrange: The second cube hides the first from this view, though they don't touch.
    var (behind, front) = (Cube(0, 0, 0), Cube(2, 2, 2, "door"));

    // Act: In both orders.
    foreach (var svg in new[] { Draw(Isometric, behind, front), Draw(Isometric, front, behind) })
    {
      var last = Array.FindLastIndex(svg, line => line.Contains(Palette.Of(SceneFinish.Wall).Top, StringComparison.Ordinal));
      var first = Array.FindIndex(svg, line => line.Contains(Palette.Of("door").Top, StringComparison.Ordinal));

      // Assert: The order given doesn't matter: the front cube comes last.
      Assert.True(last < first, "The cube in front must be painted over the one behind.");
    }
  }

  [Fact]
  public void Draw_OverlappingBoxes_ShowTheFirst()
  {
    // Act: Two boxes in the same place.
    var svg = Draw(Isometric, Cube(0, 0, 0, "door"), Cube(0, 0, 0));

    // Assert: Three sides, in the first one's finish.
    Assert.True(Count(svg, "polygon", Palette.Of("door").Top) == 1 && Count(svg, "polygon") == 3, "Only the first box is seen.");
  }

  [Fact]
  public void Draw_FromAbove_HasTopsOnly()
  {
    // Act: Two cubes apart, seen from above.
    var svg = Draw(new TopDownView(10, Vector2.Zero), Cube(0, 0, 0), Cube(3, 0, 0));

    // Assert: Nothing but their tops.
    Assert.True(Count(svg, "polygon") == 2 && Count(svg, "polygon", Palette.Of(SceneFinish.Wall).Top) == 2, "One top per cube.");
  }

  [Fact]
  public void Draw_UnknownFinish_Throws() =>
    // Act/Assert: The error names the finish.
    Assert.Contains("velvet", Assert.Throws<ArgumentException>(() => Draw(Isometric, Cube(0, 0, 0, "velvet"))).Message);
}
