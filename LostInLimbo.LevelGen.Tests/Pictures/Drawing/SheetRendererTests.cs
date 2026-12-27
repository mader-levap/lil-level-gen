using System.Numerics;
using System.Xml.Linq;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Tests.Pictures.Drawing;

/// <summary>Tests of <see cref="SheetRenderer"/>: texts, turns, marks and what fits where.</summary>
public sealed class SheetRendererTests
{
  /// <summary>A box 3 long along X, with a finish of its own on the sides toward Y.</summary>
  private static readonly SceneBox Box = new(EnBoxKind.Panel, Vector3.Zero, new Vector3(3, 1, 1), SceneFinish.Wall, "door", SceneFinish.Wall);

  /// <summary>A sheet with one row.</summary>
  private static Sheet SheetOf(params Figure[] figures) => new("Title", "Subtitle", [new SheetRow("Row", figures)], []);

  /// <summary>The corners of every wanted polygon.</summary>
  private static List<Vector2> Points(XDocument svg, Func<XElement, bool> isWanted) =>
    (from polygon in svg.Descendants() where polygon.Name.LocalName == "polygon" && isWanted(polygon)
      from point in polygon.Attribute("points")!.Value.Split(' ')
      let parts = point.Split(',')
      select new Vector2(float.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture),
        float.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture))).ToList();

  [Fact]
  public void Render_SpecialCharacters_AreEscaped()
  {
    // Act: Parsing fails when they aren't.
    var svg = XDocument.Parse(SheetRenderer.Render(SheetOf(new Figure("a < b & \"c\"", [Box]))).Svg);

    // Assert: The figure's title is read back as it was given.
    Assert.Contains(svg.Descendants(), element => element.Name.LocalName == "text" && element.Value == "a < b & \"c\"");
  }

  [Fact]
  public void Render_Turned_ShowsTheOtherSide()
  {
    // Arrange: The side toward −Y of this box is the one toward +X after a quarter turn.
    var shades = Palette.Of("door");

    // Act: Draw the box unturned and after a quarter turn.
    var (plain, turned) = (SheetRenderer.Render(SheetOf(new Figure("f", [Box]))).Svg, SheetRenderer.Render(SheetOf(new Figure("f", [Box]) { Turns = 1 })).Svg);

    // Assert: The door's side changes from the right to the left.
    Assert.True(plain.Contains(shades.Right) && !plain.Contains(shades.Left), "Unturned, the side is on the right.");
    Assert.True(turned.Contains(shades.Left) && !turned.Contains(shades.Right), "Turned, it is on the left.");
  }

  [Fact]
  public void Render_WithAGrid_HasATranslucentLinePerMeterInside()
  {
    // Arrange: A floor of 3 x 2 m with walls that reach 0.1 m beyond it, seen from above.
    var floor = new SceneBox(EnBoxKind.Panel, new Vector3(-0.1f, -0.1f, 0), new Vector3(3.1f, 2.1f, 1), SceneFinish.Wall, SceneFinish.Wall, SceneFinish.Wall);
    var figure = new Figure("f", [floor]) { View = EnView.Top };

    // Act: Draw it with and without a grid.
    List<XElement> Lines(Figure drawn) => XDocument.Parse(SheetRenderer.Render(SheetOf(drawn)).Svg).Descendants()
      .Where(element => element.Name.LocalName == "line" && element.Attribute("stroke-opacity") is not null).ToList();
    var (lines, none) = (Lines(figure with { HasGrid = true }), Lines(figure));

    // Assert: Two lines across X and one across Y, evenly apart; none unless asked for.
    float Number(XElement line, string name) => float.Parse(line.Attribute(name)!.Value, System.Globalization.CultureInfo.InvariantCulture);
    Assert.Empty(none);
    Assert.Equal(3, lines.Count);
    var acrossX = lines.Where(line => Number(line, "y1") == Number(line, "y2")).ToList();
    Assert.Equal(2, acrossX.Count);
    var meter = Number(acrossX[1], "y1") - Number(acrossX[0], "y1");
    Assert.True(MathF.Abs(Number(acrossX[0], "x2") - Number(acrossX[0], "x1") - 2 * meter) < 0.1f, "The lines cross the whole floor, 2 m.");
  }

  [Theory]
  [InlineData(1)]
  [InlineData(3)]
  public void Render_Figures_StayInTheirCellsAndOnThePage(int count)
  {
    // Arrange: A mark reaches beyond the box; a close-up takes its own space.
    var mark = new Mark(new Vector3(-1), new Vector3(5), Palette.Red);
    var figures = Enumerable.Range(0, count).Select(_ => new Figure("f", [Box]) { Marks = [mark], CloseUp = new CloseUp(new Vector3(3, 1, 0), 2) }).ToArray();
    var sheet = SheetOf(figures) with { FigureHeight = 300 };

    // Act: Draw the sheet.
    var picture = SheetRenderer.Render(sheet);
    var svg = XDocument.Parse(picture.Svg);

    // Assert: Each figure keeps to its part of the cell, the page and the figure height.
    var groups = svg.Descendants().Where(element => element.Name.LocalName == "g" && element.Attribute("id") is not null).ToList();
    Assert.True(groups.Count == count, $"Expected {count} figures, got {groups.Count}.");
    var cellWidth = (sheet.Width - 60f) / count;
    for (var index = 0; index < count; index++)
    {
      var points = Points(svg, polygon => polygon.Parent == groups[index]);
      var (left, frameLeft) = (30 + index * cellWidth, 30 + (index + 1) * cellWidth - 260);
      Assert.True(points.All(point => point.X >= left && point.X <= frameLeft), $"Figure {index} leaves its part of the cell.");
      Assert.True(points.All(point => point.Y >= 190 && point.Y <= picture.Height), $"Figure {index} covers texts or leaves the page.");
      Assert.True(points.Max(point => point.Y) - points.Min(point => point.Y) <= 300.1f, $"Figure {index} is too high.");
    }
  }

  [Fact]
  public void Render_LongSubtitle_WrapsWithoutLosingWords()
  {
    // Arrange: A subtitle of 80 words on a narrow sheet.
    var subtitle = string.Join(' ', Enumerable.Range(0, 80).Select(index => $"word{index}"));
    var sheet = SheetOf(new Figure("f", [Box])) with { Subtitle = subtitle, Width = 800 };

    // Act: Draw it, and the same sheet with a short subtitle.
    var (picture, plain) = (SheetRenderer.Render(sheet), SheetRenderer.Render(sheet with { Subtitle = "short" }));
    var lines = XDocument.Parse(picture.Svg).Descendants().Where(element =>
      element.Name.LocalName == "text" && element.Value.StartsWith("word", StringComparison.Ordinal)).Select(element => element.Value).ToList();

    // Assert: Several lines hold every word in order, and each further line adds 20 px of height.
    Assert.True(lines.Count > 1 && lines.All(line => line.Length <= 100), $"Expected several short lines, got {lines.Count}.");
    Assert.Equal(subtitle, string.Join(' ', lines));
    Assert.True(picture.Height - plain.Height == 20 * (lines.Count - 1), "What follows moves down.");
  }

  [Fact]
  public void Render_LabelsAndLegend_AreDrawn()
  {
    // Arrange: A label to the left and one to the right of a corner, and a legend entry.
    var sheet = SheetOf(new Figure("f", [Box])
    {
      Labels = [new Label(Vector3.Zero, new Vector2(-40, 10), "left"), new Label(Vector3.Zero, new Vector2(40, 10), "right")],
    }) with { Legend = [new LegendEntry("walls", "#123456")] };

    // Act: Draw the sheet.
    var svg = SheetRenderer.Render(sheet).Svg;

    // Assert: A text goes away from its position.
    Assert.Matches("text-anchor=\"end\"[^>]*>left<", svg);
    Assert.Matches("text-anchor=\"start\"[^>]*>right<", svg);
    Assert.Contains("#123456", svg);
  }

  [Fact]
  public void Render_LegendWiderThanTheSheet_WrapsOntoMoreLines()
  {
    // Arrange: Eight entries, far wider together than a 400 px sheet; the same with one entry.
    var entries = Enumerable.Range(0, 8).Select(i => new LegendEntry($"color number {i}", $"#12345{i}")).ToList();
    var wide = SheetOf(new Figure("f", [Box])) with { Legend = entries, Width = 400 };
    var single = wide with { Legend = [entries[0]] };

    // Act: Draw the sheet with eight entries.
    var picture = SheetRenderer.Render(wide);
    var svg = XDocument.Parse(picture.Svg);

    // Assert: Every sample lies within the sheet, and the legend takes more height.
    var samples = svg.Descendants().Where(element =>
      element.Name.LocalName == "rect" && (element.Attribute("fill")?.Value.StartsWith("#12345", StringComparison.Ordinal) ?? false)).ToList();
    Assert.True(samples.Count == entries.Count, $"{samples.Count} samples drawn.");
    Assert.All(samples, sample => Assert.True(float.Parse(sample.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture) >= 0
      && float.Parse(sample.Attribute("x")!.Value, System.Globalization.CultureInfo.InvariantCulture)
      + float.Parse(sample.Attribute("width")!.Value, System.Globalization.CultureInfo.InvariantCulture) <= 400,
      $"A sample at x {sample.Attribute("x")!.Value} sticks out."));
    Assert.True(picture.Height > SheetRenderer.Render(single).Height, "The wrapped legend adds lines below.");
  }

  [Fact]
  public void Render_WithoutFigures_Throws() =>
    // Act/Assert: A sheet without rows is refused.
    Assert.Throws<ArgumentException>(() => SheetRenderer.Render(new Sheet("t", "s", [], [])));
}
