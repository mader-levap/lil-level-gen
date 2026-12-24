using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;

/// <summary>
/// The table entries realization may need with a catalog: the keys of everything a default look names, and the default
/// materials. Added when a map is started, so its string and finish tables don't depend on where generation stops to realize.
/// What a builder picks it adds itself (<see cref="Builders.Parts.CatalogEntries"/>).
/// </summary>
internal static class RealizerEntries
{
  /// <summary>
  /// Add the entries of every theme, subtheme, zone and knob value, keys first, both in ordinal order. Deterministic;
  /// adding them again changes nothing.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The world's catalog.</param>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static void AddTo(LevelMapEditor editor, ThmCatalog catalog)
  {
    if (editor is null) throw new ArgumentNullException(nameof(editor));
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));
    foreach (var key in Keys(catalog)) editor.Intern(key);
    foreach (var material in Materials(catalog)) editor.AddFinish(material);
  }

  /// <summary>
  /// The asset keys realization may emit: every default asset and what is realized with it
  /// (<see cref="DefaultKeys.WithRealized"/>), and <see cref="DebugKeys.Missing"/>.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>The keys, in ordinal order.</returns>
  internal static IReadOnlyList<string> Keys(ThmCatalog catalog)
  {
    var defaults = LevelsOf(catalog).SelectMany(DefaultKeys.AssetsOf).Append(DebugKeys.Missing);
    return DefaultKeys.WithRealized(catalog.Assets.Assets, defaults).OrderBy(key => key, StringComparer.Ordinal).ToList();
  }

  /// <summary>The default materials.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>Their keys, in ordinal order.</returns>
  internal static IReadOnlyList<string> Materials(ThmCatalog catalog) =>
    LevelsOf(catalog).SelectMany(defaults => defaults.Finishes.Values).Distinct().OrderBy(key => key, StringComparer.Ordinal).ToList();

  /// <summary>
  /// The defaults of every level of every theme. Merging levels only picks among their entries, so together they name all that
  /// any path and knob choice can resolve to.
  /// </summary>
  private static IEnumerable<ThmDefaults> LevelsOf(ThmCatalog catalog) => catalog.Themes.Values.SelectMany(theme =>
    theme.Subthemes.Values.Select(subtheme => subtheme.Defaults)
      .Concat(theme.Zones.Values.Select(zone => zone.Defaults))
      .Concat(theme.Knobs.Values.SelectMany(knob => knob.Values.Values).Select(value => value.Defaults))
      .Prepend(theme.Defaults)
      .OfType<ThmDefaults>());
}
