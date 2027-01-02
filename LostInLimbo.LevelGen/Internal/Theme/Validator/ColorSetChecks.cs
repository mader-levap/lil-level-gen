using System;
using System.Collections.Generic;
using System.Globalization;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using static System.FormattableString;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the color sets (<see cref="ThmAssets.ColorSets"/>) and the materials that name them.
/// </summary>
internal static class ColorSetChecks
{
  /// <summary>Length of a color, <c>#rrggbb</c>.</summary>
  private const int ColorLength = 7;

  /// <summary>Check all sets and the materials that name them.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var assets = checks.Assets;
    var used = new HashSet<string>(CatalogKeys.Comparer);
    foreach (var (key, material) in assets.Materials)
    {
      if (MaterialColorSets.SetOf(material) is not { } set) continue;
      used.Add(set);
      if (!assets.ColorSets.ContainsKey(set))
        checks.Error(EnIssueCode.CatalogReferenceMissing, $"{MaterialsPath}/{key}", $"the color set \"{set}\" doesn't exist; a color starts with #.");
    }

    foreach (var (key, colors) in assets.ColorSets)
    {
      var path = $"{ColorSetsPath}/{key}";
      checks.CheckKey(path, key);
      if (key.StartsWith('#')) checks.Error(EnIssueCode.CatalogKeyInvalid, path, $"the key \"{key}\" starts with #, as colors do, so no material can name it.");
      if (colors.Count == 0) checks.Error(EnIssueCode.CatalogColorSetInvalid, path, "the color set has no colors.");
      for (var index = 0; index < colors.Count; index++)
      {
        if (!IsColor(colors[index].Color))
          checks.Error(EnIssueCode.CatalogColorSetInvalid, path, Invariant($"color {index} is \"{colors[index].Color}\", but must be #rrggbb."));
        checks.CheckWeight(path, Invariant($"the weight of color {index}"), colors[index].Weight);
      }
      if (!used.Contains(key)) checks.Warn(EnIssueCode.CatalogColorSetUnused, path, "no material names the color set.");
    }
  }

  /// <summary>Whether a text is a color.</summary>
  /// <param name="text">The text.</param>
  /// <returns>True for <c>#rrggbb</c>, in capitals or not.</returns>
  public static bool IsColor(string text) =>
    text.Length == ColorLength && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
}
