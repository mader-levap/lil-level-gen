using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// The entries of a theme catalog a map builder asks for by name and can't build without. A builder that picks by tags and theme
/// defaults needs none.
/// </summary>
internal sealed record CatalogNeeds
{
  /// <summary>Nothing.</summary>
  public static CatalogNeeds None { get; } = new();

  /// <summary>Keys of themes.</summary>
  public IReadOnlyList<string> Themes { get; init; } = [];

  /// <summary>Zones, each with the key of its theme.</summary>
  public IReadOnlyList<(string Theme, string Zone)> Zones { get; init; } = [];

  /// <summary>Keys of boundary types.</summary>
  public IReadOnlyList<string> BoundaryTypes { get; init; } = [];

  /// <summary>Keys of materials.</summary>
  public IReadOnlyList<string> Materials { get; init; } = [];

  /// <summary>Keys of assets, each with the kind it must have.</summary>
  public IReadOnlyList<(string Key, EnThmAssetKind Kind)> Assets { get; init; } = [];

  /// <summary>
  /// Finds the first entry the catalog lacks, in the order of the properties here. Only presence and an asset's kind are checked,
  /// not whether the entry still suits the builder. Deterministic.
  /// </summary>
  /// <param name="catalog">The catalog.</param>
  /// <returns>What is missing, e.g. <c>boundary type 'wall'</c>; null when the catalog has everything.</returns>
  public string? FindMissing(ThmCatalog catalog)
  {
    var tables = catalog.Assets;
    return Themes.Where(theme => !catalog.Themes.ContainsKey(theme)).Select(theme => $"theme '{theme}'")
      .Concat(Zones.Where(need => !(catalog.Themes.TryGetValue(need.Theme, out var theme) && theme.Zones.ContainsKey(need.Zone)))
        .Select(need => $"zone '{need.Zone}' of theme '{need.Theme}'"))
      .Concat(BoundaryTypes.Where(type => !tables.BoundaryTypes.ContainsKey(type)).Select(type => $"boundary type '{type}'"))
      .Concat(Materials.Where(material => !tables.Materials.ContainsKey(material)).Select(material => $"material '{material}'"))
      .Concat(Assets.Where(need => !(tables.Assets.TryGetValue(need.Key, out var asset) && asset.Kind == need.Kind))
        .Select(need => $"asset '{need.Key}' of kind {need.Kind}"))
      .FirstOrDefault();
  }
}
