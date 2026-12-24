using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>
/// Draws boxes as one solid shape: the space is split at every box's sides, sides between two filled cells are left out, the
/// rest is painted from back to front, and lines are drawn only where the shape or the color changes.
/// </summary>
internal static class BoxPainter
{
  /// <summary>Width of outlines, pixels.</summary>
  private const float OutlineWidth = 1.2f;

  /// <summary>Width of the edge in a side's own color, pixels; it hides the seam to the next side.</summary>
  private const float SeamWidth = 0.7f;

  /// <summary>Draw boxes. Where they overlap, the first one counts.</summary>
  /// <param name="canvas">Where to.</param>
  /// <param name="boxes">The boxes; their <see cref="SceneBox.HiddenSides"/> are ignored.</param>
  /// <param name="view">From where they are seen.</param>
  public static void Draw(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    var grid = new[] { Coordinates(boxes, 0), Coordinates(boxes, 1), Coordinates(boxes, 2) };
    var cells = Fill(boxes, grid);
    // The viewer is far out toward plus on every axis. So a cell can hide another only when no index of it is smaller, and
    // sorted by the indices, in any order of the axes, it comes later.
    foreach (var cell in cells.Keys.OrderBy(cell => cell.Z).ThenBy(cell => cell.X).ThenBy(cell => cell.Y))
      foreach (var axis in view.VisibleAxes)
        if (!cells.ContainsKey(cell.Step(axis, 1))) DrawSide(canvas, cells, grid, cell, axis, view);
  }

  /// <summary>Indices of a grid cell.</summary>
  private readonly record struct GridCell(int X, int Y, int Z)
  {
    /// <summary>The index along an axis.</summary>
    public int this[int axis] => axis switch { 0 => X, 1 => Y, _ => Z };

    /// <summary>The cell some steps along an axis.</summary>
    public GridCell Step(int axis, int by) => axis switch { 0 => this with { X = X + by }, 1 => this with { Y = Y + by }, _ => this with { Z = Z + by } };
  }

  /// <summary>The sorted coordinates of every box's sides along an axis; those within the tolerance of a smaller one are left out.</summary>
  private static List<float> Coordinates(IReadOnlyList<SceneBox> boxes, int axis)
  {
    var result = new List<float>();
    foreach (var value in boxes.SelectMany(box => new[] { box.Min[axis], box.Max[axis] }).Order())
      if (result.Count == 0 || value - result[^1] > SceneBox.Tolerance) result.Add(value);
    return result;
  }

  /// <summary>The box that fills each filled cell: the first one where boxes overlap.</summary>
  private static Dictionary<GridCell, SceneBox> Fill(IReadOnlyList<SceneBox> boxes, List<float>[] grid)
  {
    var cells = new Dictionary<GridCell, SceneBox>();
    foreach (var box in boxes)
    {
      var (x0, x1) = Range(grid[0], box.Min.X, box.Max.X);
      var (y0, y1) = Range(grid[1], box.Min.Y, box.Max.Y);
      var (z0, z1) = Range(grid[2], box.Min.Z, box.Max.Z);
      for (var z = z0; z < z1; z++)
        for (var y = y0; y < y1; y++)
          for (var x = x0; x < x1; x++)
            cells.TryAdd(new GridCell(x, y, z), box);
    }
    return cells;
  }

  /// <summary>Indices of the last coordinates not above two values, within the tolerance: the coordinates the values were merged into.</summary>
  private static (int From, int To) Range(List<float> coordinates, float min, float max) =>
    (coordinates.FindLastIndex(value => value <= min + SceneBox.Tolerance), coordinates.FindLastIndex(value => value <= max + SceneBox.Tolerance));

  /// <summary>
  /// Draw the side of a cell toward plus on an axis, and an outline at each of its four edges where the shape ends or bends
  /// or the color changes.
  /// </summary>
  private static void DrawSide(SvgCanvas canvas, Dictionary<GridCell, SceneBox> cells, List<float>[] grid, GridCell cell, int axis, BoxView view)
  {
    var (u, v) = axis switch { 0 => (1, 2), 1 => (0, 2), _ => (0, 1) };
    Vector2 Corner(int alongU, int alongV)
    {
      var position = Vector3.Zero;
      position[axis] = grid[axis][cell[axis] + 1];
      position[u] = grid[u][cell[u] + alongU];
      position[v] = grid[v][cell[v] + alongV];
      return view.Project(position);
    }
    string Color(SceneBox box) => Palette.Of(box.Finish(axis)).Of(axis);
    // Nothing beside it: the shape ends or bends away. A cell in front of the one beside it: it bends toward the viewer.
    bool IsOutline(GridCell next) => !cells.TryGetValue(next, out var box) || Color(box) != Color(cells[cell]) || cells.ContainsKey(next.Step(axis, 1));

    var color = Color(cells[cell]);
    var (a, b, c, d) = (Corner(0, 0), Corner(1, 0), Corner(1, 1), Corner(0, 1));
    canvas.Polygon([a, b, c, d], color, color, SeamWidth);
    if (IsOutline(cell.Step(u, -1))) canvas.Line(a, d, Palette.Ink, OutlineWidth);
    if (IsOutline(cell.Step(u, 1))) canvas.Line(b, c, Palette.Ink, OutlineWidth);
    if (IsOutline(cell.Step(v, -1))) canvas.Line(a, b, Palette.Ink, OutlineWidth);
    if (IsOutline(cell.Step(v, 1))) canvas.Line(d, c, Palette.Ink, OutlineWidth);
  }
}
