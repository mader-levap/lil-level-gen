using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Runs all checks of a theme catalog. Every check always runs, so one call lists every problem. Deterministic: issues come
/// in the order assets, openings, degeneration, themes, default looks, each by key.
/// </summary>
internal static class CatalogValidator
{
  /// <summary>Check the parts of a catalog.</summary>
  /// <param name="assets">Shared tables, copied by <see cref="ThemeCopy"/>.</param>
  /// <param name="degeneration">Degeneration data, copied likewise.</param>
  /// <param name="themes">Themes, copied likewise, in key order; keys may repeat.</param>
  /// <returns>Every issue found.</returns>
  public static LilResult Validate(ThmAssets assets, ThmDegeneration degeneration, IReadOnlyList<ThmTheme> themes)
  {
    var checks = new CatalogChecks(assets, degeneration, themes);
    AssetChecks.Check(checks);
    OpeningChecks.Check(checks);
    MovingPartChecks.Check(checks);
    WallVersionChecks.Check(checks);
    HoldChecks.Check(checks);
    ColorSetChecks.Check(checks);
    TextureSetChecks.Check(checks);
    WearSetChecks.Check(checks);
    SurfaceMaterialChecks.Check(checks);
    DegenerationChecks.Check(checks);
    ThemeChecks.Check(checks);
    DefaultsChecks.Check(checks);
    return checks.Issues.ToResult();
  }
}
