using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Edit.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Theme;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Parts;

/// <summary>
/// Copies catalog entries into a map's tables under their own keys. Adding one again gives the same index. Deterministic.
/// </summary>
internal static class CatalogEntries
{
  /// <summary>Add an entity asset as an entity type: its boxes, slots, surfaces and resolved rest faces.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="key">Key of the asset.</param>
  /// <returns>Index of the type.</returns>
  /// <exception cref="ArgumentException">
  /// The catalog has no <see cref="EnThmAssetKind.Entity"/> asset of that key, or the map has another type of that key.
  /// </exception>
  public static ushort AddEntityType(LevelMapEditor editor, ThmCatalog catalog, string key)
  {
    var asset = Find(catalog, key, EnThmAssetKind.Entity);
    return editor.AddEntityType(new LilEntityTypeSpec
    {
      Key = key,
      BoxMin = asset.BoxMin!.Value, // a checked catalog has both corners of every entity's box
      BoxMax = asset.BoxMax!.Value,
      InnerMin = asset.InnerMin,
      InnerMax = asset.InnerMax,
      Occupancy = asset.Occupancy,
      Surfaces = asset.Surfaces.Select(surface => new LilEntitySurface(surface.Min, surface.Max, surface.Face)).ToArray(),
      RestFaces = AssetRules.RestFacesOf(asset),
    });
  }

  /// <summary>
  /// Add the key of an opening or dressing asset, and of every asset that may be realized for it: its parts, its mirrored twin
  /// and its components, and theirs in turn. So realization never adds a string.
  /// </summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="key">Key of the asset.</param>
  /// <returns>String id of the key.</returns>
  /// <exception cref="ArgumentException">
  /// The catalog has no <see cref="EnThmAssetKind.Opening"/> or <see cref="EnThmAssetKind.Dressing"/> asset of that key.
  /// </exception>
  public static int AddAsset(LevelMapEditor editor, ThmCatalog catalog, string key)
  {
    Find(catalog, key, EnThmAssetKind.Opening, EnThmAssetKind.Dressing);
    var id = editor.Intern(key);
    var seen = new HashSet<string> { key };
    var waiting = new Queue<string>(seen);
    while (waiting.Count > 0)
    {
      var asset = catalog.Assets.Assets[waiting.Dequeue()];
      foreach (var other in NamedBy(asset))
      {
        if (!seen.Add(other)) continue;
        editor.Intern(other);
        waiting.Enqueue(other);
      }
    }
    return id;
  }

  /// <summary>Add a boundary type.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="key">Key of the boundary type.</param>
  /// <returns>Its index.</returns>
  /// <exception cref="ArgumentException">The catalog has no such boundary type, or the map has another one of that key.</exception>
  public static ushort AddBoundaryType(LevelMapEditor editor, ThmCatalog catalog, string key)
  {
    if (key is null || !catalog.Assets.BoundaryTypes.TryGetValue(key, out var type))
      throw new ArgumentException($"The catalog has no boundary type \"{key}\".", nameof(key));
    return editor.AddBoundaryType(new LilBoundaryTypeSpec { Key = key, Kind = type.Kind, Flags = type.Flags, Thickness = type.Thickness });
  }

  /// <summary>Add a material as a finish.</summary>
  /// <param name="editor">Editor of the map.</param>
  /// <param name="catalog">The catalog.</param>
  /// <param name="key">Key of the material.</param>
  /// <returns>Index of the finish.</returns>
  /// <exception cref="ArgumentException">The catalog has no such material.</exception>
  public static ushort AddFinish(LevelMapEditor editor, ThmCatalog catalog, string key)
  {
    if (key is null || !catalog.Assets.Materials.ContainsKey(key))
      throw new ArgumentException($"The catalog has no material \"{key}\".", nameof(key));
    return editor.AddFinish(key);
  }

  /// <summary>An asset of one of the given kinds.</summary>
  /// <param name="catalog">The catalog.</param>
  /// <param name="key">Key of the asset.</param>
  /// <param name="kinds">Kinds it may have.</param>
  /// <returns>The asset.</returns>
  /// <exception cref="ArgumentException">The catalog has no such asset.</exception>
  public static ThmAsset Find(ThmCatalog catalog, string key, params EnThmAssetKind[] kinds)
  {
    if (key is not null && catalog.Assets.Assets.TryGetValue(key, out var asset) && kinds.Contains(asset.Kind)) return asset;
    throw new ArgumentException($"The catalog has no {string.Join(" or ", kinds)} asset \"{key}\".", nameof(key));
  }

  /// <summary>Keys of the assets an asset names, in a fixed order; may repeat.</summary>
  private static IEnumerable<string> NamedBy(ThmAsset asset)
  {
    if (asset.Parts is { } parts)
    {
      yield return parts.Left;
      yield return parts.Middle;
      yield return parts.Right;
    }
    if (asset.Mirror is { } mirror) yield return mirror;
    foreach (var component in asset.Components) yield return component.Asset;
  }
}
