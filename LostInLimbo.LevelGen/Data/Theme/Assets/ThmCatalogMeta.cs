using System.Collections.Generic;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Technical facts that hold for all models and textures of a catalog, for whoever makes and checks them. An asset may have its own
/// (<see cref="ThmAssetMeta"/>), which come first. Generation never reads them.
/// </summary>
public sealed record ThmCatalogMeta
{
  /// <summary>Resolution of textures in pixels per meter of surface, along each side; above 0; null when the catalog gives none.
  /// Not for models with a <see cref="ThmAssetMeta.TextureSize"/>.</summary>
  public int? TextureRes { get; init; }

  /// <summary>
  /// Most triangles a model should have, by tag of its asset, e.g. 300 for <c>t.lamp</c>; each above 0; not null. Of several tags
  /// that match, the highest number counts. An asset without a number of its own that nothing here matches has no budget.
  /// </summary>
  /// <remarks>Tags match exactly, with their namespace: <c>t.lamp</c> says nothing about <c>t.lamp.wall</c>.</remarks>
  public IReadOnlyDictionary<string, int> TriangleBudget { get; init; } = new Dictionary<string, int>();
}
