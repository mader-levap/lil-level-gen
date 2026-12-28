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
  /// Resolution of its textures in pixels per meter of surface, along each side; above 0; null for
  /// <see cref="ThmCatalogMeta.TextureRes"/>.
  /// </summary>
  public int? TextureRes { get; init; }
}
