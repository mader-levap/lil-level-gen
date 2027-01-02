using System.Text.Json.Serialization;
using LostInLimbo.LevelGen.Internal.Serialization;

namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>
/// Technical facts about the model of one asset, for whoever makes and checks it. Only for exceptions: what is null here follows
/// from <see cref="ThmCatalogMeta"/>. When assets share a model, the highest number of them counts, and the size with the most pixels. Generation never reads them.
/// </summary>
public sealed record ThmAssetMeta
{
  /// <summary>
  /// Most triangles the model should have, above 0; null for what <see cref="ThmCatalogMeta.TriangleBudget"/> says about the asset's
  /// tags. May be higher or lower than that.
  /// </summary>
  public int? Triangles { get; init; }

  /// <summary>
  /// Size of its color images in pixels, both sides above 0; null for images as fine as <see cref="ThmCatalogMeta.TextureRes"/> says,
  /// which doesn't count otherwise. Holds for the images of all slots and variants, except those of texture sets, which say it
  /// themselves (<see cref="ThmTextureSet.Image"/>). In JSON <c>[128, 64]</c>, or just <c>128</c> for 128 x 128.
  /// </summary>
  [JsonConverter(typeof(SquareOrPixelSizeJsonConverter))]
  public ThmPixelSize? TextureSize { get; init; }
}
