using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>A scene seen straight from above, with a faint grid of 1 m over it that ends at the scene's outer whole meters.</summary>
/// <param name="Heading">Its case.</param>
/// <param name="Boxes">What to draw; at least one box.</param>
internal sealed record TopDownFigure(string Heading, IReadOnlyList<SceneBox> Boxes) : Figure(Heading, Boxes)
{
  /// <summary>A figure of a room.</summary>
  /// <param name="heading">Its case.</param>
  /// <param name="plan">What the room shows.</param>
  public TopDownFigure(string heading, RoomPlan plan) : this(heading, plan.Boxes) => Shapes = plan.Shapes;

  /// <summary>Width of the lines of a grid.</summary>
  private const float GridLineWidth = 1f;

  /// <summary>Opacity of the lines of a grid, so that they stay in the background; 0 to 1.</summary>
  private const float GridOpacity = 0.3f;

  /// <summary>How far around a shape things are drawn again, pixels: enough for the outer half of its outline.</summary>
  private const float ShapeMargin = BoxPainter.OutlineWidth;

  /// <summary>How far around a shape boxes are looked for, meters, so that no cut through a wall shows beside the shape.</summary>
  private const float NeighborDistance = 0.2f;

  /// <summary>Things drawn by their shape; they don't count for the size of the figure, so they lie within its boxes.</summary>
  public IReadOnlyList<ShapedThing> Shapes { get; init; } = [];

  /// <inheritdoc/>
  public override BoxView ViewAt(float scale, Vector2 origin) => new TopDownView(scale, origin);

  /// <inheritdoc/>
  public override void DrawBoxes(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    BoxPainter.Draw(canvas, boxes, view);
    foreach (var thing in Shapes.OrderBy(thing => thing.Top)) DrawShape(canvas, thing.Turned(Turns), boxes, view);
    DrawGrid(canvas, boxes, view);
  }

  /// <summary>Draw a thing by its shape over the boxes, and then again the boxes higher than it, where they cover it.</summary>
  private static void DrawShape(SvgCanvas canvas, ShapedThing thing, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    var points = thing.Outlines.SelectMany(outline => outline).ToList();
    var (min, max) = (points.Aggregate(Vector2.Min), points.Aggregate(Vector2.Max));
    foreach (var outline in thing.Outlines)
      canvas.Polygon(outline.Select(point => view.Project(new Vector3(point, 0))), Palette.Of(SceneFinish.Custom(thing.Color)).Top, Palette.Ink,
        BoxPainter.OutlineWidth);

    var higher = boxes.Where(box => box.Max.Z > thing.Top + SceneBox.Tolerance
      && box.Max.X > min.X - NeighborDistance && box.Min.X < max.X + NeighborDistance
      && box.Max.Y > min.Y - NeighborDistance && box.Min.Y < max.Y + NeighborDistance).ToList();
    if (higher.Count == 0) return;
    var (low, high) = view.Bounds([(new Vector3(min, 0), new Vector3(max, 0))]);
    var margin = new Vector2(ShapeMargin);
    canvas.Clipped(low - margin, high - low + 2 * margin, () => BoxPainter.Draw(canvas, higher, view));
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
