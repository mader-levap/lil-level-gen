using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Validator;

namespace LostInLimbo.LevelGen.Api.Theme;

/// <summary>
/// Public entry point for checking theme data: that everything it names exists and fits its place, that required values are
/// there and in range, and that a theme has the defaults builders rely on.
/// </summary>
/// <remarks>
/// All checks run every time and nothing is left out, so one call lists every problem. Issues name entries by path
/// (<see cref="LilIssueSubject.Key"/>). See <see cref="LilResult"/> for the result shape.
/// </remarks>
public static class ThemeCatalogValidation
{
  /// <summary>
  /// Check the parts of a catalog, e.g. while they are being edited: also ones that <see cref="ThmCatalog.Create"/> refuses.
  /// </summary>
  /// <param name="assets">Boundary types, materials and assets.</param>
  /// <param name="degeneration">Degeneration data.</param>
  /// <param name="themes">Themes, in any order.</param>
  /// <returns>
  /// Every issue found; its <see cref="LilResult.Success"/> is true without errors, warnings never fail it. Deterministic, and
  /// the same whatever the order of the input.
  /// </returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">A theme, a collection or an entry of one is null, an enum key is undefined, or two keys of a table differ only in case.</exception>
  public static LilResult Validate(ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes)
  {
    if (assets is null) throw new ArgumentNullException(nameof(assets));
    if (degeneration is null) throw new ArgumentNullException(nameof(degeneration));
    if (themes is null) throw new ArgumentNullException(nameof(themes));

    var parts = ThemeCopy.Parts(assets, degeneration, themes);
    return CatalogValidator.Validate(parts.Assets, parts.Degeneration, parts.Themes);
  }

  /// <summary>Check a built catalog, e.g. one that came with a loaded world.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>Every issue found, as for the parts.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="catalog"/> is null.</exception>
  public static LilResult Validate(ThmCatalog catalog)
  {
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));

    return CatalogValidator.Validate(catalog.Assets, catalog.Degeneration, catalog.Themes.Values.ToArray());
  }
}
