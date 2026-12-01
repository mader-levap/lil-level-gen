namespace LostInLimbo.LevelGen.SeedSweep.Export;

/// <summary>Small statistics shared by the report sections. Pure.</summary>
internal static class Stats
{
  /// <summary>
  /// Nearest-rank percentile with the lower index: the element at <c>(int)(count * fraction)</c>.
  /// </summary>
  /// <param name="sorted">Values sorted ascending; not checked.</param>
  /// <param name="fraction">Rank within [0, 1); 0.5 gives the (upper) median.</param>
  /// <returns>The selected value.</returns>
  /// <exception cref="ArgumentException"><paramref name="sorted"/> is empty.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="fraction"/> is outside [0, 1).</exception>
  public static double Percentile(IReadOnlyList<double> sorted, double fraction)
  {
    if (sorted is null) throw new ArgumentNullException(nameof(sorted));
    if (sorted.Count == 0) throw new ArgumentException("At least one value is required.", nameof(sorted));
    if (!(fraction >= 0 && fraction < 1)) throw new ArgumentOutOfRangeException(nameof(fraction), fraction, "Fraction must be within [0, 1).");

    return sorted[(int)(sorted.Count * fraction)];
  }

  /// <summary>Median: the middle element, the upper one of the two middles for an even count.</summary>
  /// <param name="sorted">Values sorted ascending; not checked.</param>
  /// <returns>The median value.</returns>
  /// <exception cref="ArgumentException"><paramref name="sorted"/> is empty.</exception>
  public static double Median(IReadOnlyList<double> sorted) => Percentile(sorted, 0.5);

  /// <summary>Ratio of two totals; a zero denominator counts as 1, so 0 / 0 gives 0 rather than NaN.</summary>
  /// <param name="numerator">Delivered amount.</param>
  /// <param name="denominator">Requested amount; values below 1 are treated as 1.</param>
  /// <returns><paramref name="numerator"/> divided by at least 1.</returns>
  public static double Ratio(int numerator, int denominator) => (double)numerator / Math.Max(1, denominator);
}
