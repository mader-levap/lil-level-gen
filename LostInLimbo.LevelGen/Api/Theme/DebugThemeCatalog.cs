using System;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Internal.Theme.Debug;

namespace LostInLimbo.LevelGen.Api.Theme;

/// <summary>
/// The debug theme catalog, built in code: one theme, <c>debug</c>, with the plain colored boxes of the placeholder builder.
/// It needs no files, so it serves generation without game content, tests and tools.
/// </summary>
/// <remarks>
/// Its assets have no <see cref="ThmAsset.Model"/>: a consumer draws them by key. Its materials have one parameter,
/// <c>color</c>, as <c>#RRGGBB</c>. Degeneration changes nothing in it.
/// </remarks>
public static class DebugThemeCatalog
{
  /// <summary>The catalog's <see cref="ThmAssets.Id"/>.</summary>
  public const string Id = "debug";

  /// <summary>The instance behind <see cref="Shared"/>; built at the first use.</summary>
  private static readonly Lazy<ThmCatalog> LazyShared = new(Create);

  /// <summary>A shared instance for tests and tools; a catalog never changes, so worlds may share it.</summary>
  internal static ThmCatalog Shared => LazyShared.Value;

  /// <summary>Build the catalog. Deterministic: equal every time.</summary>
  /// <returns>The catalog; it has no errors and no warnings.</returns>
  public static ThmCatalog Create() => ThmCatalog.Create(
    new ThmAssets
    {
      Id = Id,
      BoundaryTypes = DebugStructure.BoundaryTypes(),
      Materials = DebugMaterials.All(),
      Assets = DebugTheme.Assets(),
    },
    new ThmDegeneration(),
    [DebugTheme.Theme()]);
}
