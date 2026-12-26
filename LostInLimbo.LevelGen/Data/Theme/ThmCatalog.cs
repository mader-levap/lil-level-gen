using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Validator;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Data.Theme;

/// <summary>
/// The complete theme data of a level: assets, degeneration data and themes. Immutable, so worlds and sessions can share one.
/// Dictionaries enumerate in key order, never in the order they were given in.
/// </summary>
/// <remarks>
/// <para>
/// Keys (of assets, materials, boundary types, themes, subthemes, zones, knobs and knob values) are ASCII letters, digits, <c>_</c>
/// and <c>#</c> in segments separated by dots. Upper and lower case make no difference: <c>home.sideTable</c> and
/// <c>home.sidetable</c> are the same key, so capitals serve readability only and never change a level. Two keys of one table must
/// differ in more than case. Tags are not keys: they are lower case only and match exactly.
/// </para>
/// <para>
/// The dictionaries of a catalog find an entry by any spelling and list it as its table writes it. Where one entry refers to
/// another, the catalog has that spelling too, whatever was given.
/// </para>
/// </remarks>
public sealed class ThmCatalog
{
  /// <summary>Version of the catalog format, the same for all its files.</summary>
  public const int CurrentCatalogVersion = 1;

  /// <summary>Create from parts that are already copies.</summary>
  private ThmCatalog(ThmAssets assets, ThmDegeneration degeneration, IReadOnlyDictionary<string, ThmTheme> themes, bool isChecked)
  {
    IsChecked = isChecked;
    Assets = assets;
    Degeneration = degeneration;
    Themes = themes;
  }

  /// <summary>Boundary types, materials and assets.</summary>
  public ThmAssets Assets { get; }

  /// <summary>What degeneration does to every theme.</summary>
  public ThmDegeneration Degeneration { get; }

  /// <summary>Themes by key.</summary>
  public IReadOnlyDictionary<string, ThmTheme> Themes { get; }

  /// <summary>Whether <see cref="Create"/> made it, so it is known to have no errors; false for one that may have some.</summary>
  internal bool IsChecked { get; }

  /// <summary>Most errors listed in the message of the exception <see cref="Create"/> throws.</summary>
  private const int MaxListedErrors = 20;

  /// <summary>
  /// Create a catalog from its parts and check it. Everything is copied, so later changes to the given collections don't
  /// reach it. The order of the themes doesn't matter. Warnings don't stop it. Deterministic.
  /// </summary>
  /// <param name="assets">Boundary types, materials and assets.</param>
  /// <param name="degeneration">Degeneration data.</param>
  /// <param name="themes">Themes, each with its own key.</param>
  /// <returns>The catalog.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">
  /// A theme, a collection or an entry of one is null, an enum key is undefined or two keys of a table differ only in case (the
  /// message names the path), or the catalog has errors. The message lists the first ones; <see cref="ThemeCatalogValidation"/> gives them all.
  /// </exception>
  public static ThmCatalog Create(ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes) =>
    Build(assets, degeneration, themes, isChecked: true);

  /// <summary>
  /// Create a catalog without checking whether its data makes sense, e.g. from a saved world, which must load even when a
  /// later version of the library finds errors in it.
  /// </summary>
  /// <param name="assets">Boundary types, materials and assets.</param>
  /// <param name="degeneration">Degeneration data.</param>
  /// <param name="themes">Themes, each with its own key.</param>
  /// <returns>The catalog.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">
  /// A theme, a collection or an entry of one is null, an enum key is undefined, or two themes or two entries of a table share a key
  /// (upper and lower case make no difference).
  /// </exception>
  internal static ThmCatalog CreateUnchecked(ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes) =>
    Build(assets, degeneration, themes, isChecked: false);

  /// <summary>Copy the parts, check them if asked to, and put them together.</summary>
  private static ThmCatalog Build(ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes, bool isChecked)
  {
    if (assets is null) throw new ArgumentNullException(nameof(assets));
    if (degeneration is null) throw new ArgumentNullException(nameof(degeneration));
    if (themes is null) throw new ArgumentNullException(nameof(themes));

    var (assetsCopy, degenerationCopy, themesCopy) = ThemeCopy.Parts(assets, degeneration, themes);
    if (isChecked) ThrowOnErrors(CatalogValidator.Validate(assetsCopy, degenerationCopy, themesCopy).Errors);
    return new ThmCatalog(assetsCopy, degenerationCopy, ThemeCopy.ByKey(themesCopy, nameof(themes)), isChecked);
  }

  /// <summary>Throw when there are errors, listing the first ones.</summary>
  private static void ThrowOnErrors(IReadOnlyList<LilIssue> errors)
  {
    if (errors.Count == 0) return;
    var lines = errors.Take(MaxListedErrors).Select(error => error.ToString());
    if (errors.Count > MaxListedErrors) lines = lines.Append(Invariant($"… and {errors.Count - MaxListedErrors} more."));
    throw new ArgumentException(Invariant($"The theme catalog has {errors.Count} error(s):\n{string.Join("\n", lines)}"));
  }
}
