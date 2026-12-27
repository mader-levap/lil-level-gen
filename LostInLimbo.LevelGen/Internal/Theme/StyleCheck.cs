using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>Checks that a catalog has everything a style names: its themes, their subthemes, knobs and knob values.</summary>
internal static class StyleCheck
{
  /// <summary>
  /// Finds the first name the catalog doesn't know: by theme in the order of the style, within one its subthemes, then its knobs,
  /// each in key order. Deterministic.
  /// </summary>
  /// <param name="style">Style of valid shape (<see cref="CnfStyle.Validate"/>).</param>
  /// <param name="catalog">The catalog.</param>
  /// <returns>The problem as a sentence that lists the names there are, or null when everything is known.</returns>
  public static string? FindProblem(CnfStyle style, ThmCatalog catalog)
  {
    foreach (var entry in style.Themes)
    {
      if (!catalog.Themes.TryGetValue(entry.Theme, out var theme))
        return $"Style theme '{entry.Theme}' is not in the theme catalog ({Known(catalog.Themes.Keys)}).";

      var place = $"Style theme '{entry.Theme}'";
      foreach (var subtheme in entry.Subthemes.Keys)
        if (!theme.Subthemes.ContainsKey(subtheme)) return $"{place}: the theme has no subtheme '{subtheme}' ({Known(theme.Subthemes.Keys)}).";

      foreach (var (key, value) in entry.Knobs)
      {
        if (!theme.Knobs.TryGetValue(key, out var knob)) return $"{place}: the theme has no knob '{key}' ({Known(theme.Knobs.Keys)}).";
        if (!knob.Values.ContainsKey(value)) return $"{place}: knob '{key}' has no value '{value}' ({Known(knob.Values.Keys)}).";
      }
    }
    return null;
  }

  /// <summary>The names there are, for a message.</summary>
  /// <param name="keys">The names.</param>
  /// <returns>Them in key order, or that there are none.</returns>
  internal static string Known(IEnumerable<string> keys)
  {
    var names = string.Join(", ", keys.OrderBy(key => key, CatalogKeys.Comparer));
    return names.Length == 0 ? "it has none" : $"known: {names}";
  }
}
