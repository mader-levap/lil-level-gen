using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>A whole picture: titles, rows of figures and a legend. <see cref="SheetRenderer"/> places them.</summary>
/// <param name="Title">What the picture shows.</param>
/// <param name="Subtitle">Sizes and how it was made.</param>
/// <param name="Rows">The rows, from the top.</param>
/// <param name="Legend">Explained colours; may be empty.</param>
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

/// <summary>One view of a scene.</summary>
/// <param name="Heading">Its case.</param>
/// <param name="Boxes">What to draw.</param>
internal sealed record Figure(string Heading, IReadOnlyList<SceneBox> Boxes)
{
  /// <summary>What to see in it, a short line under the heading.</summary>
  public string Caption { get; init; } = "";

  /// <summary>Colour of the caption.</summary>
  public string CaptionColour { get; init; } = Palette.Ink;

  /// <summary>From where it is seen.</summary>
  public EnView View { get; init; } = EnView.Isometric;

  /// <summary>
  /// Whether every box is drawn by itself, without its hidden sides (<see cref="SeparateBoxPainter"/>), instead of all as one
  /// solid shape. Boxes must not overlap then.
  /// </summary>
  public bool HasSeparateBoxes { get; init; }

  /// <summary>Quarter turns of the scene before it is drawn (+X to +Y). Marks, labels and the close-up turn with it.</summary>
  public int Turns { get; init; }

  /// <summary>Regions pointed out by translucent dashed boxes, drawn over the scene.</summary>
  public IReadOnlyList<Mark> Marks { get; init; } = [];

  /// <summary>Texts pointing at positions.</summary>
  public IReadOnlyList<Label> Labels { get; init; } = [];

  /// <summary>An enlarged part beside the figure; null for none.</summary>
  public CloseUp? CloseUp { get; init; }
}

/// <summary>A region pointed out in a figure.</summary>
/// <param name="Min">Minimum corner, metres.</param>
/// <param name="Max">Maximum corner.</param>
/// <param name="Colour">Its colour.</param>
internal sealed record Mark(Vector3 Min, Vector3 Max, string Colour);

/// <summary>A text with a line to a position in a figure. It isn't considered when figures are placed.</summary>
/// <param name="Tip">The position, metres.</param>
/// <param name="Offset">From there to the text, pixels, Y down.</param>
/// <param name="Text">The text.</param>
internal sealed record Label(Vector3 Tip, Vector2 Offset, string Text)
{
  /// <summary>Colour of text and line.</summary>
  public string Colour { get; init; } = Palette.Ink;
}

/// <summary>An enlarged part of a figure.</summary>
/// <param name="Centre">Its middle, metres.</param>
/// <param name="Zoom">Enlargement over the figure.</param>
internal sealed record CloseUp(Vector3 Centre, float Zoom);

/// <summary>A colour explained under the figures.</summary>
/// <param name="Text">What it stands for.</param>
/// <param name="Fill">The colour.</param>
/// <param name="Stroke">Colour of the sample's frame.</param>
internal sealed record LegendEntry(string Text, string Fill, string Stroke = Palette.Ink);
