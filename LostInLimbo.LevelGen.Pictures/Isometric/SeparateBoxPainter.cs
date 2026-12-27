using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>
/// Draws every box by itself, from back to front: the sides that aren't hidden (<see cref="SceneBox.HiddenSides"/>) filled,
/// the hidden ones as dashed outlines, through which one sees what lies behind. For boxes pulled apart; <see cref="BoxPainter"/>
/// draws boxes as one shape.
/// </summary>
internal static class SeparateBoxPainter
{
  /// <summary>Width of the outline of a drawn side, pixels.</summary>
  private const float OutlineWidth = 1.1f;

  /// <summary>Width of the outline of a hidden side, pixels.</summary>
  private const float HiddenWidth = 0.8f;

  /// <summary>Dashes of a hidden side's outline.</summary>
  private const string HiddenDashes = "4 3";

  /// <summary>Draw boxes.</summary>
  /// <param name="canvas">Where to.</param>
  /// <param name="boxes">The boxes; none may overlap another.</param>
  /// <param name="view">From where they are seen.</param>
  /// <exception cref="ArgumentException">Boxes overlap, or lie around each other so that none is the hindmost.</exception>
  public static void Draw(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    foreach (var box in FromBackToFront(boxes))
    {
      // Hidden ones first: an edge shared with a drawn side is a full line.
      foreach (var axis in view.VisibleAxes)
        if (IsHidden(box, axis)) canvas.Polygon(Side(box, axis, view), "none", Palette.Gray, HiddenWidth, dashes: HiddenDashes);
      foreach (var axis in view.VisibleAxes)
        if (!IsHidden(box, axis)) canvas.Polygon(Side(box, axis, view), Palette.Of(box.Finish(axis)).Of(axis), Palette.Ink, OutlineWidth);
    }
  }

  /// <summary>Whether the side toward plus on an axis is hidden.</summary>
  private static bool IsHidden(SceneBox box, int axis) =>
    (box.HiddenSides & axis switch { 0 => EnPieceSides.MaxX, 1 => EnPieceSides.MaxY, _ => EnPieceSides.MaxZ }) != 0;

  /// <summary>The corners of the side toward plus on an axis, on the page.</summary>
  private static Vector2[] Side(SceneBox box, int axis, BoxView view)
  {
    var (u, v) = axis switch { 0 => (1, 2), 1 => (0, 2), _ => (0, 1) };
    var corners = new Vector2[4];
    for (var corner = 0; corner < corners.Length; corner++)
    {
      var at = box.Max;
      if (corner is 0 or 3) at[u] = box.Min[u];
      if (corner < 2) at[v] = box.Min[v];
      corners[corner] = view.Project(at);
    }
    return corners;
  }

  /// <summary>The boxes sorted so that none comes before one it can hide; otherwise in their order.</summary>
  private static IEnumerable<SceneBox> FromBackToFront(IReadOnlyList<SceneBox> boxes)
  {
    var left = boxes.ToList();
    while (left.Count > 0)
    {
      var hindmost = left.FindIndex(box => left.All(other => ReferenceEquals(other, box) || IsBehind(box, other)));
      if (hindmost < 0) throw new ArgumentException("Boxes overlap or have no order from back to front.", nameof(boxes));
      yield return left[hindmost];
      left.RemoveAt(hindmost);
    }
  }

  /// <summary>Whether a box can't hide another one: on some axis it ends before the other begins, or where it begins.</summary>
  private static bool IsBehind(SceneBox box, SceneBox other)
  {
    for (var axis = 0; axis < 3; axis++)
      if (box.Max[axis] <= other.Min[axis] + SceneBox.Tolerance) return true;
    return false;
  }
}
