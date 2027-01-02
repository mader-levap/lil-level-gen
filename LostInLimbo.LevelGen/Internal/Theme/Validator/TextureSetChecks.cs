using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using static System.FormattableString;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the texture sets (<see cref="ThmAssets.TextureSets"/>) and the materials that name them. Only the consumer knows the image, so
/// whether it has the size that the set says is for the consumer to check.
/// </summary>
internal static class TextureSetChecks
{
  /// <summary>Check all sets and the materials that name them.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var assets = checks.Assets;
    var used = new HashSet<string>(CatalogKeys.Comparer);
    foreach (var (key, material) in assets.Materials)
    {
      if (MaterialTextureSets.SetOf(material) is not { } set) continue;
      used.Add(set);
      checks.Find($"{MaterialsPath}/{key}", assets.TextureSets, set, "texture set");
    }

    foreach (var (key, set) in assets.TextureSets)
    {
      var path = $"{TextureSetsPath}/{key}";
      checks.CheckKey(path, key);
      CheckSet(checks, path, set);
      if (!used.Contains(key)) checks.Warn(EnIssueCode.CatalogTextureSetUnused, path, "no material names the texture set.");
    }
  }

  /// <summary>Check one set: its sizes, and that every picture lies in the image.</summary>
  private static void CheckSet(CatalogChecks checks, string path, ThmTextureSet set)
  {
    var image = set.Image;
    var hasImage = image.Width > 0 && image.Height > 0;
    if (!hasImage) checks.Error(EnIssueCode.CatalogTextureSetInvalid, path, Invariant($"the image has {image.Width} x {image.Height} pixels, but must have some."));
    if (!IsPositive(set.Size.X) || !IsPositive(set.Size.Y))
      checks.Error(EnIssueCode.CatalogTextureSetInvalid, path, Invariant($"the pictures are {set.Size.X} x {set.Size.Y} m, but must be finite and above 0."));
    if (set.Textures.Count == 0) checks.Error(EnIssueCode.CatalogTextureSetInvalid, path, "the texture set has no pictures.");

    foreach (var (texture, index) in set.Textures.Select((texture, index) => (texture, index)))
    {
      if (hasImage && !IsInside(texture.Rect, image))
        checks.Error(EnIssueCode.CatalogTextureSetInvalid, path,
          Invariant($"picture {index} is {texture.Rect.Width} x {texture.Rect.Height} pixels at {texture.Rect.Left}, {texture.Rect.Top}, but must have pixels, all of them in the image of {image.Width} x {image.Height}."));
      checks.CheckWeight(path, Invariant($"the weight of picture {index}"), texture.Weight);
    }
  }

  /// <summary>Whether a place has pixels and lies completely in an image.</summary>
  private static bool IsInside(ThmPixelRect rect, ThmPixelSize image) => rect.Left >= 0 && rect.Top >= 0 && rect.Width > 0 && rect.Height > 0
    && (long)rect.Left + rect.Width <= image.Width && (long)rect.Top + rect.Height <= image.Height;
}
