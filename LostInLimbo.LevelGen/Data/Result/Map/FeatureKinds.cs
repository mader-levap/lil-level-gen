using System;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>Fixed properties of each <see cref="EnFeatureKind"/>, as extension methods.</summary>
public static class FeatureKinds
{
  /// <summary>
  /// Whether a feature of this kind needs <see cref="LilFeature.Direction"/>: stairs and ramps need a
  /// cardinal direction of ascent; ladders and ropes leave it null.
  /// </summary>
  /// <param name="kind">Feature kind.</param>
  /// <returns><see langword="true"/> for <see cref="EnFeatureKind.Stairs"/> and <see cref="EnFeatureKind.Ramp"/>.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined value.</exception>
  public static bool NeedsDirection(this EnFeatureKind kind)
  {
    return kind switch
    {
      EnFeatureKind.Stairs or EnFeatureKind.Ramp => true,
      EnFeatureKind.Ladder or EnFeatureKind.Rope => false,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown EnFeatureKind value."),
    };
  }

  /// <summary>
  /// Whether a feature of this kind may have the given <see cref="LilFeature.Mount"/>: a ladder hangs on
  /// a wall face or stands free, a rope is tied to the ceiling or hangs free, stairs and ramps are never mounted.
  /// </summary>
  /// <param name="kind">Feature kind.</param>
  /// <param name="mount">The mount.</param>
  /// <returns><see langword="true"/> when the mount is allowed for the kind.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> or <paramref name="mount"/> is not a defined value.</exception>
  public static bool AllowsMount(this EnFeatureKind kind, EnMount mount)
  {
    var wall = mount.IsWall(); // also validates mount
    return kind switch
    {
      EnFeatureKind.Ladder => mount == EnMount.None || wall,
      EnFeatureKind.Rope => mount is EnMount.None or EnMount.Ceiling,
      EnFeatureKind.Stairs or EnFeatureKind.Ramp => mount == EnMount.None,
      _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown EnFeatureKind value."),
    };
  }
}
