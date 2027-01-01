using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using static System.FormattableString;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the color sets (<see cref="ThmAssets.ColorSets"/>), and that only what has one color seed per piece uses them: no walls, floors or
/// fillers, which are large surfaces with sides in several rooms.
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

    foreach (var (key, asset) in assets.Assets)
    {
      if (asset.Kind is not (EnThmAssetKind.HalfPanel or EnThmAssetKind.Panel or EnThmAssetKind.Filler or EnThmAssetKind.Seam)) continue;
      foreach (var material in asset.MaterialSlots.Select(slot => slot.Material).Concat(asset.Variants.SelectMany(variant => variant.Materials.Values)))
        if (material != null) CheckSurface(checks, $"{AssetsPath}/{key}", material, "material");
    }
  }

  /// <summary>Report a material of a wall, floor or similar surface that names a color set. One that doesn't exist is reported for the material already.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  /// <param name="path">Path of the entry that uses the material.</param>
  /// <param name="key">Key of the material.</param>
  /// <param name="what">How the message names it, e.g. "material".</param>
  public static void CheckSurface(CatalogChecks checks, string path, string key, string what)
  {
    if (checks.Assets.Materials.TryGetValue(key, out var material) && MaterialColorSets.SetOf(material) is { } set && checks.Assets.ColorSets.ContainsKey(set))
      checks.Error(EnIssueCode.CatalogColorSetInvalid, path, $"the {what} \"{key}\" has the color set \"{set}\", but walls, floors and similar surfaces need one color.");
  }

  /// <summary>Whether a text is a color.</summary>
  private static bool IsColor(string text) =>
    text.Length == ColorLength && text[0] == '#' && uint.TryParse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _);
}
