using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// The entries (assets or materials) one theme may ever offer, with the includes that admit each, so a query needn't match
/// tags again. Immutable, deterministic.
/// </summary>
/// <typeparam name="T">Type of the entries.</typeparam>
internal sealed class IncludeIndex<T> where T : notnull
{
  /// <summary>The theme's own includes, then those degeneration adds to it.</summary>
  private readonly List<Rule> _rules = [];

  /// <summary>Work out what each include admits.</summary>
  /// <param name="themeKey">Key of the theme.</param>
  /// <param name="table">All entries, in ordinal key order.</param>
  /// <param name="tagsOf">Gives an entry's tags.</param>
  /// <param name="isOffered">Whether an entry may be offered at all.</param>
  /// <param name="includes">The theme's includes.</param>
  /// <param name="intrusions">Degeneration's includes, for every theme.</param>
  public IncludeIndex(string themeKey, IReadOnlyDictionary<string, T> table, Func<T, IReadOnlyList<string>> tagsOf, Func<string, bool> isOffered,
    IReadOnlyList<ThmInclude> includes, IReadOnlyList<ThmDegenerationInclude> intrusions)
  {
    var rulesByKey = new Dictionary<string, List<int>>();
    foreach (var include in includes)
      AddRule(new Rule(include.Weight, include.Subthemes, include.Zones, include.MinDegeneration, include.MaxDegeneration),
        IncludeMatcher.Match(table, tagsOf, include.Keys, include.Tags, include.Exclude));
    foreach (var include in intrusions)
      if (include.Themes.Count == 0 || include.Themes.Contains(themeKey))
        AddRule(new Rule(include.Weight, [], [], include.MinDegeneration, include.MaxDegeneration),
          IncludeMatcher.Match(table, tagsOf, include.Keys, include.Tags, include.Exclude));

    Entries = table.Where(entry => rulesByKey.ContainsKey(entry.Key) && isOffered(entry.Key))
      .Select(entry => new Item(entry.Key, entry.Value, SelectionWeights.SortTags(tagsOf(entry.Value)), rulesByKey[entry.Key].ToArray())).ToArray();

    void AddRule(Rule rule, IReadOnlyList<string> keys)
    {
      foreach (var key in keys)
      {
        if (!rulesByKey.TryGetValue(key, out var rules)) rulesByKey.Add(key, rules = []);
        rules.Add(_rules.Count);
      }
      _rules.Add(rule);
    }
  }

  /// <summary>The entries, in ordinal key order.</summary>
  public IReadOnlyList<Item> Entries { get; }

  /// <summary>
  /// The weights of the includes at a place: 0 for one that doesn't apply there. One limited to subthemes or zones doesn't
  /// apply where that level is unset; both ends of a degeneration range belong to it.
  /// </summary>
  /// <param name="path">The theme path.</param>
  /// <param name="degeneration">Degeneration of the place.</param>
  /// <returns>One weight per include, for <see cref="WeightOf"/>.</returns>
  public float[] ActiveWeights(ThmPath path, float degeneration)
  {
    var weights = new float[_rules.Count];
    for (var index = 0; index < weights.Length; index++)
      if (_rules[index].AppliesAt(path, degeneration)) weights[index] = _rules[index].Weight;
    return weights;
  }

  /// <summary>
  /// An entry's base weight: the highest of the includes that admit it. Tags the knob values forbid rule out the theme's normal
  /// includes at every degeneration, but not those starting above degeneration 0, which are deliberate intrusions.
  /// </summary>
  /// <param name="item">The entry.</param>
  /// <param name="activeWeights">Weights of the includes at the place.</param>
  /// <param name="knobExclude">Tags the knob values forbid.</param>
  /// <returns>The weight; 0 when nothing admits the entry there.</returns>
  public float WeightOf(Item item, float[] activeWeights, string[] knobExclude)
  {
    var excluded = knobExclude.Length > 0 && IncludeMatcher.HasAny(item.Tags, knobExclude);
    var weight = 0f;
    foreach (var rule in item.Rules)
      if (activeWeights[rule] > weight && (!excluded || _rules[rule].IsIntrusion)) weight = activeWeights[rule];
    return weight;
  }

  /// <summary>An entry with what admits it.</summary>
  /// <param name="Key">Its key.</param>
  /// <param name="Entry">The entry.</param>
  /// <param name="Tags">Its tags, distinct, in ordinal order.</param>
  /// <param name="Rules">Indexes of the includes that admit it.</param>
  internal sealed record Item(string Key, T Entry, string[] Tags, int[] Rules);

  /// <summary>Where one include applies.</summary>
  /// <param name="Weight">Its weight; above 0.</param>
  /// <param name="Subthemes">Subthemes it is limited to; empty for all.</param>
  /// <param name="Zones">Zones it is limited to; empty for all.</param>
  /// <param name="MinDegeneration">Lowest degeneration.</param>
  /// <param name="MaxDegeneration">Highest degeneration; null for no limit.</param>
  private sealed record Rule(float Weight, IReadOnlyList<string> Subthemes, IReadOnlyList<string> Zones, float MinDegeneration, float? MaxDegeneration)
  {
    /// <summary>Whether it only starts with some degeneration.</summary>
    public bool IsIntrusion => MinDegeneration > 0;

    /// <summary>Whether it applies at a place.</summary>
    public bool AppliesAt(ThmPath path, float degeneration) =>
      degeneration >= MinDegeneration && !(degeneration > MaxDegeneration) && Admits(Subthemes, path.Subtheme) && Admits(Zones, path.Zone);

    /// <summary>Whether a limit is empty or names a level's key.</summary>
    private static bool Admits(IReadOnlyList<string> limit, string? key) => limit.Count == 0 || (key != null && limit.Contains(key));
  }
}
