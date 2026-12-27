using System.Globalization;
using System.Numerics;
using System.Xml.Linq;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Isometric;
using LostInLimbo.LevelGen.Pictures.Scenes;
using LostInLimbo.LevelGen.Pictures.TopDown;

namespace LostInLimbo.LevelGen.Tests.Pictures.TopDown;

/// <summary>Tests of <see cref="TopDownFigure"/>: its grid.</summary>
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
}
