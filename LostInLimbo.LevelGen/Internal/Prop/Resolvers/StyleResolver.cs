using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config.Style;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Prop.Data;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Evals;

namespace LostInLimbo.LevelGen.Internal.Prop.Resolvers;

/// <summary>
/// Resolves style configuration: draws the themes of the level and a value for each of their knobs.
/// </summary>
/// <remarks>
/// Weights become whole numbers as in every other draw from the catalog (<see cref="SelectionWeights.Scale"/>).
/// </remarks>
/// <param name="propMain">Property dataset.</param>
/// <param name="propData">Internal data supporting config generation.</param>
/// <param name="catalog">Theme catalog without errors.</param>
/// <param name="groupCount">Most themes to draw when <see cref="LevelGen.Data.Prop.PropMain.ManyThemes"/> is on; at least 1.</param>
internal sealed class StyleResolver(PropMain propMain, PropData propData, ThmCatalog catalog, int groupCount)
  : AResolver<CnfStyle>(propMain, propData, SaltStyleResolver)
{
  /// <summary>Salt for the style resolver sub-seed; keeps this pass off other passes' streams.</summary>
  private const long SaltStyleResolver = 0x6366677374796C65; // "cfgstyle"

  /// <summary>Number of themes when <see cref="LevelGen.Data.Prop.PropMain.ManyThemes"/> is off.</summary>
  private const int SingleThemeCount = 1;

  /// <summary>Theme catalog.</summary>
  private readonly ThmCatalog _catalog = catalog;

  /// <summary>Most themes to draw.</summary>
  private readonly int _groupCount = groupCount;

  /// <inheritdoc/>
  /// <remarks>
  /// The themes are listed in the order they were drawn, with weight 1 each, since their own weights decided the draw, and without
  /// subthemes, so all may be used. Every knob is named. The knob values are drawn after all themes, so knobs don't affect
  /// which themes are drawn.
  /// </remarks>
  /// <returns>Resolved style configuration.</returns>
  /// <exception cref="ArgumentException">The catalog has no theme with a weight above 0.</exception>
  public override CnfStyle Execute()
  {
    var themes = DrawThemes();
    return CnfStyle.Default with
    {
      Themes = themes.Select(theme => new CnfStyleTheme { Theme = theme.Key, Knobs = DrawKnobs(theme) }).ToArray(),
    };
  }

  /// <summary>Draws different themes by their weights; one of weight 0 is never drawn.</summary>
  private List<ThmTheme> DrawThemes()
  {
    var candidates = _catalog.Themes.Values.Where(theme => theme.Weight > 0).OrderBy(theme => theme.Key, CatalogKeys.Comparer).ToList();
    if (candidates.Count == 0)
      throw new ArgumentException("The theme catalog has no theme with a weight above 0, so there is none to pick for a level.", "catalog");

    var count = Math.Min(PropMain.ManyThemes ? _groupCount : SingleThemeCount, candidates.Count);
    var drawn = new List<ThmTheme>(count);
    while (drawn.Count < count)
    {
      var theme = EvalWeights.Pick(Random, candidates, candidates.Select(candidate => SelectionWeights.Scale(candidate.Weight)).ToArray());
      candidates.Remove(theme);
      drawn.Add(theme);
    }
    return drawn;
  }

  /// <summary>Draws a value for each knob of a theme by the weights of the values, knobs and values in key order.</summary>
  private Dictionary<string, string> DrawKnobs(ThmTheme theme)
  {
    var chosen = new Dictionary<string, string>();
    foreach (var (key, knob) in theme.Knobs.OrderBy(knob => knob.Key, CatalogKeys.Comparer))
    {
      var values = knob.Values.OrderBy(value => value.Key, CatalogKeys.Comparer).ToArray();
      var value = EvalWeights.Pick(Random, values, values.Select(entry => SelectionWeights.Scale(entry.Value.Weight)).ToArray());
      chosen.Add(key, value.Key);
    }
    return chosen;
  }
}
