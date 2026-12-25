using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Resolves theme paths against a catalog with the knob values of a level, and remembers the results. Deterministic. Not
/// thread-safe: one per generator.
/// </summary>
/// <remarks>
/// It never fails on names the catalog doesn't know, since maps can be edited by hand: a path with an unknown theme counts as
/// one without a theme, and an unknown subtheme or zone as unset.
/// </remarks>
internal sealed class ThemeResolver
{
  /// <summary>Knob values of a theme nobody chose any for.</summary>
  private static readonly Dictionary<string, string> NoKnobs = [];

  /// <summary>Chosen knob values by theme key.</summary>
  private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _knobs;

  /// <summary>Paths resolved so far.</summary>
  private readonly Dictionary<ThmPath, ResolvedPath?> _resolved = [];

  /// <summary>Create for a catalog.</summary>
  /// <param name="catalog">The catalog; checked.</param>
  /// <param name="knobs">
  /// Chosen knob values (knob key to value) by theme key; null for none. Every knob not named takes its default value. Not
  /// copied: don't change it afterwards.
  /// </param>
  /// <exception cref="ArgumentNullException"><paramref name="catalog"/> is null.</exception>
  public ThemeResolver(ThmCatalog catalog, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? knobs = null)
  {
    Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    _knobs = knobs ?? new Dictionary<string, IReadOnlyDictionary<string, string>>();
  }

  /// <summary>
  /// Create with the knob values of a level's style. The style may be broken, as one of a world put together by hand can be: what
  /// is missing in it is skipped, and the first of two entries of one theme counts.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="style">The style; null when it is unknown, so every knob has its default value.</param>
  /// <returns>The resolver.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="catalog"/> is null.</exception>
  public static ThemeResolver ForStyle(ThmCatalog catalog, CnfStyle? style)
  {
    var knobs = new Dictionary<string, IReadOnlyDictionary<string, string>>(CatalogKeys.Comparer);
    foreach (var entry in style?.Themes ?? [])
      if (entry is { Theme: not null, Knobs: not null }) knobs.TryAdd(entry.Theme, entry.Knobs);
    return new ThemeResolver(catalog, knobs);
  }

  /// <summary>The catalog.</summary>
  public ThmCatalog Catalog { get; }

  /// <summary>Resolve a path.</summary>
  /// <param name="path">The path; null for none (free void).</param>
  /// <returns>The resolved path, the same object every time; null without a theme the catalog knows.</returns>
  public ResolvedPath? Resolve(ThmPath? path)
  {
    if (path is not { Theme: not null } given) return null;
    if (_resolved.TryGetValue(given, out var known)) return known;

    ResolvedPath? result = null;
    if (Catalog.Themes.TryGetValue(given.Theme, out var theme))
    {
      // As the catalog spells the keys, so that all spellings of a path share one result.
      var clean = new ThmPath(theme.Key,
        given.Subtheme is { } subtheme && theme.Subthemes.ContainsKey(subtheme) ? KeyTable.SpellingIn(theme.Subthemes, subtheme) : null,
        given.Zone is { } zone && theme.Zones.ContainsKey(zone) ? KeyTable.SpellingIn(theme.Zones, zone) : null);
      result = clean == given
        ? new ResolvedPath(theme, clean, _knobs.TryGetValue(theme.Key, out var knobs) ? knobs : NoKnobs)
        : Resolve(clean);
    }
    _resolved.Add(given, result);
    return result;
  }
}
