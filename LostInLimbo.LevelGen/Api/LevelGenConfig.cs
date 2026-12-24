using System;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Prop;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Prop;

namespace LostInLimbo.LevelGen.Api;

/// <summary>
/// Generates a full generation configuration from a property dataset and a theme catalog.
/// </summary>
public static class LevelGenConfig
{
  /// <summary>
  /// Create a generation configuration based on the given property dataset. The themes of the level and the
  /// values of their knobs (<see cref="CnfLevelGeneration.Style"/>) are drawn from the catalog; nothing else depends on it.
  /// </summary>
  /// <remarks>
  /// Deterministic when <see cref="PropMain.TextSeed"/> is set: the same property dataset and catalog always
  /// generate an identical configuration. Without a text seed, the clock is used and every call generates a different
  /// configuration (within the constraints defined by the properties).
  /// </remarks>
  /// <param name="propMain">Property dataset.</param>
  /// <param name="catalog">Theme catalog the level will be generated with; pass it to <see cref="LevelGenSession.Start"/> too.</param>
  /// <returns>Generated configuration.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="propMain"/> or <paramref name="catalog"/> is <see langword="null"/>.</exception>
  /// <exception cref="ArgumentOutOfRangeException">A property is out of range; see <see cref="PropMain.Validate"/>.</exception>
  /// <exception cref="ArgumentException">
  /// <see cref="PropMain.TextSeed"/> contains a broken Unicode character; the catalog has errors
  /// (<see cref="Theme.ThemeCatalogValidation"/>); or it has no theme with a weight above 0.
  /// </exception>
  public static CnfLevelGeneration Execute(PropMain propMain, ThmCatalog catalog)
  {
    if (propMain is null) throw new ArgumentNullException(nameof(propMain));
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));

    ConfigGenerator configGenerator = new(propMain, catalog);
    return configGenerator.Execute();
  }
}
