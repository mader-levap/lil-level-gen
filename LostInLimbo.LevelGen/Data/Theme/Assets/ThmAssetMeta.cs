namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Technical facts about the model of one asset, for whoever makes and checks it. Only for exceptions: what is null here follows
/// from <see cref="ThmCatalogMeta"/>. When assets share a model, the highest number of them counts. Generation never reads them.
/// </summary>
public sealed record ThmAssetMeta
{
  /// <summary>
  /// Most triangles the model should have, above 0; null for what <see cref="ThmCatalogMeta.TriangleBudget"/> says about the asset's
  /// tags. May be higher or lower than that.
  /// </summary>
  public int? Triangles { get; init; }

  /// <summary>
  /// Longest side of its color images in pixels, above 0, e.g. 128 for 128 x 128 and for 128 x 64; null for images as fine as
  /// <see cref="ThmCatalogMeta.TextureRes"/> says, which doesn't count otherwise. Holds for the images of all slots and variants.
  /// </summary>
  public int? TextureSize { get; init; }
}
