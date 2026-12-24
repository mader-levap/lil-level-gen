using LostInLimbo.LevelGen.Api.Theme;
using LostInLimbo.LevelGen.Data.Theme;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>
/// Decides whether a catalog is sound enough to generate with. Generation and config generation rely on that, but a catalog that
/// came with a loaded world was never checked.
/// </summary>
internal static class CatalogCheck
{
  /// <summary>
  /// Finds out whether the catalog has errors; warnings are fine. Costs nothing for one made by <see cref="ThmCatalog.Create"/>,
  /// which was checked there. Deterministic.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>The errors as a sentence, or null when there are none.</returns>
  public static string? FindProblem(ThmCatalog catalog)
  {
    if (catalog.IsChecked) return null;
    var result = ThemeCatalogValidation.Validate(catalog);
    return result.Success ? null : $"The theme catalog is invalid: {result.Summary()}";
  }
}
