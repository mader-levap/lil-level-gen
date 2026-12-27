using System.Globalization;
using System.Numerics;
using System.Text;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>
/// Text form of scenes' boxes, to keep those of one library version for a picture drawn with another: one box per line,
/// its fields separated by spaces (scene, kind, minimum and maximum corner in meters, finishes of X, Y and Z). Piece
/// numbers and hidden sides are not kept.
/// </summary>
internal static class BoxFile
{
  /// <summary>Fields per line.</summary>
  private const int FieldCount = 11;

  /// <summary>Write boxes.</summary>
  /// <param name="scenes">Boxes by scene name; names and finishes have no white space.</param>
  /// <returns>The text; scenes in name order.</returns>
  public static string Write(IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> scenes)
  {
    var text = new StringBuilder();
    foreach (var (name, boxes) in scenes.OrderBy(scene => scene.Key, StringComparer.Ordinal))
      foreach (var box in boxes)
        text.Append(string.Create(CultureInfo.InvariantCulture,
          $"{name} {box.Kind} {box.Min.X} {box.Min.Y} {box.Min.Z} {box.Max.X} {box.Max.Y} {box.Max.Z} {box.FinishX} {box.FinishY} {box.FinishZ}\n"));
    return text.ToString();
  }

  /// <summary>Read boxes back.</summary>
  /// <param name="text">What <see cref="Write"/> returned.</param>
  /// <returns>Boxes by scene name, each scene's in their order. Empty lines are skipped.</returns>
  /// <exception cref="FormatException">A line isn't a box; the message has its number, counted from 1.</exception>
  public static IReadOnlyDictionary<string, IReadOnlyList<SceneBox>> Read(string text)
  {
    var scenes = new Dictionary<string, List<SceneBox>>();
    var lines = text.Split('\n');
    for (var index = 0; index < lines.Length; index++)
    {
      var line = lines[index].Trim();
      if (line.Length == 0) continue;
      var fields = line.Split(' ');
      var numbers = new float[6];
      var isValid = fields.Length == FieldCount && Enum.IsDefined(typeof(EnBoxKind), fields[1]); // by name, not by number
      for (var at = 0; isValid && at < numbers.Length; at++)
        isValid = float.TryParse(fields[2 + at], NumberStyles.Float, CultureInfo.InvariantCulture, out numbers[at]) && float.IsFinite(numbers[at]);
      if (!isValid) throw new FormatException($"Line {index + 1} of the box file is not a box: '{line}'.");
      if (!scenes.TryGetValue(fields[0], out var boxes)) scenes.Add(fields[0], boxes = []);
      boxes.Add(new SceneBox(Enum.Parse<EnBoxKind>(fields[1]), new Vector3(numbers[0], numbers[1], numbers[2]), new Vector3(numbers[3], numbers[4], numbers[5]),
        fields[8], fields[9], fields[10]));
    }
    return scenes.ToDictionary(scene => scene.Key, scene => (IReadOnlyList<SceneBox>)scene.Value);
  }
}
