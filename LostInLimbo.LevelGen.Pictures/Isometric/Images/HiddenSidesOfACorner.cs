using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric.Images;

/// <summary>
/// The boxes of a room's corner pulled apart, with all sides and with only those the library doesn't call hidden. Put
/// together, both look the same.
/// </summary>
internal sealed class HiddenSidesOfACorner : IScenePicture
{
  /// <summary>Name of the only scene.</summary>
  private const string Corner = "corner";

  /// <summary>Length of the walls and height of the room, blocks.</summary>
  private const int Size = 2;

  /// <summary>How far boxes are pulled apart: their distance from the origin grows by this part of it.</summary>
  private const float Spread = 0.6f;

  /// <summary>Half a turn, in quarter turns: shows the corner from outside.</summary>
  private const int HalfTurn = 2;

  /// <inheritdoc/>
  public string Name => "hidden-sides";

  /// <inheritdoc/>
  public string Description => "The boxes of a room's corner pulled apart, with all sides and with only those that aren't hidden.";

  /// <summary>The two walls away from the corner at the origin, and the roof.</summary>
  private static IEnumerable<LilFaceRef> Front() =>
    from a in Enumerable.Range(0, Size) from b in Enumerable.Range(0, Size)
    from face in new[] { Faces.X(Size, a, b - Size), Faces.Y(a, Size, b - Size), Faces.Z(a, b, 0) } select face;

  /// <inheritdoc/>
  public IReadOnlyList<Scene> Scenes() => [new Scene(Corner).Add(Faces.House(Size, Size, Size)).Remove(Front())];

  /// <inheritdoc/>
  public Sheet Layout(PictureBoxes boxes)
  {
    var needed = PulledApart(boxes.Now(Corner));
    var all = needed.Select(box => box with { HiddenSides = EnPieceSides.None }).ToList();
    SheetRow Row(string title, int turns) => new(title,
    [
      new IsometricFigure("All sides", all) { HasSeparateBoxes = true, Turns = turns, Caption = "What whole cubes draw" },
      new IsometricFigure("Only sides that aren’t hidden", needed) { HasSeparateBoxes = true, Turns = turns, Caption = "Dashed: hidden, not drawn" },
    ]);
    return new Sheet("Hidden sides of a room’s corner",
      "Two walls and a floor of 2 × 2 blocks and the fillers between them, pulled apart. Put together, left and right look the same.",
      [Row("1. From inside the room", 0), Row("2. From outside", HalfTurn)],
      Palette.SceneLegend().Where(entry => entry.Text is "walls" or "floors" or "fundament").ToList())
    { Width = 1100, FigureHeight = 480 };
  }

  /// <summary>Boxes moved away from the origin, those of one piece together, by <see cref="Spread"/> of its middle's distance.</summary>
  private static IReadOnlyList<SceneBox> PulledApart(IReadOnlyList<SceneBox> boxes) =>
    boxes.GroupBy(box => box.Piece).SelectMany(piece =>
    {
      var min = piece.Aggregate(new Vector3(float.MaxValue), (low, box) => Vector3.Min(low, box.Min));
      var max = piece.Aggregate(new Vector3(float.MinValue), (high, box) => Vector3.Max(high, box.Max));
      return piece.Select(box => box.Moved((min + max) / 2 * Spread));
    }).ToList();
}
