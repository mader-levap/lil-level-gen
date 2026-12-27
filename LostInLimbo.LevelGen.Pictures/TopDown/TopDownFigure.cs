using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>A scene seen straight from above, with a faint grid of 1 m over it that ends at the scene's outer whole meters.</summary>
/// <param name="Heading">Its case.</param>
/// <param name="Boxes">What to draw; at least one box.</param>
internal sealed record TopDownFigure(string Heading, IReadOnlyList<SceneBox> Boxes) : Figure(Heading, Boxes)
{
  /// <summary>Width of the lines of a grid.</summary>
  private const float GridLineWidth = 1f;

  /// <summary>Opacity of the lines of a grid, so that they stay in the background; 0 to 1.</summary>
  private const float GridOpacity = 0.3f;

  /// <inheritdoc/>
  public override BoxView ViewAt(float scale, Vector2 origin) => new TopDownView(scale, origin);

  /// <inheritdoc/>
  public override void DrawBoxes(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    BoxPainter.Draw(canvas, boxes, view);
    DrawGrid(canvas, boxes, view);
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
}
