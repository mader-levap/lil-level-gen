using System;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// How factors change with degeneration: theme preferences fade to 1 while decay preferences grow from 1 to their full
/// strength. Pure and deterministic.
/// </summary>
internal static class DegenerationCurve
{
  /// <summary>
  /// How far degeneration has got: 0 up to <see cref="ThmDegeneration.StartDegeneration"/>, 1 from
  /// <see cref="ThmDegeneration.FullDegeneration"/> on, linear between them.
  /// </summary>
  /// <param name="data">The degeneration data; start below full.</param>
  /// <param name="degeneration">Degeneration, in config units; finite and at least 0.</param>
  /// <returns>Progress, 0 to 1.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="degeneration"/> is negative or not finite.</exception>
  public static double Progress(ThmDegeneration data, float degeneration) =>
    ShareBetween(data.StartDegeneration, data.FullDegeneration, degeneration);

  /// <summary>How far degeneration has got between two bounds: 0 up to the first, 1 from the second on, linear between them.</summary>
  /// <param name="start">Where it starts; below <paramref name="full"/>.</param>
  /// <param name="full">Where it is complete.</param>
  /// <param name="degeneration">Degeneration, in config units; finite and at least 0.</param>
  /// <returns>Progress, 0 to 1.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="degeneration"/> is negative or not finite.</exception>
  public static double ShareBetween(float start, float full, float degeneration)
  {
    if (!(degeneration >= 0f) || float.IsInfinity(degeneration))
      throw new ArgumentOutOfRangeException(nameof(degeneration), degeneration, "Degeneration must be finite and at least 0.");
    if (degeneration <= start) return 0;
    if (degeneration >= full) return 1;
    return ((double)degeneration - start) / ((double)full - start);
  }

  /// <summary>A theme preference: the whole factor at progress 0, exactly 1 at progress 1.</summary>
  /// <param name="factor">The factor.</param>
  /// <param name="progress">Progress, 0 to 1.</param>
  /// <returns>The faded factor.</returns>
  public static double Fade(double factor, double progress) => factor * (1 - progress) + progress;

  /// <summary>A decay preference: exactly 1 at progress 0, the whole factor at progress 1.</summary>
  /// <param name="factor">The factor.</param>
  /// <param name="progress">Progress, 0 to 1.</param>
  /// <returns>The grown factor.</returns>
  public static double Ramp(double factor, double progress) => (1 - progress) + factor * progress;
}
