using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>Checks the themes, except their default looks (<see cref="DefaultsChecks"/>).</summary>
internal static class ThemeChecks
{
  /// <summary>
  /// Keys a theme can't have: its entries' paths would be taken for those of the shared data, and its file for that data's.
  /// </summary>
  private static readonly string[] ReservedKeys = [AssetsPath, MaterialsPath, DegenerationPath];

  /// <summary>Check every theme.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    for (var index = 0; index < checks.Themes.Count; index++)
    {
      var theme = checks.Themes[index];
      if (index > 0 && CatalogKeys.AreEqual(checks.Themes[index - 1].Key, theme.Key))
        checks.Error(EnIssueCode.CatalogThemeKeyDuplicate, PathOf(theme), $"another theme has the key \"{checks.Themes[index - 1].Key}\" too.");
      CheckTheme(checks, PathOf(theme), theme);
    }
    if (!checks.Themes.Any(theme => theme.Weight > 0f))
      checks.Issues.Warn(EnIssueCode.CatalogNoThemeDrawable, "No theme has a weight above 0, so none can be drawn for a config.");
  }

  /// <summary>Check one theme.</summary>
  private static void CheckTheme(CatalogChecks checks, string path, ThmTheme theme)
  {
    checks.CheckVersion(path, theme.CatalogVersion);
    checks.CheckKey(path, theme.Key);
    if (ReservedKeys.Contains(theme.Key, CatalogKeys.Comparer)) checks.Error(EnIssueCode.CatalogKeyInvalid, path, $"the key \"{theme.Key}\" is reserved for the data all themes share.");
    if (!IsNotNegative(theme.Weight))
      checks.Error(EnIssueCode.CatalogWeightInvalid, path, Text($"the weight {theme.Weight} must be finite and at least 0."));
    if (string.IsNullOrWhiteSpace(theme.Builder)) checks.Error(EnIssueCode.CatalogBuilderMissing, path, "Builder is missing.");
    checks.CheckDefined(path, "Enclosure", theme.Enclosure);
    checks.CheckContext(path, theme.Context);

    foreach (var (key, subtheme) in theme.Subthemes) CheckSubtheme(checks, $"{path}/subthemes/{key}", key, subtheme, theme);
    foreach (var (key, zone) in theme.Zones) CheckZone(checks, $"{path}/zones/{key}", key, zone);
    CheckIncludes(checks, path, "assets", "asset", theme, theme.Assets, checks.Assets.Assets, asset => asset.Tags);
    CheckIncludes(checks, path, "materials", "material", theme, theme.Materials, checks.Assets.Materials, material => material.Tags);
    foreach (var (key, knob) in theme.Knobs) CheckKnob(checks, $"{path}/knobs/{key}", key, knob);
  }

  #region Subthemes, zones and knobs

  /// <summary>Check a subtheme.</summary>
  private static void CheckSubtheme(CatalogChecks checks, string path, string key, ThmSubtheme subtheme, ThmTheme theme)
  {
    checks.CheckKey(path, key);
    checks.CheckWeight(path, "the weight", subtheme.Weight);
    if (subtheme.Enclosure is { } enclosure) checks.CheckDefined(path, "Enclosure", enclosure);
    if (subtheme.Builder != null && string.IsNullOrWhiteSpace(subtheme.Builder))
      checks.Error(EnIssueCode.CatalogBuilderMissing, path, "Builder is empty; leave it out to use the theme's.");
    checks.CheckContext(path, subtheme.Context);
    foreach (var zone in subtheme.Zones) checks.Find(path, theme.Zones, zone, "zone");
    if (subtheme.Graph is { } graph && (graph.NodesMin < 1 || graph.NodesMax < graph.NodesMin))
      checks.Error(EnIssueCode.CatalogGraphHintInvalid, path,
        Invariant($"the node count {graph.NodesMin} to {graph.NodesMax} must start at 1 or more and not end below its start."));
  }

  /// <summary>Check a zone.</summary>
  private static void CheckZone(CatalogChecks checks, string path, string key, ThmZone zone)
  {
    checks.CheckKey(path, key);
    if (zone.Enclosure is { } enclosure) checks.CheckDefined(path, "Enclosure", enclosure);
    checks.CheckContext(path, zone.Context);
    if (zone.Graph is not { } graph) return;
    if (!IsNotNegative(graph.RelSizeMin) || graph.RelSizeMax is { } max && !(IsNotNegative(max) && graph.RelSizeMin <= max))
      checks.Error(EnIssueCode.CatalogGraphHintInvalid, path, "the relative size needs finite bounds of at least 0, in ascending order.");
    if (!IsFraction(graph.Hub) || !IsFraction(graph.DeadEnd))
      checks.Error(EnIssueCode.CatalogGraphHintInvalid, path, Text($"Hub {graph.Hub} and DeadEnd {graph.DeadEnd} must be between 0 and 1."));
    foreach (var kind in graph.PoiKinds) checks.CheckDefined(path, "Graph.PoiKinds", kind);
  }

  /// <summary>Check a knob and its values.</summary>
  private static void CheckKnob(CatalogChecks checks, string path, string key, ThmKnob knob)
  {
    checks.CheckKey(path, key);
    checks.Find(path, knob.Values, knob.Default, "default value");
    foreach (var (valueKey, value) in knob.Values)
    {
      var valuePath = $"{path}/{valueKey}";
      checks.CheckKey(valuePath, valueKey);
      checks.CheckWeight(valuePath, "the weight", value.Weight);
      checks.CheckContext(valuePath, value.Context);
      checks.CheckTags(valuePath, value.Exclude, "excluded tag");
    }
  }

  #endregion

  #region Includes

  /// <summary>
  /// Check a theme's includes. One without a lower degeneration limit is the theme's normal content, which a knob value's
  /// exclusions apply to: warn about each value that leaves nothing of it.
  /// </summary>
  private static void CheckIncludes<T>(CatalogChecks checks, string themePath, string listName, string what, ThmTheme theme,
    IReadOnlyList<ThmInclude> includes, IReadOnlyDictionary<string, T> table, Func<T, IReadOnlyList<string>> tagsOf) where T : class
  {
    for (var index = 0; index < includes.Count; index++)
    {
      var include = includes[index];
      var path = Invariant($"{themePath}/{listName}/{index}");
      var admitted = checks.CheckInclude(path, table, tagsOf, what, include.Keys, include.Tags, include.Exclude, include.Weight);
      checks.CheckDegenerationRange(path, include.MinDegeneration, include.MaxDegeneration);
      foreach (var key in include.Subthemes) checks.Find(path, theme.Subthemes, key, "subtheme");
      foreach (var key in include.Zones) checks.Find(path, theme.Zones, key, "zone");

      if (admitted.Count == 0 || include.MinDegeneration > 0f) continue;
      foreach (var (knobKey, knob) in theme.Knobs)
      {
        foreach (var (valueKey, value) in knob.Values)
        {
          if (value.Exclude.Count > 0 && admitted.All(key => IncludeMatcher.HasAny(tagsOf(table[key]), value.Exclude)))
            checks.Warn(EnIssueCode.CatalogKnobEmptiesInclude, path, $"{knobKey} = {valueKey} excludes every {what} the include admits.");
        }
      }
    }
  }

  #endregion
}
