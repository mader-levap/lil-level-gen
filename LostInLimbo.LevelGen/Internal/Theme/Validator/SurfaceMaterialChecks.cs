using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.En;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks that only what has one number per piece draws from color and texture sets: no walls, floors or fillers, which are large surfaces
/// with sides in several rooms. Sets that don't exist are reported for the material already.
/// </summary>
internal static class SurfaceMaterialChecks
{
  /// <summary>Check the assets that cover surfaces.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    foreach (var (key, asset) in checks.Assets.Assets)
    {
      if (asset.Kind is not (EnThmAssetKind.HalfPanel or EnThmAssetKind.Panel or EnThmAssetKind.Filler or EnThmAssetKind.Seam)) continue;
      foreach (var material in asset.MaterialSlots.Select(slot => slot.Material).Concat(asset.Variants.SelectMany(variant => variant.Materials.Values)))
        if (material != null) CheckMaterial(checks, $"{AssetsPath}/{key}", material, "material");
    }
  }

  /// <summary>Report a material of a wall, floor or similar surface that names a color or texture set.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  /// <param name="path">Path of the entry that uses the material.</param>
  /// <param name="key">Key of the material.</param>
  /// <param name="what">How the message names it, e.g. "material".</param>
  public static void CheckMaterial(CatalogChecks checks, string path, string key, string what)
  {
    var assets = checks.Assets;
    if (!assets.Materials.TryGetValue(key, out var material)) return;
    if (MaterialColorSets.SetOf(material) is { } colors && assets.ColorSets.ContainsKey(colors))
      checks.Error(EnIssueCode.CatalogColorSetInvalid, path, $"the {what} \"{key}\" has the color set \"{colors}\", but walls, floors and similar surfaces need one color.");
    if (MaterialTextureSets.SetOf(material) is { } textures && assets.TextureSets.ContainsKey(textures))
      checks.Error(EnIssueCode.CatalogTextureSetInvalid, path,
        $"the {what} \"{key}\" has the texture set \"{textures}\", but walls, floors and similar surfaces can't show single pictures.");
  }
}
