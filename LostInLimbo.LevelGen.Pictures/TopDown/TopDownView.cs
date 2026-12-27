using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;

namespace LostInLimbo.LevelGen.Pictures.TopDown;

/// <summary>Straight from above: +Y to the right, +X down.</summary>
/// <param name="Scale">Pixels per meter.</param>
/// <param name="Origin">Where the scene's origin lies on the page.</param>
internal sealed record TopDownView(float Scale, Vector2 Origin) : BoxView(Scale, Origin)
{
  /// <inheritdoc/>
  public override ReadOnlySpan<int> VisibleAxes => [2];

  /// <inheritdoc/>
  public override Vector2 Project(Vector3 position) => Origin + Scale * new Vector2(position.Y, position.X);
}
