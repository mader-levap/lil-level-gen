using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.Themes;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Data.Theme;

/// <summary>
/// The complete theme data of a level: assets, degeneration data and themes. Immutable, so worlds and sessions can share one.
/// Dictionaries enumerate in key order (strings ordinal), never in the order they were given in.
/// </summary>
public sealed class ThmCatalog
{
  /// <summary>Version of the catalog format, the same for all its files.</summary>
  public const int CurrentCatalogVersion = 1;

  /// <summary>Create from parts that are already copies.</summary>
  private ThmCatalog(ThmAssets assets, ThmDegeneration degeneration, IReadOnlyDictionary<string, ThmTheme> themes)
  {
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

  /// <summary>
  /// Create a catalog from its parts. Everything is copied, so later changes to the given collections don't reach it. The
  /// order of the themes doesn't matter. Deterministic.
  /// </summary>
  /// <param name="assets">Boundary types, materials and assets.</param>
  /// <param name="degeneration">Degeneration data.</param>
  /// <param name="themes">Themes, each with its own key.</param>
  /// <returns>The catalog.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">
  /// A theme, a collection or an entry of one is null or an enum key is undefined (the message names the path), or two
  /// themes share a key.
  /// </exception>
  public static ThmCatalog Create(ThmAssets assets, ThmDegeneration degeneration, IEnumerable<ThmTheme> themes)
  {
    if (assets is null) throw new ArgumentNullException(nameof(assets));
    if (degeneration is null) throw new ArgumentNullException(nameof(degeneration));
    if (themes is null) throw new ArgumentNullException(nameof(themes));

    return new ThmCatalog(
      ThemeCopy.Of(assets, nameof(assets)),
      ThemeCopy.Of(degeneration, nameof(degeneration)),
      ThemeCopy.ByKey(themes, nameof(themes)));
  }
}
