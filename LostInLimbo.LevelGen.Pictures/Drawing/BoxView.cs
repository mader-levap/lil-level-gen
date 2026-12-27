using System.Numerics;

namespace LostInLimbo.LevelGen.Pictures.Drawing;

/// <summary>From where a scene is seen: turns its positions (meters) into positions on the page (pixels, Y down).</summary>
/// <param name="Scale">Pixels per meter.</param>
/// <param name="Origin">Where the scene's origin lies on the page.</param>
internal abstract record BoxView(float Scale, Vector2 Origin)
{
  /// <summary>The axes (0 X, 1 Y, 2 Z) whose sides toward plus are seen; sides toward minus never are.</summary>
  public abstract ReadOnlySpan<int> VisibleAxes { get; }

  /// <summary>Where a position lies on the page.</summary>
  public abstract Vector2 Project(Vector3 position);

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
