using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Catalogs.Home;

/// <summary>The looks home can have, for tests of its catalog: every value of its knobs, and the places they are asked for.</summary>
internal static class HomeLooks
{
  /// <summary>Keys of the theme's knobs.</summary>
  public const string Era = "era", Wealth = "wealth";

  /// <summary>The theme.</summary>
  public static ThmTheme Theme => HomeCatalog.Shared.Themes[HomeCatalog.ThemeKey];

  /// <summary>Every era, sorted.</summary>
  public static IReadOnlyList<string> Eras => ValuesOf(Era);

  /// <summary>Every wealth, sorted.</summary>
  public static IReadOnlyList<string> Wealths => ValuesOf(Wealth);

  /// <summary>Every zone, sorted.</summary>
  public static IReadOnlyList<string> Zones => Theme.Zones.Keys.Order(StringComparer.Ordinal).ToList();

  /// <summary>Every combination of knob values.</summary>
  public static IEnumerable<IReadOnlyDictionary<string, string>> AllKnobs =>
    from era in Eras from wealth in Wealths select new Dictionary<string, string> { [Era] = era, [Wealth] = wealth };

  /// <summary>Every place a look may be asked for: each zone with and without the subtheme, and the subtheme alone.</summary>
  public static IEnumerable<ThmPath> AllPaths =>
    from subtheme in new[] { null, HomeCatalog.Block } from zone in Zones.Prepend(null) select new ThmPath(HomeCatalog.ThemeKey, subtheme, zone);

  /// <summary>A place in a block of flats.</summary>
  /// <param name="zone">Its zone.</param>
  public static ThmPath InBlock(string? zone) => new(HomeCatalog.ThemeKey, HomeCatalog.Block, zone);

  /// <summary>A style with only this theme, of an era.</summary>
  /// <param name="era">The era.</param>
  /// <param name="wealth">The wealth; null for any.</param>
  public static CnfStyle StyleOf(string era, string? wealth = null)
  {
    var knobs = new Dictionary<string, string> { [Era] = era };
    if (wealth is not null) knobs[Wealth] = wealth;
    return new CnfStyle { Themes = [new CnfStyleTheme { Theme = HomeCatalog.ThemeKey, Knobs = knobs }] };
  }

  /// <summary>Resolves places with some knob values.</summary>
  /// <param name="knobs">The values.</param>
  public static ThemeResolver ResolverOf(IReadOnlyDictionary<string, string> knobs) =>
    new(HomeCatalog.Shared, new Dictionary<string, IReadOnlyDictionary<string, string>> { [HomeCatalog.ThemeKey] = knobs });

  /// <summary>Knob values as text for messages.</summary>
  /// <param name="knobs">The values.</param>
  public static string Text(IReadOnlyDictionary<string, string> knobs) => string.Join(", ", knobs.Values);

  /// <summary>Values of a knob, sorted.</summary>
  private static IReadOnlyList<string> ValuesOf(string knob) => Theme.Knobs[knob].Values.Keys.Order(StringComparer.Ordinal).ToList();
}
