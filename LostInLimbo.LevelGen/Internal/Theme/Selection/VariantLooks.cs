using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// Chooses between the looks of an asset: 0 is the base look, 1 the first of its variants. Pure and deterministic.
/// </summary>
internal static class VariantLooks
{
  /// <summary>
  /// Weights of an asset's looks (<see cref="SelectionWeights.Of"/>). Only a look's own tags count: the asset's are the same for
  /// every look and mustn't skew the choice. Knob values and the area's tags rule nothing out and don't weigh here.
  /// </summary>
  /// <param name="asset">The asset.</param>
  /// <param name="path">Theme path, for its preferences; null for none.</param>
  /// <param name="decay">Degeneration data.</param>
  /// <param name="degeneration">Degeneration, in config units; finite and at least 0.</param>
  /// <returns>One weight per look, the base look first.</returns>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="degeneration"/> is negative or not finite.</exception>
  public static int[] Weights(ThmAsset asset, ResolvedPath? path, ThmDegeneration decay, float degeneration)
  {
    var progress = DegenerationCurve.Progress(decay, degeneration);
    var weights = new int[asset.Variants.Count + 1];
    weights[0] = SelectionWeights.WeightScale;
    for (var index = 0; index < asset.Variants.Count; index++)
    {
      var variant = asset.Variants[index];
      weights[index + 1] = SelectionWeights.Of(variant.Weight, SelectionWeights.SortTags(variant.Tags), path?.Prefer, [], decay, progress);
    }
    return weights;
  }

  /// <summary>
  /// The look a number stands for, by cumulative weight in order. The same number with other weights moves between looks as
  /// little as possible: as the later looks gain weight, it only moves to later ones.
  /// </summary>
  /// <param name="weights">Weights of the looks, the first at least 1, others 0 for one that must not come; not empty.</param>
  /// <param name="value">Number in [0, 1).</param>
  /// <returns>Index of the look.</returns>
  /// <exception cref="ArgumentException"><paramref name="weights"/> is empty.</exception>
  /// <exception cref="ArgumentOutOfRangeException"><paramref name="value"/> is outside [0, 1).</exception>
  public static int Choose(IReadOnlyList<int> weights, double value)
  {
    if (weights.Count == 0) throw new ArgumentException("There must be a look to choose.", nameof(weights));
    if (!(value >= 0 && value < 1)) throw new ArgumentOutOfRangeException(nameof(value), value, "The number must be at least 0 and below 1.");

    var sum = 0L;
    foreach (var weight in weights) sum += weight;
    var target = value * sum;
    var end = 0L;
    for (var index = 0; index < weights.Count - 1; index++)
    {
      end += weights[index];
      if (target < end) return index;
    }
    return weights.Count - 1;
  }
}
