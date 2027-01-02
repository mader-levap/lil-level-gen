using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Api.Theme;

/// <summary>
/// Puts the assets of a catalog together when they are split into several files: <c>_assets.json</c>, which every catalog has, and any
/// number of files <c>_assets-&lt;name&gt;.json</c>. All have the same format, and the result is as if they were one file.
/// </summary>
/// <remarks>
/// The library reads no files. This is here so that everybody who does follows the same rules. Each file is read with
/// <see cref="Serializers.LevelGenSerializer.DeserializeAssets"/>, in which every field may be left out.
/// </remarks>
public static class AssetsParts
{
  /// <summary>File that every catalog has.</summary>
  public const string MainFile = "_assets.json";

  /// <summary>Beginning of the names of the other files.</summary>
  private const string OtherPrefix = "_assets-";

  /// <summary>End of the names of all files.</summary>
  private const string Extension = ".json";

  /// <summary>Whether a file holds assets of its catalog, by its name; upper and lower case make no difference.</summary>
  /// <param name="fileName">Name of the file, without its folder.</param>
  /// <returns>True for <c>_assets.json</c> and <c>_assets-&lt;name&gt;.json</c>.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="fileName"/> is null.</exception>
  public static bool IsPart(string fileName)
  {
    if (fileName is null) throw new ArgumentNullException(nameof(fileName));
    return fileName.Equals(MainFile, StringComparison.OrdinalIgnoreCase)
      || (fileName.Length > OtherPrefix.Length + Extension.Length
        && fileName.StartsWith(OtherPrefix, StringComparison.OrdinalIgnoreCase) && fileName.EndsWith(Extension, StringComparison.OrdinalIgnoreCase));
  }

  /// <summary>
  /// Joins the files of a catalog: every table gets the entries of all files. Nothing is overwritten; what two files have is an error.
  /// Entries may refer to entries of other files. The order of the files makes no difference.
  /// </summary>
  /// <param name="parts">The files, each with its name, which is used in messages only, and its content.</param>
  /// <returns>All together; can't be changed afterwards. Whether it makes sense is not checked.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="parts"/> is null.</exception>
  /// <exception cref="ArgumentException">
  /// There are no files, something in them is null that must not be, a file has another version than
  /// <see cref="ThmCatalog.CurrentCatalogVersion"/>, or two files have the same entry, id, description or meta. The message lists
  /// everything that is there twice, with the names of both files.
  /// </exception>
  public static ThmAssets Join(IReadOnlyList<(string File, ThmAssets Assets)> parts)
  {
    if (parts is null) throw new ArgumentNullException(nameof(parts));
    if (parts.Count == 0) throw new ArgumentException("There are no files to join.", nameof(parts));

    // Each copy refuses missing tables and entries.
    var copies = parts.Select(part => (part.File, Assets: ThemeCopy.Of(
      part.Assets ?? throw new ArgumentException($"{part.File}: The content is missing.", nameof(parts)), nameof(parts)))).ToArray();
    foreach (var (file, assets) in copies)
      if (assets.CatalogVersion != ThmCatalog.CurrentCatalogVersion)
        throw new ArgumentException(Invariant($"{file}: Catalog version {assets.CatalogVersion} is different than the supported version {ThmCatalog.CurrentCatalogVersion}."), nameof(parts));

    var problems = new List<string>();
    var joined = new ThmAssets
    {
      Id = Single(copies, "id", assets => assets.Id.Length > 0 ? assets.Id : null, problems) ?? "",
      Description = Single(copies, "description", assets => string.IsNullOrEmpty(assets.Description) ? null : assets.Description, problems),
      Meta = Single(copies, "meta", assets => assets.Meta, problems),
      BoundaryTypes = Table(copies, "boundaryTypes", assets => assets.BoundaryTypes, problems),
      ColorSets = Table(copies, "colorSets", assets => assets.ColorSets, problems),
      TextureSets = Table(copies, "textureSets", assets => assets.TextureSets, problems),
      WearSets = Table(copies, "wearSets", assets => assets.WearSets, problems),
      Materials = Table(copies, "materials", assets => assets.Materials, problems),
      Assets = Table(copies, "assets", assets => assets.Assets, problems),
    };
    if (problems.Count > 0) throw new ArgumentException(string.Join(" ", problems), nameof(parts));
    // Sorts the tables, and spells keys that refer to another file as that file does.
    return ThemeCopy.Of(joined, nameof(parts));
  }

  /// <summary>Takes a field that only one file may have.</summary>
  /// <typeparam name="T">Type of the field.</typeparam>
  /// <param name="parts">The files.</param>
  /// <param name="name">Name of the field, for messages.</param>
  /// <param name="valueOf">Reads the field; null when a file doesn't have it.</param>
  /// <param name="problems">Gets a problem for every further file that has it.</param>
  /// <returns>The value; null when no file has it.</returns>
  private static T? Single<T>((string File, ThmAssets Assets)[] parts, string name, Func<ThmAssets, T?> valueOf, List<string> problems) where T : class
  {
    (string File, T Value)? found = null;
    foreach (var (file, assets) in parts)
    {
      if (valueOf(assets) is not { } value) continue;
      if (found is { } first) problems.Add(Twice(name, first.File, file));
      else found = (file, value);
    }
    return found?.Value;
  }

  /// <summary>Puts the entries of a table together.</summary>
  /// <typeparam name="T">Type of the entries.</typeparam>
  /// <param name="parts">The files.</param>
  /// <param name="name">Name of the table, for messages.</param>
  /// <param name="tableOf">Reads the table.</param>
  /// <param name="problems">Gets a problem for every key that an earlier file has too.</param>
  /// <returns>All entries.</returns>
  private static Dictionary<string, T> Table<T>(
    (string File, ThmAssets Assets)[] parts, string name, Func<ThmAssets, IReadOnlyDictionary<string, T>> tableOf, List<string> problems)
  {
    var entries = new Dictionary<string, T>(CatalogKeys.Comparer);
    var files = new Dictionary<string, string>(CatalogKeys.Comparer);
    foreach (var (file, assets) in parts)
      foreach (var (key, entry) in tableOf(assets))
      {
        if (files.TryGetValue(key, out var first))
        {
          problems.Add(Twice($"{name}/{key}", first, file));
          continue;
        }
        files.Add(key, file);
        entries.Add(key, entry);
      }
    return entries;
  }

  /// <summary>Message about something that two files have.</summary>
  /// <param name="what">What it is.</param>
  /// <param name="first">One file.</param>
  /// <param name="second">The other one.</param>
  /// <returns>The message.</returns>
  private static string Twice(string what, string first, string second) => $"{what} is in {first} and in {second}, but only one file may have it.";
}
