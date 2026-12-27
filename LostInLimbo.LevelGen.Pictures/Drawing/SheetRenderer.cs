using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>A finished picture.</summary>
/// <param name="Svg">The SVG document.</param>
/// <param name="Width">Width, pixels.</param>
/// <param name="Height">Height, pixels.</param>
internal sealed record RenderedSheet(string Svg, int Width, int Height);

/// <summary>
/// Places the parts of a <see cref="Sheet"/> so that figures, close-ups and legend don't overlap, and draws them. The widths
/// of titles, headings, captions and labels are not checked. Deterministic.
/// </summary>
internal static class SheetRenderer
{
  #region Layout constants (pixels)

  /// <summary>Space left and right of everything.</summary>
  private const float PageMargin = 30;

  /// <summary>Top of the first row below a subtitle of one line.</summary>
  private const float FirstRowTop = 92;

  /// <summary>Baseline of the subtitle's first line, and the distance between two lines.</summary>
  private const float SubtitleTop = 70, SubtitleLineHeight = 20;

  /// <summary>Height of a row's title band.</summary>
  private const float BandHeight = 30;

  /// <summary>From the top of a row to its figures, below heading and caption.</summary>
  private const float FigureTop = 100;

  /// <summary>Space below a row.</summary>
  private const float RowGap = 28;

  /// <summary>Space left and right in a figure's cell, and between a figure and its close-up.</summary>
  private const float CellGap = 16;

  /// <summary>Size of a close-up's frame.</summary>
  private static readonly Vector2 CloseUpSize = new(260, 340);

  /// <summary>Height of a legend of one line, with the space below it.</summary>
  private const float LegendHeight = 50;

  /// <summary>Estimated average width of a character of the subtitle and the legend, at their font size.</summary>
  private const float CharacterWidth = 7.4f;

  /// <summary>Size of a color sample in the legend.</summary>
  private static readonly Vector2 SampleSize = new(26, 17);

  /// <summary>Space between two entries of the legend.</summary>
  private const float LegendGap = 36;

  /// <summary>Distance between two lines of a legend too wide for one.</summary>
  private const float LegendLineHeight = 30;

  /// <summary>Space between a legend's color sample and its text.</summary>
  private const float LegendTextGap = 8;

  /// <summary>Font size of the picture's title.</summary>
  private const int TitleSize = 25;

  /// <summary>Font size of row titles and headings.</summary>
  private const int HeadingSize = 17;

  /// <summary>Font size of the subtitle, captions, labels and the legend.</summary>
  private const int TextSize = 15;

  /// <summary>Baseline of the picture's title.</summary>
  private const float TitleTop = 42;

  /// <summary>Baselines of a row's title, a figure's heading and its caption, from the top of the row.</summary>
  private const float RowTitleTop = 21, HeadingTop = 56, CaptionTop = 78;

  /// <summary>Baseline of a legend entry's text, from the top of its color sample.</summary>
  private const float LegendTextTop = 14;

  /// <summary>From the end of a label's line to its text, and down to the text's baseline.</summary>
  private const float LabelTextGap = 6, LabelTextDrop = 5;

  /// <summary>Width of the frame around the enlarged part of a figure and of the line to its close-up.</summary>
  private const float CloseUpLineWidth = 1.3f;

  /// <summary>Width of a mark's outlines.</summary>
  private const float MarkLineWidth = 1.6f;

  /// <summary>Width of a label's line.</summary>
  private const float LabelLineWidth = 1.5f;

  /// <summary>Width of the frame of a color sample in the legend.</summary>
  private const float SampleLineWidth = 1.5f;

  #endregion

  /// <summary>Opacity of a mark's sides, so that the scene shows through; 0 to 1.</summary>
  private const float MarkOpacity = 0.28f;

  /// <summary>Width of the lines of a grid.</summary>
  private const float GridLineWidth = 1f;

  /// <summary>Opacity of the lines of a grid, so that they stay in the background; 0 to 1.</summary>
  private const float GridOpacity = 0.3f;

  /// <summary>Lengths of the dashes and gaps of a mark's outlines, pixels.</summary>
  private const string MarkDashes = "5 3";

  /// <summary>Draw a sheet.</summary>
  /// <param name="sheet">The sheet; needs a row, and every row a figure.</param>
  /// <returns>The picture.</returns>
  /// <exception cref="ArgumentException">
  /// A row or figure is empty, a finish has no color, or boxes to be drawn separately overlap.
  /// </exception>
  public static RenderedSheet Render(Sheet sheet)
  {
    if (sheet.Rows.Count == 0 || sheet.Rows.Any(row => row.Figures.Count == 0))
      throw new ArgumentException("A picture needs rows with figures.", nameof(sheet));
    var canvas = new SvgCanvas();
    canvas.Text(new Vector2(sheet.Width / 2f, TitleTop), sheet.Title, TitleSize, Palette.Ink, EnTextAnchor.Middle, isBold: true);
    var subtitle = Wrapped(sheet.Subtitle, (int)((sheet.Width - 2 * PageMargin) / CharacterWidth));
    for (var line = 0; line < subtitle.Count; line++)
      canvas.Text(new Vector2(sheet.Width / 2f, SubtitleTop + line * SubtitleLineHeight), subtitle[line], TextSize, Palette.Gray, EnTextAnchor.Middle);

    var cellWidth = (sheet.Width - 2 * PageMargin) / sheet.Rows.Max(row => row.Figures.Count);
    var scale = sheet.Rows.SelectMany(row => row.Figures).Min(figure => FittingScale(figure, cellWidth, sheet.FigureHeight));
    var top = FirstRowTop + (subtitle.Count - 1) * SubtitleLineHeight;
    var drawn = 0;
    foreach (var row in sheet.Rows)
    {
      canvas.Rectangle(new Vector2(PageMargin, top), new Vector2(sheet.Width - 2 * PageMargin, BandHeight), Palette.Band);
      canvas.Text(new Vector2(PageMargin + CellGap, top + RowTitleTop), row.Title, HeadingSize, Palette.Ink, isBold: true);
      var height = row.Figures.Max(figure => Height(figure, scale));
      for (var column = 0; column < row.Figures.Count; column++)
      {
        var position = new Vector2(PageMargin + column * cellWidth + CellGap, top);
        DrawFigure(canvas, row.Figures[column], $"figure{drawn++}", position, cellWidth, height, scale);
      }
      top += FigureTop + height + RowGap;
    }
    if (sheet.Legend.Count > 0)
    {
      var lines = LegendLines(sheet);
      DrawLegend(canvas, sheet, lines, top);
      top += LegendHeight + (lines.Count - 1) * LegendLineHeight;
    }
    var pageHeight = (int)MathF.Ceiling(top);
    return new RenderedSheet(canvas.ToSvg(sheet.Width, pageHeight), sheet.Width, pageHeight);
  }

  #region Figures

  /// <summary>The rectangle on the page that a figure's boxes and marks need, seen with a view.</summary>
  private static (Vector2 Min, Vector2 Max) Bounds(Figure figure, BoxView view) =>
    view.Bounds(figure.Boxes.Select(box => (box.Min, box.Max))
      .Concat(figure.Marks.Select(mark => (mark.Min, mark.Max)))
      .Select(box => Turned(box, figure.Turns)));

  /// <summary>The largest scale (pixels per meter) at which a figure fits beside its close-up in a cell.</summary>
  private static float FittingScale(Figure figure, float cellWidth, float height)
  {
    var (min, max) = Bounds(figure, new BoxView(figure.View, 1, Vector2.Zero));
    var width = cellWidth - 2 * CellGap - (figure.CloseUp is null ? 0 : CloseUpSize.X + CellGap);
    return MathF.Min(width / (max.X - min.X), height / (max.Y - min.Y));
  }

  /// <summary>Height a figure or its close-up needs, whichever is larger.</summary>
  private static float Height(Figure figure, float scale)
  {
    var (min, max) = Bounds(figure, new BoxView(figure.View, scale, Vector2.Zero));
    return MathF.Max(max.Y - min.Y, figure.CloseUp is null ? 0 : CloseUpSize.Y);
  }

  /// <summary>Draw a figure with its texts and close-up.</summary>
  /// <param name="canvas">Where to.</param>
  /// <param name="figure">The figure.</param>
  /// <param name="id">Id of its group in the document, unique; the close-up shows the group again.</param>
  /// <param name="position">Left end of its texts, at the top of its row.</param>
  /// <param name="cellWidth">Width of its cell, gaps included.</param>
  /// <param name="height">Height for figures in this row; it is centered in it.</param>
  /// <param name="scale">Pixels per meter.</param>
  private static void DrawFigure(SvgCanvas canvas, Figure figure, string id, Vector2 position, float cellWidth, float height, float scale)
  {
    canvas.Text(position + new Vector2(0, HeadingTop), figure.Heading, HeadingSize, Palette.Ink, isBold: true);
    if (figure.Caption.Length > 0) canvas.Text(position + new Vector2(0, CaptionTop), figure.Caption, TextSize, figure.CaptionColor, isBold: true);

    var (min, max) = Bounds(figure, new BoxView(figure.View, scale, Vector2.Zero));
    var top = position + new Vector2(0, FigureTop);
    var view = new BoxView(figure.View, scale, top + new Vector2(0, (height - (max.Y - min.Y)) / 2) - min);
    canvas.Group(id, () =>
    {
      var boxes = figure.Boxes.Select(box => box.Turned(figure.Turns)).ToList();
      if (figure.HasSeparateBoxes) SeparateBoxPainter.Draw(canvas, boxes, view);
      else BoxPainter.Draw(canvas, boxes, view);
      if (figure.HasGrid) DrawGrid(canvas, boxes, view);
      foreach (var mark in figure.Marks) DrawMark(canvas, mark, figure.Turns, view);
    });
    if (figure.CloseUp is { } closeUp)
    {
      var center = view.Project(Turned((closeUp.Center, closeUp.Center), figure.Turns).Min);
      var frame = new Vector2(position.X + cellWidth - 2 * CellGap - CloseUpSize.X, top.Y + (height - CloseUpSize.Y) / 2);
      var part = CloseUpSize / closeUp.Zoom;
      canvas.Line(center + new Vector2(part.X / 2, 0), frame + new Vector2(0, CloseUpSize.Y / 2), Palette.Gray, CloseUpLineWidth);
      canvas.Rectangle(center - part / 2, part, "none", Palette.Gray, CloseUpLineWidth);
      canvas.Magnified(id, center, closeUp.Zoom, frame, CloseUpSize);
    }
    foreach (var label in figure.Labels) DrawLabel(canvas, label, view.Project(Turned((label.Tip, label.Tip), figure.Turns).Min));
  }

  /// <summary>Draw a line at every whole meter between the outer ones of some boxes, both ways.</summary>
  private static void DrawGrid(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    var (minX, maxX) = ((int)MathF.Ceiling(boxes.Min(box => box.Min.X)), (int)MathF.Floor(boxes.Max(box => box.Max.X)));
    var (minY, maxY) = ((int)MathF.Ceiling(boxes.Min(box => box.Min.Y)), (int)MathF.Floor(boxes.Max(box => box.Max.Y)));
    for (var x = minX + 1; x < maxX; x++) DrawLine(new Vector3(x, minY, 0), new Vector3(x, maxY, 0));
    for (var y = minY + 1; y < maxY; y++) DrawLine(new Vector3(minX, y, 0), new Vector3(maxX, y, 0));

    void DrawLine(Vector3 from, Vector3 to) => canvas.Line(view.Project(from), view.Project(to), Palette.Gray, GridLineWidth, GridOpacity);
  }

  /// <summary>Draw a mark's visible sides.</summary>
  private static void DrawMark(SvgCanvas canvas, Mark mark, int turns, BoxView view)
  {
    var (min, max) = Turned((mark.Min, mark.Max), turns);
    foreach (var axis in view.VisibleAxes)
    {
      var (u, v) = axis switch { 0 => (1, 2), 1 => (0, 2), _ => (0, 1) };
      var corners = new Vector2[4];
      for (var corner = 0; corner < 4; corner++)
      {
        var at = max;
        at[u] = corner is 1 or 2 ? max[u] : min[u];
        at[v] = corner >= 2 ? max[v] : min[v];
        corners[corner] = view.Project(at);
      }
      canvas.Polygon(corners, mark.Color, mark.Color, MarkLineWidth, MarkOpacity, MarkDashes);
    }
  }

  /// <summary>Draw a label; its text goes away from the position it points at (<paramref name="tip"/>, on the page).</summary>
  private static void DrawLabel(SvgCanvas canvas, Label label, Vector2 tip)
  {
    var at = tip + label.Offset;
    canvas.Line(at, tip, label.Color, LabelLineWidth);
    var isLeft = label.Offset.X < 0;
    var textAt = at + new Vector2(isLeft ? -LabelTextGap : LabelTextGap, LabelTextDrop);
    canvas.Text(textAt, label.Text, TextSize, label.Color, isLeft ? EnTextAnchor.End : EnTextAnchor.Start, isBold: true);
  }

  /// <summary>A region after quarter turns.</summary>
  private static (Vector3 Min, Vector3 Max) Turned((Vector3 Min, Vector3 Max) region, int turns)
  {
    var box = new SceneBox(EnBoxKind.Panel, region.Min, region.Max, "", "", "").Turned(turns);
    return (box.Min, box.Max);
  }

  #endregion

  /// <summary>A text split at spaces into lines of at most some characters; a longer word gets a line of its own. At least one line.</summary>
  private static List<string> Wrapped(string text, int length)
  {
    var lines = new List<string> { "" };
    foreach (var word in text.Split(' '))
    {
      if (lines[^1].Length == 0) lines[^1] = word;
      else if (lines[^1].Length + 1 + word.Length <= length) lines[^1] += " " + word;
      else lines.Add(word);
    }
    return lines;
  }

  /// <summary>Estimated width of a legend entry: its sample and its text.</summary>
  private static float LegendWidth(LegendEntry entry) => SampleSize.X + LegendTextGap + entry.Text.Length * CharacterWidth;

  /// <summary>The legend's entries by line: as many on each as fit between the page margins, at least one.</summary>
  private static List<List<LegendEntry>> LegendLines(Sheet sheet)
  {
    var lines = new List<List<LegendEntry>>();
    var (line, width) = (new List<LegendEntry>(), 0f);
    foreach (var entry in sheet.Legend)
    {
      var wider = width + (line.Count > 0 ? LegendGap : 0) + LegendWidth(entry);
      if (line.Count > 0 && wider > sheet.Width - 2 * PageMargin)
      {
        lines.Add(line);
        (line, wider) = (new List<LegendEntry>(), LegendWidth(entry));
      }
      line.Add(entry);
      width = wider;
    }
    lines.Add(line);
    return lines;
  }

  /// <summary>Draw the legend from a height on the page down, each line centered.</summary>
  private static void DrawLegend(SvgCanvas canvas, Sheet sheet, IReadOnlyList<List<LegendEntry>> lines, float top)
  {
    foreach (var line in lines)
    {
      var x = (sheet.Width - line.Sum(LegendWidth) - (line.Count - 1) * LegendGap) / 2;
      foreach (var entry in line)
      {
        canvas.Rectangle(new Vector2(x, top), SampleSize, entry.Fill, entry.Stroke, SampleLineWidth);
        canvas.Text(new Vector2(x + SampleSize.X + LegendTextGap, top + LegendTextTop), entry.Text, TextSize, Palette.Ink);
        x += LegendWidth(entry) + LegendGap;
      }
      top += LegendLineHeight;
    }
  }
}
