using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;
using LostInLimbo.LevelGen.Pictures.Scenes;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>A scene seen from above at an angle.</summary>
/// <param name="Heading">Its case.</param>
/// <param name="Boxes">What to draw; at least one box.</param>
internal sealed record IsometricFigure(string Heading, IReadOnlyList<SceneBox> Boxes) : Figure(Heading, Boxes)
{
  /// <summary>
  /// Whether every box is drawn by itself, without its hidden sides (<see cref="SeparateBoxPainter"/>), instead of all as one
  /// solid shape. Boxes must not overlap then.
  /// </summary>
  public bool HasSeparateBoxes { get; init; }

  /// <inheritdoc/>
  public override BoxView ViewAt(float scale, Vector2 origin) => new IsometricView(scale, origin);

  /// <inheritdoc/>
  public override void DrawBoxes(SvgCanvas canvas, IReadOnlyList<SceneBox> boxes, BoxView view)
  {
    if (HasSeparateBoxes) SeparateBoxPainter.Draw(canvas, boxes, view);
    else BoxPainter.Draw(canvas, boxes, view);
  }
}
