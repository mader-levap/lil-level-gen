using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Pictures.TopDown;

namespace LostInLimbo.LevelGen.Tests.Pictures.TopDown;

/// <summary>Tests of <see cref="TopDownFigure"/>: its grid and things drawn by their shape.</summary>
public sealed class TopDownFigureTests
{
  /// <summary>The translucent lines of a drawn figure.</summary>
  private static List<XElement> Lines(Figure figure) =>
    XDocument.Parse(SheetRenderer.Render(new Sheet("Title", "Subtitle", [new SheetRow("Row", [figure])], [])).Svg).Descendants()
      .Where(element => element.Name.LocalName == "line" && element.Attribute("stroke-opacity") is not null).ToList();

  /// <summary>A numeric attribute.</summary>
  private static float Number(XElement line, string name) => float.Parse(line.Attribute(name)!.Value, CultureInfo.InvariantCulture);

  [Fact]
  public void Draw_HasATranslucentLinePerMeterInside_AsOtherFiguresHaveNot()
  {
    // Arrange: A floor of 3 x 2 m with walls that reach 0.1 m beyond it.
    var floor = new SceneBox(EnBoxKind.Panel, new Vector3(-0.1f, -0.1f, 0), new Vector3(3.1f, 2.1f, 1), SceneFinish.Wall, SceneFinish.Wall, SceneFinish.Wall);

    // Act: Draw it from above, and at an angle.
    var (lines, none) = (Lines(new TopDownFigure("f", [floor])), Lines(new IsometricFigure("f", [floor])));

    // Assert: Two lines across X and one across Y, evenly apart.
    Assert.Empty(none);
    Assert.Equal(3, lines.Count);
    var acrossX = lines.Where(line => Number(line, "y1") == Number(line, "y2")).ToList();
    Assert.Equal(2, acrossX.Count);
    var meter = Number(acrossX[1], "y1") - Number(acrossX[0], "y1");
    Assert.True(MathF.Abs(Number(acrossX[0], "x2") - Number(acrossX[0], "x1") - 2 * meter) < 0.1f, "The lines cross the whole floor, 2 m.");
  }

  /// <summary>Colors of the polygons of a figure, in the order they are drawn, from the first one of a color on.</summary>
  private static List<string> ColorsFrom(Figure figure, string color) =>
    XDocument.Parse(SheetRenderer.Render(new Sheet("Title", "Subtitle", [new SheetRow("Row", [figure])], [])).Svg).Descendants()
      .Where(element => element.Name.LocalName == "polygon").Select(element => element.Attribute("fill")!.Value).SkipWhile(fill => fill != color).ToList();

  /// <summary>A box of one color.</summary>
  private static SceneBox Box(Vector3 min, Vector3 max, string color) =>
    new(EnBoxKind.Panel, min, max, SceneFinish.Custom(color), SceneFinish.Custom(color), SceneFinish.Custom(color));

  [Fact]
  public void Draw_CoversAShapeOnlyWithWhatIsHigher()
  {
    // Arrange: Two shaped things, the higher one first, on a floor; a low box and a shelf over the lower thing; a post far away.
    const string floor = "#111111", low = "#222222", shelf = "#333333", post = "#444444", thing = "#555555", higher = "#666666";
    IReadOnlyList<Vector2> square = [new(1, 1), new(2, 1), new(2, 2), new(1, 2)];
    SceneBox[] boxes =
    [
      Box(new Vector3(0, 0, -1), new Vector3(5, 5, 0), floor), Box(new Vector3(1, 1, 0), new Vector3(1.5f, 2, 0.5f), low),
      Box(new Vector3(1, 1, 1.5f), new Vector3(2, 1.3f, 1.6f), shelf), Box(new Vector3(4, 4, 0), new Vector3(5, 5, 3), post),
    ];
    var figure = new TopDownFigure("f", boxes) { Shapes = [new ShapedThing([square], 2, higher), new ShapedThing([square, square], 1, thing)] };

    // Act: Draw them.
    var colors = ColorsFrom(figure, thing);

    // Assert: Both shapes of the lower thing, the shelf again, then the higher thing, which nothing covers.
    Assert.Equal([thing, thing, shelf, higher], colors.Where((color, index) => index == 0 || color != shelf || colors[index - 1] != shelf));
  }

  [Fact]
  public void Draw_WithTurns_TurnsShapesWithTheBoxes()
  {
    // Arrange: A thing off the middle of a floor, in a figure turned once, and in one whose scene was turned before.
    var floor = Box(new Vector3(0, 0, -1), new Vector3(3, 2, 0), "#111111");
    var thing = new ShapedThing([[new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 0.5f), new Vector2(0, 0.5f)]], 1, "#222222");
    string Svg(Figure figure) => SheetRenderer.Render(new Sheet("Title", "Subtitle", [new SheetRow("Row", [figure])], [])).Svg;

    // Act/Assert: Both are drawn the same.
    Assert.Equal(Svg(new TopDownFigure("f", [floor.Turned(1)]) { Shapes = [thing.Turned(1)] }),
      Svg(new TopDownFigure("f", [floor]) { Shapes = [thing], Turns = 1 }));
  }

  [Fact]
  public void Turned_TurnsAShapeAsItsScene()
  {
    // Arrange: A thing and a box with the same corners.
    var thing = new ShapedThing([[new Vector2(1, 2), new Vector2(3, 2), new Vector2(3, 5), new Vector2(1, 5)]], 1, "#111111");
    var box = Box(new Vector3(1, 2, 0), new Vector3(3, 5, 1), "#111111");

    foreach (var turns in new[] { -1, 0, 1, 2, 3 })
    {
      // Act: Turn both.
      var (points, turned) = (thing.Turned(turns).Outlines[0], box.Turned(turns));

      // Assert: They still cover each other.
      Assert.Equal(new Vector2(turned.Min.X, turned.Min.Y), points.Aggregate(Vector2.Min));
      Assert.Equal(new Vector2(turned.Max.X, turned.Max.Y), points.Aggregate(Vector2.Max));
    }
  }
}
