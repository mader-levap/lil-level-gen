using System;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// Named real-world measures of map objects, and the arithmetic on them, shared by the generator and its consumers, so
/// an object is drawn by the same measures it is sized and checked by. Float tolerances are in
/// <see cref="MapTolerances"/>. Pure and deterministic.
/// </summary>
public static class MapMetrics
{
  #region Stairs

  /// <summary>Highest step of a staircase, meters.</summary>
  public const float MaxRiser = 0.18f;

  /// <summary>Slack for float rounding, in risers, so a rise of exactly k risers gives k.</summary>
  private const float RiserSlack = 1e-4f;

  /// <summary>Risers of a staircase for a rise: ceil(rise / <see cref="MaxRiser"/>), at least 1.</summary>
  /// <param name="rise">Rise in meters, positive and finite.</param>
  /// <returns>The number of risers.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="rise"/> is not positive and finite.</exception>
  public static int Risers(float rise)
  {
    if (!(float.IsFinite(rise) && rise > 0f)) throw new ArgumentOutOfRangeException(nameof(rise), rise, "The rise must be positive and finite.");
    return Math.Max(1, (int)MathF.Ceiling(rise / MaxRiser - RiserSlack));
  }

  #endregion
}
