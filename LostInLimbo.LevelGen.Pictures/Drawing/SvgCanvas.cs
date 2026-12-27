using System.Globalization;
using System.Numerics;
using System.Security;
using System.Text;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>Which part of a text lies at its position.</summary>
internal enum EnTextAnchor
{
  /// <summary>Its start: the text goes on to the right.</summary>
  Start,

  /// <summary>Its middle.</summary>
  Middle,

  /// <summary>Its end: the text lies to the left.</summary>
  End,
}

/// <summary>
/// Collects SVG elements; positions and widths in pixels, Y down. Later elements cover earlier ones. The same calls give the
/// same document.
/// </summary>
internal sealed class SvgCanvas
{
  /// <summary>The elements so far, one per line.</summary>
  private readonly StringBuilder _body = new();

  /// <summary>Number of <see cref="Clipped"/> parts so far; it makes their ids unique.</summary>
  private int _clippedParts;

  /// <summary>A polygon.</summary>
  /// <param name="points">Its corners in order.</param>
  /// <param name="fill">Color inside, or <c>none</c>.</param>
  /// <param name="stroke">Color of the outline.</param>
  /// <param name="strokeWidth">Width of the outline.</param>
  /// <param name="opacity">Opacity of the inside, 0 to 1; the outline is always opaque.</param>
  /// <param name="dashes">Lengths of the outline's dashes and gaps, separated by spaces; null for a full line.</param>
  public void Polygon(IEnumerable<Vector2> points, string fill, string stroke, float strokeWidth, float opacity = 1, string? dashes = null) =>
    Line($"<polygon points=\"{string.Join(' ', points.Select(point => $"{Number(point.X)},{Number(point.Y)}"))}\" " +
      $"fill=\"{fill}\"{Opacity(opacity)} stroke=\"{stroke}\" stroke-width=\"{Number(strokeWidth)}\"{Dashes(dashes)}/>");

  /// <summary>A line with round ends; its opacity is from 0 to 1.</summary>
  public void Line(Vector2 from, Vector2 to, string stroke, float width, float opacity = 1) =>
    Line($"<line x1=\"{Number(from.X)}\" y1=\"{Number(from.Y)}\" x2=\"{Number(to.X)}\" y2=\"{Number(to.Y)}\" " +
      $"stroke=\"{stroke}\" stroke-width=\"{Number(width)}\"{(opacity < 1 ? $" stroke-opacity=\"{Number(opacity)}\"" : "")} stroke-linecap=\"round\"/>");

  /// <summary>A rectangle from its top left corner; without an outline unless a stroke is given.</summary>
  public void Rectangle(Vector2 position, Vector2 size, string fill, string stroke = "none", float strokeWidth = 1) =>
    Line($"<rect {Box(position, size)} fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{Number(strokeWidth)}\"/>");

  /// <summary>A text on one line, its baseline at the position. Pass it unescaped: this escapes what XML needs.</summary>
  public void Text(Vector2 position, string text, int size, string fill, EnTextAnchor anchor = EnTextAnchor.Start, bool isBold = false) =>
    Line($"<text x=\"{Number(position.X)}\" y=\"{Number(position.Y)}\" font-size=\"{size}\" fill=\"{fill}\" " +
      $"text-anchor=\"{anchor.ToString().ToLowerInvariant()}\" font-weight=\"{(isBold ? "bold" : "normal")}\">{SecurityElement.Escape(text)}</text>");

  /// <summary>Draw something as a group that <see cref="Magnified"/> can show again.</summary>
  public void Group(string id, Action draw)
  {
    Line($"<g id=\"{id}\">");
    draw();
    Line("</g>");
  }

  /// <summary>Draw something, but show only what lies in a rectangle.</summary>
  /// <param name="position">Top left corner of the rectangle.</param>
  /// <param name="size">Its size.</param>
  /// <param name="draw">Draws it.</param>
  public void Clipped(Vector2 position, Vector2 size, Action draw)
  {
    var id = $"part{_clippedParts++}";
    Line($"<clipPath id=\"{id}\"><rect {Box(position, size)}/></clipPath>");
    Line($"<g clip-path=\"url(#{id})\">");
    draw();
    Line("</g>");
  }

  /// <summary>Show a group again, enlarged about a point, cut to a frame.</summary>
  /// <param name="id">Id of the group.</param>
  /// <param name="center">The point of the group in the middle of the frame.</param>
  /// <param name="zoom">Enlargement.</param>
  /// <param name="position">Top left corner of the frame.</param>
  /// <param name="size">Size of the frame.</param>
  public void Magnified(string id, Vector2 center, float zoom, Vector2 position, Vector2 size)
  {
    var shift = position + size / 2 - center * zoom;
    Line($"<clipPath id=\"{id}-frame\"><rect {Box(position, size)}/></clipPath>");
    Rectangle(position, size, "#fff");
    Line($"<g clip-path=\"url(#{id}-frame)\"><use href=\"#{id}\" transform=\"translate({Number(shift.X)} {Number(shift.Y)}) scale({Number(zoom)})\"/></g>");
    Rectangle(position, size, "none", Palette.Gray, 1.5f);
  }

  /// <summary>The whole document.</summary>
  /// <param name="width">Width, pixels.</param>
  /// <param name="height">Height, pixels.</param>
  public string ToSvg(int width, int height) =>
    $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" width=\"{width}\" height=\"{height}\" " +
    $"font-family=\"Segoe UI, Arial, sans-serif\">\n" +
    $"<rect width=\"{width}\" height=\"{height}\" fill=\"#fff\"/>\n{_body}</svg>\n";

  /// <summary>Add an element.</summary>
  private void Line(string element) => _body.Append(element).Append('\n');

  /// <summary>Position and size attributes.</summary>
  private static string Box(Vector2 position, Vector2 size) =>
    $"x=\"{Number(position.X)}\" y=\"{Number(position.Y)}\" width=\"{Number(size.X)}\" height=\"{Number(size.Y)}\"";

  /// <summary>The attribute for the opacity of the inside, when not opaque.</summary>
  private static string Opacity(float opacity) => opacity < 1 ? $" fill-opacity=\"{Number(opacity)}\"" : "";

  /// <summary>The dash attribute, when there is one.</summary>
  private static string Dashes(string? dashes) => dashes is null ? "" : $" stroke-dasharray=\"{dashes}\"";

  /// <summary>A number with at most two decimals, never "-0".</summary>
  private static string Number(float value) => (MathF.Round(value, 2) + 0f).ToString("0.##", CultureInfo.InvariantCulture);
}
