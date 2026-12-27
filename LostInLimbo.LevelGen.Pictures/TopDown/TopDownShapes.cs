using System.Globalization;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Theme.Assets;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>Reads how an asset looks from above (<see cref="ThmAsset.TopDown"/>) and turns it into polygons.</summary>
internal static class TopDownShapes
{
  /// <summary>Straight pieces that stand for a quarter of a circle.</summary>
  private const int PiecesPerQuarter = 8;

  /// <summary>Slack when checking that corners fit into their rectangle, meters.</summary>
  private const float Tolerance = 1e-4f;

  /// <summary>Words of a shape without rounding: its name and four coordinates.</summary>
  private const int ShapeWords = 5;

  /// <summary>Read the shapes of an asset.</summary>
  /// <param name="text">Its text, as <see cref="ThmAsset.TopDown"/> describes it.</param>
  /// <returns>
  /// Corners of each shape in order, meters, in the asset's local frame; later shapes cover earlier ones. At least one shape.
  /// </returns>
  /// <exception cref="FormatException">The text can't be read; the message names the shape.</exception>
  public static IReadOnlyList<IReadOnlyList<Vector2>> Parse(string text) => text.Split(';').Select(ParseShape).ToList();

  /// <summary>Read one shape.</summary>
  private static IReadOnlyList<Vector2> ParseShape(string text)
  {
    var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
    if (words.Length == 0) throw new FormatException("There is an empty shape.");
    var isRectangle = words[0] == "rect";
    if (!isRectangle && words[0] != "ellipse") throw Wrong(text, "a shape is 'rect' or 'ellipse'");
    if (words.Length != ShapeWords && !(isRectangle && words.Length == ShapeWords + 1))
      throw Wrong(text, isRectangle ? "a rectangle has four coordinates and perhaps a rounding" : "an ellipse has four coordinates");

    var min = new Vector2(Number(words[1], text), Number(words[2], text));
    var max = new Vector2(Number(words[3], text), Number(words[4], text));
    if (min.X >= max.X || min.Y >= max.Y) throw Wrong(text, "its minimum is not below its maximum");
    if (!isRectangle) return Ellipse(min, max);
    var (back, front) = words.Length > ShapeWords ? Rounding(words[ShapeWords], text) : (0, 0);
    if (2 * MathF.Max(back, front) > max.X - min.X + Tolerance || back + front > max.Y - min.Y + Tolerance)
      throw Wrong(text, "its corners are rounder than it has room for");
    return Rectangle(min, max, back, front);
  }

  /// <summary>Read the radii of the back and front corners: <c>r0.04</c> for all, or <c>r0.03/0.18</c>.</summary>
  private static (float Back, float Front) Rounding(string word, string text)
  {
    var parts = word.StartsWith('r') ? word[1..].Split('/') : [];
    if (parts.Length is not (1 or 2)) throw Wrong(text, "a rounding is written like r0.04 or r0.03/0.18");
    var (back, front) = (Number(parts[0], text), Number(parts[^1], text));
    return back >= 0 && front >= 0 ? (back, front) : throw Wrong(text, "a radius is negative");
  }

  /// <summary>Read a finite number with a decimal point.</summary>
  private static float Number(string word, string text) =>
    float.TryParse(word, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number) && float.IsFinite(number)
      ? number
      : throw Wrong(text, $"'{word}' is not a number");

  /// <summary>What to throw for a wrong shape.</summary>
  private static FormatException Wrong(string text, string problem) => new($"The shape '{text.Trim()}' can't be read: {problem}.");

  /// <summary>Corners of a rectangle; its back (toward -Y) and its front (toward +Y) are rounded by radii of their own.</summary>
  private static List<Vector2> Rectangle(Vector2 min, Vector2 max, float back, float front) =>
  [
    .. Corner(new Vector2(max.X - front, max.Y - front), front, 0),
    .. Corner(new Vector2(min.X + front, max.Y - front), front, 1),
    .. Corner(new Vector2(min.X + back, min.Y + back), back, 2),
    .. Corner(new Vector2(max.X - back, min.Y + back), back, 3),
  ];

  /// <summary>Points of a rounded corner, or the corner itself without a radius.</summary>
  /// <param name="center">Center of its circle.</param>
  /// <param name="radius">Radius, 0 for a sharp corner.</param>
  /// <param name="quarter">Which quarter of the circle, counted from +X toward +Y.</param>
  private static IEnumerable<Vector2> Corner(Vector2 center, float radius, int quarter) =>
    radius <= 0
      ? [center]
      : Enumerable.Range(0, PiecesPerQuarter + 1).Select(piece => center + radius * Direction(quarter * PiecesPerQuarter + piece));

  /// <summary>Points of the ellipse that fills a rectangle.</summary>
  private static List<Vector2> Ellipse(Vector2 min, Vector2 max) =>
    Enumerable.Range(0, 4 * PiecesPerQuarter).Select(piece => (min + max) / 2 + (max - min) / 2 * Direction(piece)).ToList();

  /// <summary>Direction to a point of a circle, by the number of pieces from +X toward +Y.</summary>
  private static Vector2 Direction(int piece)
  {
    var (sin, cos) = MathF.SinCos(piece * MathF.PI / 2 / PiecesPerQuarter);
    return new Vector2(cos, sin);
  }
}
