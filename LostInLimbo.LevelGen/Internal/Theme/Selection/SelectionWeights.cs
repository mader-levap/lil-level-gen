using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// Weights of candidates and looks: a base weight times the preferences for each of the tags, faded and grown with
/// degeneration, as a whole number. Pure and deterministic, also between runtimes: only sums and products of doubles, and no
/// powers.
/// </summary>
internal static class SelectionWeights
{
  /// <summary>Factor for each tag of a candidate that its area has too.</summary>
  public const double AreaTagFactor = 2;

  /// <summary>Whole weight of a base weight 1 without preferences.</summary>
  public const int WeightScale = 100;

  /// <summary>Highest weight; the lowest is 1. So stacked factors neither overflow nor rule anything out.</summary>
  public const int MaxWeight = 1_000_000;

  /// <summary>
  /// The weight: base weight × faded theme preference of each tag × grown decay preference of each tag, as a whole number
  /// (<see cref="Scale"/>).
  /// </summary>
  /// <param name="weight">Base weight; above 0.</param>
  /// <param name="tags">Tags; distinct, ordinal order (<see cref="SortTags"/>), so the product doesn't depend on how they are listed.</param>
  /// <param name="prefer">Theme preferences.</param>
  /// <param name="areaTags">Tags of the area; those saying what it is for (<c>f.</c>, <c>m.</c>) count.</param>
  /// <param name="decay">Degeneration data, for its decay preferences.</param>
  /// <param name="progress">Progress of degeneration (<see cref="DegenerationCurve.Progress"/>).</param>
  /// <returns>The weight.</returns>
  public static int Of(float weight, string[] tags, IReadOnlyDictionary<string, double>? prefer, IReadOnlyList<string> areaTags,
    ThmDegeneration decay, double progress)
  {
    var product = (double)weight;
    foreach (var tag in tags)
    {
      var factor = prefer != null && prefer.TryGetValue(tag, out var preference) ? preference : 1;
      if (IsWeighedAreaTag(tag) && areaTags.Contains(tag)) factor *= AreaTagFactor;
      product *= DegenerationCurve.Fade(factor, progress);
      if (decay.Context != null && decay.Context.Prefer.TryGetValue(tag, out var decayFactor)) product *= DegenerationCurve.Ramp(decayFactor, progress);
    }
    return Scale(product);
  }

  /// <summary>
  /// A weight as the whole number every draw uses: × <see cref="WeightScale"/>, rounded half away from zero, held between 1 and
  /// <see cref="MaxWeight"/>.
  /// </summary>
  /// <param name="weight">The weight; above 0.</param>
  /// <returns>The whole weight.</returns>
  public static int Scale(double weight)
  {
    var scaled = Math.Round(weight * WeightScale, MidpointRounding.AwayFromZero);
    return scaled >= MaxWeight ? MaxWeight : Math.Max(1, (int)scaled);
  }

  /// <summary>Tags as <see cref="Of"/> needs them: distinct, in ordinal order.</summary>
  /// <param name="tags">The tags.</param>
  /// <returns>A new array.</returns>
  public static string[] SortTags(IReadOnlyList<string> tags) => tags.Distinct().OrderBy(tag => tag, StringComparer.Ordinal).ToArray();

  /// <summary>Whether an area's tag weighs: what it is for or a variety of it, never structure.</summary>
  private static bool IsWeighedAreaTag(string tag) => tag.Length > 0 && tag[0] is TagNamespaces.Function or TagNamespaces.Modifier;
}
