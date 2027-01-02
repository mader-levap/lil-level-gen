using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// Pictures of materials. The parameter <see cref="TextureSetParameter"/> of a material is the key of a texture set
/// (<see cref="ThmAssets.TextureSets"/>), from which every piece gets one picture by its <see cref="LilPiece.SetSeed"/>, independent of its
/// color (<see cref="MaterialColorSets"/>). Every consumer asks here, so all show the same. Pure and deterministic.
/// </summary>
public static class MaterialTextureSets
{
  /// <summary>Parameter of a material that names its texture set.</summary>
  public const string TextureSetParameter = "textureSet";

  /// <summary>The texture set a material names.</summary>
  /// <param name="material">The material.</param>
  /// <returns>Key of the set, which may not exist; null when the material names none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="material"/> is null.</exception>
  public static string? SetOf(ThmMaterial material)
  {
    if (material is null) throw new ArgumentNullException(nameof(material));
    return material.Params.TryGetValue(TextureSetParameter, out var text) ? text : null;
  }

  /// <summary>The picture of a material on a piece. Its place isn't checked here; a validated catalog has only valid ones in its sets.</summary>
  /// <param name="assets">Shared tables of the catalog.</param>
  /// <param name="material">The material.</param>
  /// <param name="setSeed">The piece's <see cref="LilPiece.SetSeed"/>; 0 takes the first picture of a set.</param>
  /// <returns>The set and one of its pictures; null when the material names none, or its set doesn't exist or is empty.</returns>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static (ThmTextureSet Set, ThmTexture Texture)? TextureOf(ThmAssets assets, ThmMaterial material, int setSeed)
  {
    if (assets is null) throw new ArgumentNullException(nameof(assets));
    if (SetOf(material) is not { } key || string.IsNullOrWhiteSpace(key)) return null;
    if (!assets.TextureSets.TryGetValue(key, out var set) || set.Textures.Count == 0) return null;
    if (setSeed == 0) return (set, set.Textures[0]);

    // With a salt of its own, or a color set with the same key would be drawn alike.
    var seed = SeedDerivation.Derive(setSeed, SeedChannels.Texture, SeedDerivation.FromText(CatalogKeys.Normalize(key)));
    return (set, SetDraws.Draw(set.Textures, texture => texture.Weight, seed));
  }
}
