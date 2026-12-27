using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Support.Catalogs;

namespace LostInLimbo.LevelGen.Tests.Support.Catalogs;

/// <summary>Writes catalogs to folders, for tests that read them.</summary>
internal static class CatalogFiles
{
  /// <summary>Write the files of a catalog.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="folder">Existing folder.</param>
  public static void Write(ThmCatalog catalog, string folder)
  {
    File.WriteAllText(Path.Combine(folder, CatalogFolder.AssetsFile), LevelGenSerializer.SerializeAssets(catalog.Assets));
    File.WriteAllText(Path.Combine(folder, CatalogFolder.DegenerationFile), LevelGenSerializer.SerializeDegeneration(catalog.Degeneration));
    foreach (var theme in catalog.Themes.Values) File.WriteAllText(Path.Combine(folder, $"{theme.Key}.json"), LevelGenSerializer.SerializeTheme(theme));
  }
}
