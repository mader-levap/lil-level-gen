using System.Numerics;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>From where a figure is seen.</summary>
internal enum EnView
{
  /// <summary>From above at an angle: sides toward +X on the left, sides toward +Y on the right, and tops.</summary>
  Isometric,

  /// <summary>Straight from above: +Y to the right, +X down, so the isometric view's ground turned by 45 degrees.</summary>
  Top,
}

/// <summary>Turns positions of a scene (meters) into positions on the page (pixels, Y down).</summary>
/// <param name="View">From where.</param>
/// <param name="Scale">Pixels per meter.</param>
/// <param name="Origin">Where the scene's origin lies on the page.</param>
internal readonly record struct BoxView(EnView View, float Scale, Vector2 Origin)
{
  /// <summary>Cosine of 30 degrees, the angle between the page's horizontal and the isometric X and Y axes.</summary>
  private const float Cos30 = 0.8660254f;

  /// <summary>Sine of that angle.</summary>
  private const float Sin30 = 0.5f;

  /// <summary>The axes (0 X, 1 Y, 2 Z) whose sides toward plus are seen; sides toward minus never are.</summary>
  public ReadOnlySpan<int> VisibleAxes => View == EnView.Top ? [2] : [2, 0, 1];

  /// <summary>Where a position lies on the page.</summary>
  public Vector2 Project(Vector3 position) => Origin + Scale * (View == EnView.Top
    ? new Vector2(position.Y, position.X)
    : new Vector2((position.Y - position.X) * Cos30, (position.X + position.Y) * Sin30 - position.Z));

  /// <summary>The smallest rectangle on the page around boxes.</summary>
  /// <param name="corners">Minimum and maximum corners of the boxes; at least one box.</param>
  /// <returns>Its corners, pixels.</returns>
  /// <exception cref="ArgumentException">There are no boxes.</exception>
  public (Vector2 Min, Vector2 Max) Bounds(IEnumerable<(Vector3 Min, Vector3 Max)> corners)
  {
    var (low, high) = (new Vector2(float.MaxValue), new Vector2(float.MinValue));
    foreach (var (min, max) in corners)
    {
      for (var corner = 0; corner < 8; corner++)
      {
        var point = Project(new Vector3((corner & 1) != 0 ? max.X : min.X, (corner & 2) != 0 ? max.Y : min.Y, (corner & 4) != 0 ? max.Z : min.Z));
        (low, high) = (Vector2.Min(low, point), Vector2.Max(high, point));
      }
    }
    return low.X <= high.X ? (low, high) : throw new ArgumentException("There is nothing to draw.", nameof(corners));
  }
}
