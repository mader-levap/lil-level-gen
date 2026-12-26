using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Utils.Evals;

/// <summary>
/// Picks random values by their weights.
/// </summary>
internal static class EvalWeights
{
  /// <summary>
  /// Picks one value randomly, each with a chance proportional to its weight. Deterministic for
  /// the same generator state and inputs; consumes one draw unless there is a single value.
  /// </summary>
  /// <remarks>
  /// Meant for hot generation loops, so weights are not checked one by one. <b>The caller is
  /// responsible for valid weights</b>: every weight must be non-negative and their total must be
  /// positive and must not exceed <see cref="int.MaxValue"/>. A zero weight is allowed and its
  /// value is never picked. A total out of range is rejected; negative weights mixed with positive
  /// ones skew the chances without any error. A single value is returned without looking at its weight.
  /// </remarks>
  /// <typeparam name="T">Type of the values.</typeparam>
  /// <param name="random">Random number generator to draw from.</param>
  /// <param name="values">Values to pick from; at least one.</param>
  /// <param name="weights">Weight of each value, matched by index. See remarks for the caller's obligations.</param>
  /// <returns>One value from <paramref name="values"/>.</returns>
  /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentException">
  /// <paramref name="values"/> is empty, or <paramref name="weights"/> differs from it in size.
  /// </exception>
  /// <exception cref="ArgumentOutOfRangeException">The weight total is not within [1, <see cref="int.MaxValue"/>] (see remarks).</exception>
  public static T Pick<T>(SeededRandom random, IReadOnlyList<T> values, IReadOnlyList<int> weights)
  {
    if (random is null) throw new ArgumentNullException(nameof(random));
    if (values is null) throw new ArgumentNullException(nameof(values));
    if (weights is null) throw new ArgumentNullException(nameof(weights));
    if (values.Count == 0) throw new ArgumentException("Values must have at least one element.", nameof(values));
    if (values.Count != weights.Count)
      throw new ArgumentException(
        Invariant($"Weights must have the same size as values ({weights.Count} weights for {values.Count} values)."),
        nameof(weights));
    if (values.Count == 1) return values[0]; // short-circuit, skips RNG draw

    long total = 0;
    for (int i = 0; i < weights.Count; i++) total += weights[i];

    if (total < 1 || total > int.MaxValue)
      throw new ArgumentOutOfRangeException(nameof(weights), total, Invariant($"Weight total {total} must be within [1, {int.MaxValue}]."));

    int roll = random.NextInt((int)total);
    int accumulator = 0;
    for (int i = 0; i < weights.Count; i++)
    {
      accumulator += weights[i];
      if (roll < accumulator) return values[i]; // always true on last iteration: accumulator == total
    }
    // Unreachable, unless another thread modifies the weights during the pick.
    throw new InvalidOperationException("Weighted pick found no value.");
  }
}
