using System;
using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>Draws from the color and texture sets of a catalog. Pure and deterministic.</summary>
internal static class SetDraws
{
  /// <summary>Draw an entry by weight.</summary>
  /// <typeparam name="T">Type of the entries.</typeparam>
  /// <param name="entries">The entries of a set; not empty.</param>
  /// <param name="weightOf">Gives an entry's weight.</param>
  /// <param name="seed">Seed of the draw.</param>
  /// <returns>The entry.</returns>
  public static T Draw<T>(IReadOnlyList<T> entries, Func<T, float> weightOf, long seed)
  {
    var weights = new int[entries.Count];
    for (var index = 0; index < weights.Length; index++) weights[index] = SelectionWeights.Scale(weightOf(entries[index]));
    return entries[VariantLooks.Choose(weights, PieceVariants.Number(seed))];
  }
}
