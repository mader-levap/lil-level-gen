using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// A theme path with everything its levels and the theme's knob values add up to. Immutable; made by
/// <see cref="ThemeResolver"/>.
/// </summary>
internal sealed class ResolvedPath
{
  /// <summary>Merge the levels of a path.</summary>
  /// <param name="theme">The theme.</param>
  /// <param name="path">The path; its subtheme and zone are null or exist in the theme.</param>
  /// <param name="knobs">Chosen knob values of the theme.</param>
  public ResolvedPath(ThmTheme theme, ThmPath path, IReadOnlyDictionary<string, string> knobs)
  {
    Path = path;
    Theme = theme;
    Subtheme = path.Subtheme is null ? null : theme.Subthemes[path.Subtheme];
    Zone = path.Zone is null ? null : theme.Zones[path.Zone];
    Enclosure = Zone?.Enclosure ?? Subtheme?.Enclosure ?? theme.Enclosure;
    Defaults = DefaultsResolver.Resolve(theme, path.Subtheme, path.Zone, knobs);

    var values = DefaultsResolver.KnobValues(theme, knobs).ToList();
    KnobExclude = values.SelectMany(value => value.Exclude).Distinct().OrderBy(tag => tag, StringComparer.Ordinal).ToArray();
    Prefer = MergePreferences([theme.Context, Subtheme?.Context, Zone?.Context], values.Select(value => value.Context));
  }

  /// <summary>The path, without the levels the catalog doesn't know.</summary>
  public ThmPath Path { get; }

  /// <summary>The theme.</summary>
  public ThmTheme Theme { get; }

  /// <summary>The subtheme; null when unset.</summary>
  public ThmSubtheme? Subtheme { get; }

  /// <summary>The zone; null when unset.</summary>
  public ThmZone? Zone { get; }

  /// <summary>How closed the space is: set by the zone, otherwise the subtheme, otherwise the theme.</summary>
  public EnEnclosure Enclosure { get; }

  /// <summary>The default look; nested objects are never null.</summary>
  public ThmDefaults Defaults { get; }

  /// <summary>
  /// Preference factors by tag: the most specific of theme, subtheme and zone that names the tag, multiplied by the factor of
  /// every knob value that names it.
  /// </summary>
  public IReadOnlyDictionary<string, double> Prefer { get; }

  /// <summary>Tags the knob values forbid in the theme's normal content; distinct, ordinal order.</summary>
  public string[] KnobExclude { get; }

  /// <summary>Merge preferences: path levels replace earlier ones per tag, knob values multiply.</summary>
  private static Dictionary<string, double> MergePreferences(IEnumerable<ThmContext?> levels, IEnumerable<ThmContext?> knobValues)
  {
    var merged = new Dictionary<string, double>();
    foreach (var level in levels.OfType<ThmContext>())
      foreach (var (tag, factor) in level.Prefer) merged[tag] = factor;
    foreach (var value in knobValues.OfType<ThmContext>())
      foreach (var (tag, factor) in value.Prefer) merged[tag] = merged.TryGetValue(tag, out var before) ? before * factor : factor;
    return merged;
  }
}
