using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Utils.Evals;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// Draws a theme and a subtheme for a part of a level, by the weights of its style. Deterministic for the same style, catalog and
/// random sequence, whatever order the catalog lists its entries in.
/// </summary>
internal static class StylePicker
{
  /// <summary>Draw a theme: one of the style's by its weights there, or any of the catalog by their own when the style names none.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="style">The style; a theme the catalog doesn't have is skipped.</param>
  /// <param name="random">Random sequence; one draw with two or more themes, otherwise untouched.</param>
  /// <returns>The theme; null when there is none.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static ThmTheme? PickTheme(ThmCatalog catalog, CnfStyle style, SeededRandom random)
  {
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));
    if (style is null) throw new ArgumentNullException(nameof(style));
    if (random is null) throw new ArgumentNullException(nameof(random));

    var weights = new List<(ThmTheme Theme, float Weight)>();
    if (style.Themes.Count == 0) weights.AddRange(catalog.Themes.Values.Where(theme => theme.Weight > 0f).Select(theme => (theme, theme.Weight)));
    foreach (var entry in style.Themes)
      if (catalog.Themes.TryGetValue(entry.Theme, out var theme)) weights.Add((theme, entry.Weight));
    return Pick(weights, theme => theme.Key, random);
  }

  /// <summary>
  /// Draw a subtheme of a theme: one the style names by its weights there, or any of the theme by their own when the style names
  /// none. Only subthemes that may contain the zone count.
  /// </summary>
  /// <param name="theme">The theme.</param>
  /// <param name="style">The style.</param>
  /// <param name="zone">Key of a zone of the theme it has to allow; null for any.</param>
  /// <param name="random">Random sequence; one draw with two or more subthemes, otherwise untouched.</param>
  /// <returns>Key of the subtheme, as the theme spells it; null when there is none.</returns>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public static string? PickSubtheme(ThmTheme theme, CnfStyle style, string? zone, SeededRandom random)
  {
    if (theme is null) throw new ArgumentNullException(nameof(theme));
    if (style is null) throw new ArgumentNullException(nameof(style));
    if (random is null) throw new ArgumentNullException(nameof(random));

    var named = style.Themes.FirstOrDefault(entry => CatalogKeys.AreEqual(entry.Theme, theme.Key))?.Subthemes;
    var weights = (named is { Count: > 0 } ? named : theme.Subthemes.Select(entry => KeyValuePair.Create(entry.Key, entry.Value.Weight)))
      .Where(entry => theme.Subthemes.TryGetValue(entry.Key, out var subtheme) && Allows(subtheme, zone))
      .Select(entry => (KeyTable.SpellingIn(theme.Subthemes, entry.Key), entry.Value)).ToList();
    return Pick(weights, key => key, random);
  }

  /// <summary>Whether a subtheme may contain a zone; one that lists none may contain all.</summary>
  /// <param name="subtheme">The subtheme.</param>
  /// <param name="zone">Key of the zone; null for none.</param>
  /// <returns>True when it may.</returns>
  public static bool Allows(ThmSubtheme subtheme, string? zone) =>
    zone is null || subtheme.Zones.Count == 0 || subtheme.Zones.Any(allowed => CatalogKeys.AreEqual(allowed, zone));

  /// <summary>Draw a value by weight, in key order; null when there is none.</summary>
  private static T? Pick<T>(IEnumerable<(T Value, float Weight)> weights, Func<T, string> keyOf, SeededRandom random) where T : class
  {
    var sorted = weights.OrderBy(entry => keyOf(entry.Value), CatalogKeys.Comparer).ToList();
    return sorted.Count == 0 ? null
      : EvalWeights.Pick(random, sorted.Select(entry => entry.Value).ToArray(), sorted.Select(entry => SelectionWeights.Scale(entry.Weight)).ToArray());
  }
}
