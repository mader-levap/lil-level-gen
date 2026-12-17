using System.Globalization;
using System.Numerics;
using System.Security;
using System.Text;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>Where a text starts from its position.</summary>
internal enum EnTextAnchor
{
  /// <summary>It starts there.</summary>
  Start,

  /// <summary>It is centred there.</summary>
  Middle,

  /// <summary>It ends there.</summary>
  End,
}

/// <summary>Collects SVG elements; positions in pixels, Y down. The same calls give the same text.</summary>
internal sealed class SvgCanvas
{
  /// <summary>The elements so far, one per line.</summary>
  private readonly StringBuilder _body = new();

  /// <summary>A filled polygon.</summary>
  public void Polygon(IEnumerable<Vector2> points, string fill, string stroke, float strokeWidth, float opacity = 1, string? dashes = null) =>
    Line($"<polygon points=\"{string.Join(' ', points.Select(point => $"{Number(point.X)},{Number(point.Y)}"))}\" fill=\"{fill}\"{Opacity(opacity)} stroke=\"{stroke}\" stroke-width=\"{Number(strokeWidth)}\"{Dashes(dashes)}/>");

  /// <summary>A line with round ends.</summary>
  public void Line(Vector2 from, Vector2 to, string stroke, float width) =>
    Line($"<line x1=\"{Number(from.X)}\" y1=\"{Number(from.Y)}\" x2=\"{Number(to.X)}\" y2=\"{Number(to.Y)}\" stroke=\"{stroke}\" stroke-width=\"{Number(width)}\" stroke-linecap=\"round\"/>");

  /// <summary>A rectangle.</summary>
  public void Rectangle(Vector2 position, Vector2 size, string fill, string stroke = "none", float strokeWidth = 1) =>
    Line($"<rect {Box(position, size)} fill=\"{fill}\" stroke=\"{stroke}\" stroke-width=\"{Number(strokeWidth)}\"/>");

  /// <summary>A text on one line; its characters need no escaping.</summary>
  public void Text(Vector2 position, string text, int size, string fill, EnTextAnchor anchor = EnTextAnchor.Start, bool isBold = false) =>
    Line($"<text x=\"{Number(position.X)}\" y=\"{Number(position.Y)}\" font-size=\"{size}\" fill=\"{fill}\" text-anchor=\"{anchor.ToString().ToLowerInvariant()}\" font-weight=\"{(isBold ? "bold" : "normal")}\">{SecurityElement.Escape(text)}</text>");

  /// <summary>Draw something as a group that <see cref="Magnified"/> can show again.</summary>
  public void Group(string id, Action draw)
  {
    Line($"<g id=\"{id}\">");
    draw();
    Line("</g>");
  }

  /// <summary>Show a group again, enlarged about a point, cut to a frame.</summary>
  /// <param name="id">The group.</param>
  /// <param name="centre">The point of the group in the middle of the frame.</param>
  /// <param name="zoom">Enlargement.</param>
  /// <param name="position">Top left corner of the frame.</param>
  /// <param name="size">Size of the frame.</param>
  public void Magnified(string id, Vector2 centre, float zoom, Vector2 position, Vector2 size)
  {
    var shift = position + size / 2 - centre * zoom;
    Line($"<clipPath id=\"{id}-frame\"><rect {Box(position, size)}/></clipPath>");
    Rectangle(position, size, "#fff");
    Line($"<g clip-path=\"url(#{id}-frame)\"><use href=\"#{id}\" transform=\"translate({Number(shift.X)} {Number(shift.Y)}) scale({Number(zoom)})\"/></g>");
    Rectangle(position, size, "none", Palette.Grey, 1.5f);
  }

  /// <summary>The whole document.</summary>
  /// <param name="width">Width, pixels.</param>
  /// <param name="height">Height, pixels.</param>
  public string ToSvg(int width, int height) =>
    $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width} {height}\" width=\"{width}\" height=\"{height}\" font-family=\"Segoe UI, Arial, sans-serif\">\n<rect width=\"{width}\" height=\"{height}\" fill=\"#fff\"/>\n{_body}</svg>\n";

  /// <summary>Add an element.</summary>
  private void Line(string element) => _body.Append(element).Append('\n');

  /// <summary>Position and size attributes.</summary>
  private static string Box(Vector2 position, Vector2 size) =>
    $"x=\"{Number(position.X)}\" y=\"{Number(position.Y)}\" width=\"{Number(size.X)}\" height=\"{Number(size.Y)}\"";

  /// <summary>The opacity attribute, when not opaque.</summary>
  private static string Opacity(float opacity) => opacity < 1 ? $" fill-opacity=\"{Number(opacity)}\"" : "";

  /// <summary>The dash attribute, when there is one.</summary>
  private static string Dashes(string? dashes) => dashes is null ? "" : $" stroke-dasharray=\"{dashes}\"";

  /// <summary>A number with at most two decimals, never "-0".</summary>
  private static string Number(float value) => (MathF.Round(value, 2) + 0f).ToString("0.##", CultureInfo.InvariantCulture);
}
