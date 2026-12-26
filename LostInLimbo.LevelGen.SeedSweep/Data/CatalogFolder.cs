using LostInLimbo.LevelGen.Api.Serializers;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.SeedSweep.Data;

/// <summary>
/// Reads a theme catalog from a folder, as the level editor does: <c>_assets.json</c>, <c>_degeneration.json</c> and one file per
/// theme, named like its key. Other files and subfolders are ignored.
/// </summary>
internal static class CatalogFolder
{
  /// <summary>File with the boundary types, materials and assets.</summary>
  public const string AssetsFile = "_assets.json";

  /// <summary>File with the degeneration data.</summary>
  public const string DegenerationFile = "_degeneration.json";

  /// <summary>Beginning of the names of files that all themes share; other files belong to a theme.</summary>
  private const string SharedPrefix = "_";

  /// <summary>Files that belong to a catalog.</summary>
  private const string FilePattern = "*.json";

  /// <summary>Reads the catalog.</summary>
  /// <param name="folder">Folder with the files.</param>
  /// <returns>The catalog; it has no errors.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="folder"/> is null.</exception>
  /// <exception cref="InvalidDataException">The folder or a file is missing or wrong; the message says which and why.</exception>
  public static ThmCatalog Load(string folder)
  {
    if (folder is null) throw new ArgumentNullException(nameof(folder));
    if (!Directory.Exists(folder)) throw new InvalidDataException($"The folder \"{folder}\" is missing.");

    var assets = Read(folder, AssetsFile, LevelGenSerializer.DeserializeAssets);
    var degeneration = Read(folder, DegenerationFile, LevelGenSerializer.DeserializeDegeneration);
    var files = Directory.EnumerateFiles(folder, FilePattern).Select(path => Path.GetFileName(path)).Order(StringComparer.OrdinalIgnoreCase).ToList();
    // Probably a misspelled name; ignored, it would only seem to be used.
    var unknown = files.Find(file => IsShared(file) && !IsFile(file, AssetsFile) && !IsFile(file, DegenerationFile));
    if (unknown is not null) throw new InvalidDataException($"{unknown}: Unknown file. With \"{SharedPrefix}\" begin only {AssetsFile} and {DegenerationFile}.");

    var themes = files.Where(file => !IsShared(file)).Select(file =>
    {
      var theme = Read(folder, file, LevelGenSerializer.DeserializeTheme);
      return IsFile(Path.GetFileNameWithoutExtension(file), theme.Key)
        ? theme
        : throw new InvalidDataException($"{file}: The theme's key is \"{theme.Key}\", but it must be the name of the file.");
    }).ToList();
    if (themes.Count == 0) throw new InvalidDataException("There is no file of a theme (<key of the theme>.json).");

    try
    {
      return ThmCatalog.Create(assets, degeneration, themes);
    }
    catch (ArgumentException exception)
    {
      throw new InvalidDataException(exception.Message, exception);
    }
  }

  /// <summary>Reads one file.</summary>
  private static T Read<T>(string folder, string file, Func<string, T> parse) where T : class
  {
    try
    {
      return parse(File.ReadAllText(Path.Combine(folder, file)));
    }
    catch (FileNotFoundException exception)
    {
      throw new InvalidDataException($"{file}: The file is missing.", exception);
    }
    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
    {
      throw new InvalidDataException($"{file}: {exception.Message}", exception);
    }
  }

  /// <summary>Whether a file is shared by the themes, by its name.</summary>
  private static bool IsShared(string file) => file.StartsWith(SharedPrefix, StringComparison.Ordinal);

  /// <summary>Whether two names mean the same file on Windows.</summary>
  private static bool IsFile(string file, string name) => string.Equals(file, name, StringComparison.OrdinalIgnoreCase);
}
