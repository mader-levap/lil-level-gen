using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>A whole picture: titles, rows of figures and a legend. <see cref="SheetRenderer"/> places them.</summary>
/// <param name="Title">What the picture shows.</param>
/// <param name="Subtitle">Sizes and how it was made; broken into lines as needed.</param>
/// <param name="Rows">The rows, from the top.</param>
/// <param name="Legend">Explained colors; may be empty.</param>
internal sealed record Sheet(string Title, string Subtitle, IReadOnlyList<SheetRow> Rows, IReadOnlyList<LegendEntry> Legend)
{
  /// <summary>Width, pixels.</summary>
  public int Width { get; init; } = 1500;

  /// <summary>Greatest height of a figure, pixels; all figures share the scale at which the largest one fits.</summary>
  public int FigureHeight { get; init; } = 400;
}

/// <summary>Figures side by side under a title.</summary>
/// <param name="Title">What they have in common.</param>
/// <param name="Figures">The figures, from the left.</param>
internal sealed record SheetRow(string Title, IReadOnlyList<Figure> Figures);

/// <summary>One view of a scene. Its kind says from where it is seen and how its boxes are drawn.</summary>
/// <param name="Heading">Its case.</param>
/// <param name="Boxes">What to draw; at least one box.</param>
internal abstract record Figure(string Heading, IReadOnlyList<SceneBox> Boxes)
{
  /// <summary>What to see in it, a short line under the heading; empty for none. Must fit the figure's cell, as it isn't broken.</summary>
  public string Caption { get; init; } = "";

  /// <summary>Color of the caption.</summary>
  public string CaptionColor { get; init; } = Palette.Ink;

  /// <summary>Quarter turns of the scene before it is drawn (+X to +Y). Marks, labels and the close-up turn with it.</summary>
  public int Turns { get; init; }

  /// <summary>Regions pointed out by translucent dashed boxes, drawn over the scene.</summary>
  public IReadOnlyList<Mark> Marks { get; init; } = [];

  /// <summary>Texts pointing at positions.</summary>
  public IReadOnlyList<Label> Labels { get; init; } = [];

  /// <summary>An enlarged part beside the figure; null for none.</summary>
  public CloseUp? CloseUp { get; init; }

  /// <summary>The view it is seen with.</summary>
  /// <param name="scale">Pixels per meter.</param>
  /// <param name="origin">Where the scene's origin lies on the page.</param>
  /// <returns>The view.</returns>
  public abstract BoxView ViewAt(float scale, Vector2 origin);

  /// <summary>Draw its boxes, without marks and texts.</summary>
  /// <param name="canvas">Where to.</param>
  /// <param name="boxes">The boxes, after its quarter turns.</param>
  /// <param name="view">A view from <see cref="ViewAt"/>.</param>
  /// <exception cref="ArgumentException">A finish has no color, or the boxes can't be drawn in this way.</exception>
  public abstract void DrawBoxes(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view);
}

/// <summary>A region pointed out in a figure.</summary>
/// <param name="Min">Minimum corner, meters.</param>
/// <param name="Max">Maximum corner, meters.</param>
/// <param name="Color">Its color.</param>
internal sealed record Mark(Vector3 Min, Vector3 Max, string Color);

/// <summary>A text with a line to a position in a figure. It isn't considered when figures are placed.</summary>
/// <param name="Tip">The position, meters.</param>
/// <param name="Offset">From there to the text, pixels, Y down. The text goes on to the left when X is negative, else to the right.</param>
/// <param name="Text">The text.</param>
internal sealed record Label(Vector3 Tip, Vector2 Offset, string Text)
{
  /// <summary>Color of text and line.</summary>
  public string Color { get; init; } = Palette.Ink;
}

/// <summary>An enlarged part of a figure.</summary>
/// <param name="Center">Its middle, meters.</param>
/// <param name="Zoom">How many times larger than in the figure it is shown.</param>
internal sealed record CloseUp(Vector3 Center, float Zoom);

/// <summary>A color explained under the figures.</summary>
/// <param name="Text">What it stands for.</param>
/// <param name="Fill">The color.</param>
/// <param name="Stroke">Color of the sample's frame.</param>
internal sealed record LegendEntry(string Text, string Fill, string Stroke = Palette.Ink);
