using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Everything themes choose from, shared by all of them (<c>_assets.json</c>). Each table has its own keys, so a boundary type
/// and an asset may share one. Keys are dotted, e.g. <c>home.sideTable</c>; upper and lower case make no difference
/// (<see cref="ThmCatalog"/>), and generation never parses them.
/// </summary>
public sealed record ThmAssets
{
  /// <summary>Format version; see <see cref="ThmCatalog.CurrentCatalogVersion"/>.</summary>
  public int CatalogVersion { get; init; } = ThmCatalog.CurrentCatalogVersion;

  /// <summary>
  /// Name of the whole catalog, written like a key, e.g. <c>placeholder</c>; not empty. A saved world keeps it with the catalog, so
  /// a consumer with several catalogs can tell which one a level was made from. Generation never reads it.
  /// </summary>
  public string Id { get; init; } = "";

  /// <summary>
  /// What holds for all assets and materials, for whoever makes them: style, level of detail, texture sizes and so on. Null or
  /// empty when nobody wrote it. Generation never reads it.
  /// </summary>
  public string? Description { get; init; }

  /// <summary>
  /// Technical facts that hold for all models and textures, for whoever makes and checks them; null for none. Generation never
  /// reads it.
  /// </summary>
  public ThmCatalogMeta? Meta { get; init; }

  /// <summary>Structure of walls, slabs and railings, by key; not null.</summary>
  public IReadOnlyDictionary<string, ThmBoundaryType> BoundaryTypes { get; init; } = new Dictionary<string, ThmBoundaryType>();

  /// <summary>
  /// Colors with weights, by key; not null. A material whose parameter <c>color</c> doesn't start with <c>#</c> names one of these sets, and
  /// every piece gets one of its colors (<see cref="Api.Map.MaterialColorSets"/>).
  /// </summary>
  public IReadOnlyDictionary<string, IReadOnlyList<ThmColor>> ColorSets { get; init; } = new Dictionary<string, IReadOnlyList<ThmColor>>();

  /// <summary>
  /// Images with several pictures, by key; not null. A material with the parameter <c>textureSet</c> names one of these sets, and every piece
  /// shows one of its pictures (<see cref="Api.Map.MaterialTextureSets"/>).
  /// </summary>
  public IReadOnlyDictionary<string, ThmTextureSet> TextureSets { get; init; } = new Dictionary<string, ThmTextureSet>();

  /// <summary>
  /// Ways in which surfaces wear out, by key; not null. A material with the parameter <c>wear</c> names one of these sets
  /// (<see cref="Api.Map.MaterialWearSets"/>). Only for consumers; generation never reads them.
  /// </summary>
  public IReadOnlyDictionary<string, ThmWearSet> WearSets { get; init; } = new Dictionary<string, ThmWearSet>();

  /// <summary>Surface looks, by key; not null. A finish in a map names one of these.</summary>
  public IReadOnlyDictionary<string, ThmMaterial> Materials { get; init; } = new Dictionary<string, ThmMaterial>();

  /// <summary>Everything that can be placed, by key; not null.</summary>
  public IReadOnlyDictionary<string, ThmAsset> Assets { get; init; } = new Dictionary<string, ThmAsset>();
}
