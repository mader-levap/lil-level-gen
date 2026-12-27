using System.Numerics;
using LostInLimbo.LevelGen.Pictures.Drawing;

namespace LostInLimbo.LevelGen.Pictures.Isometric;

/// <summary>From above at an angle: sides toward +X on the left, sides toward +Y on the right, and tops.</summary>
/// <param name="Scale">Pixels per meter.</param>
/// <param name="Origin">Where the scene's origin lies on the page.</param>
internal sealed record IsometricView(float Scale, Vector2 Origin) : BoxView(Scale, Origin)
{
  /// <summary>Cosine of 30 degrees, the angle between the page's horizontal and the X and Y axes.</summary>
  private const float Cos30 = 0.8660254f;

  /// <summary>Sine of that angle.</summary>
  private const float Sin30 = 0.5f;

  /// <inheritdoc/>
  public override ReadOnlySpan<int> VisibleAxes => [2, 0, 1];

  /// <inheritdoc/>
  public override Vector2 Project(Vector3 position) =>
    Origin + Scale * new Vector2((position.Y - position.X) * Cos30, (position.X + position.Y) * Sin30 - position.Z);
}
