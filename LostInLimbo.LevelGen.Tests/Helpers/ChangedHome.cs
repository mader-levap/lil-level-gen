using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Home's catalog with some assets changed or missing.</summary>
internal static class ChangedHome
{
  /// <summary>Home's catalog without the assets that have a tag.</summary>
  /// <param name="tag">The tag.</param>
  /// <returns>The catalog, unchecked.</returns>
  public static ThmCatalog Without(string tag) => With(HomeCatalog.Shared.Assets.Assets.Where(asset => !asset.Value.Tags.Contains(tag)));

  /// <summary>Home's catalog with the assets that have a tag changed.</summary>
  /// <param name="tag">The tag.</param>
  /// <param name="change">Gives the changed asset.</param>
  /// <returns>The catalog, unchecked.</returns>
  public static ThmCatalog Change(string tag, Func<ThmAsset, ThmAsset> change) => With(HomeCatalog.Shared.Assets.Assets
    .Select(asset => asset.Value.Tags.Contains(tag) ? KeyValuePair.Create(asset.Key, change(asset.Value)) : asset));

  /// <summary>Home's catalog with other assets.</summary>
  private static ThmCatalog With(IEnumerable<KeyValuePair<string, ThmAsset>> assets)
  {
    var catalog = HomeCatalog.Shared;
    return ThmCatalog.CreateUnchecked(catalog.Assets with { Assets = assets.ToDictionary(asset => asset.Key, asset => asset.Value) },
      catalog.Degeneration, catalog.Themes.Values);
  }
}
