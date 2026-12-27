using System.Reflection;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Support.Catalogs;

/// <summary>
/// The catalog of the home theme, read from the repository's own files (<c>Catalog/Home</c>), so tests and tools always see
/// their current state. Works only where the repository was built.
/// </summary>
public static class HomeCatalog
{
  /// <summary>Key of the theme.</summary>
  public const string ThemeKey = "home";

  /// <summary>Key of its subtheme for blocks of flats.</summary>
  public const string Block = "block";

  /// <summary>Name of the assembly metadata with the folder of all catalogs, set by the project file.</summary>
  private const string DirectoryMetadata = "CatalogDirectory";

  /// <summary>Name of the catalog's folder in it.</summary>
  private const string FolderName = "Home";

  /// <summary>The catalog, read when first asked for.</summary>
  private static readonly Lazy<ThmCatalog> LazyShared = new(() => CatalogFolder.Load(Folder));

  /// <summary>Folder with the files.</summary>
  /// <exception cref="InvalidOperationException">The assembly was built without its metadata.</exception>
  public static string Folder
  {
    get
    {
      var catalogs = typeof(HomeCatalog).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(data => data.Key == DirectoryMetadata)?.Value;
      return string.IsNullOrEmpty(catalogs)
        ? throw new InvalidOperationException($"The assembly has no metadata \"{DirectoryMetadata}\".")
        : Path.Combine(catalogs, FolderName);
    }
  }

  /// <summary>One catalog for everybody, read once; safe for use from several threads.</summary>
  /// <exception cref="InvalidDataException">A file is missing or wrong; the message says which and why.</exception>
  public static ThmCatalog Shared => LazyShared.Value;
}
