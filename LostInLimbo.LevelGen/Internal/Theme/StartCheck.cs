using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Map;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>Checks that a catalog has the theme, subtheme and zone a map is to start with, and that the style can draw them.</summary>
internal static class StartCheck
{
  /// <summary>Finds the first name that can't be used: theme, then subtheme, then zone. Deterministic.</summary>
  /// <param name="start">Start of valid shape (<see cref="CnfMapStart.Validate"/>).</param>
  /// <param name="style">Style whose names the catalog has (<see cref="StyleCheck"/>).</param>
  /// <param name="catalog">The catalog.</param>
  /// <returns>The problem as a sentence, or null when everything can be used.</returns>
  public static string? FindProblem(CnfMapStart start, CnfStyle style, ThmCatalog catalog)
  {
    if (start.Theme is not { } key) return null; // then there is no subtheme and no zone either
    if (!catalog.Themes.TryGetValue(key, out var theme))
      return $"Start theme '{key}' is not in the theme catalog ({StyleCheck.Known(catalog.Themes.Keys)}).";

    // A style without themes draws every theme of a weight above 0.
    var entry = style.Themes.FirstOrDefault(candidate => CatalogKeys.AreEqual(candidate.Theme, key));
    if (style.Themes.Count > 0 && entry is null)
      return $"Start theme '{key}' is not in the style ({StyleCheck.Known(style.Themes.Select(candidate => candidate.Theme))}).";
    if (entry is null && theme.Weight <= 0f) return $"Start theme '{key}' has weight 0, so it is only used when the style names it.";

    var place = $"Start theme '{key}'";
    var allowedZones = theme.Zones.Keys;
    if (start.Subtheme is { } subthemeKey)
    {
      if (!theme.Subthemes.TryGetValue(subthemeKey, out var subtheme))
        return $"{place}: the theme has no subtheme '{subthemeKey}' ({StyleCheck.Known(theme.Subthemes.Keys)}).";
      if (entry is { Subthemes: { Count: > 0 } drawn } && !drawn.ContainsKey(subthemeKey))
        return $"{place}: the style leaves out subtheme '{subthemeKey}' ({StyleCheck.Known(drawn.Keys)}).";
      if (subtheme.Zones.Count > 0) allowedZones = subtheme.Zones;
    }

    if (start.Zone is not { } zone) return null;
    if (!theme.Zones.ContainsKey(zone)) return $"{place}: the theme has no zone '{zone}' ({StyleCheck.Known(theme.Zones.Keys)}).";
    return allowedZones.Any(allowed => CatalogKeys.AreEqual(allowed, zone))
      ? null
      : $"{place}: subtheme '{start.Subtheme}' doesn't allow zone '{zone}' ({StyleCheck.Known(allowedZones)}).";
  }
}
