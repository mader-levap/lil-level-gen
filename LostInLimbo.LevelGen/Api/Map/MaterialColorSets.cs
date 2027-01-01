using System;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Api.Map;

/// <summary>
/// Colors of materials. The parameter <see cref="ColorParameter"/> of a material is either a color, which starts with <c>#</c>, or the key of a
/// color set (<see cref="ThmAssets.ColorSets"/>), from which every piece gets one by its <see cref="LilPiece.ColorSeed"/>. Every consumer
/// asks here, so all show the same. Pure and deterministic.
/// </summary>
public static class MaterialColorSets
{
  /// <summary>Parameter of a material that holds its color or names its color set.</summary>
  public const string ColorParameter = "color";

  /// <summary>What a color starts with, and the key of a set doesn't.</summary>
  private const char ColorStart = '#';

  /// <summary>The color set a material names.</summary>
  /// <param name="material">The material.</param>
  /// <returns>Key of the set, which may not exist; null when the material has a color of its own or none.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="material"/> is null.</exception>
  public static string? SetOf(ThmMaterial material)
  {
    if (material is null) throw new ArgumentNullException(nameof(material));
    return material.Params.TryGetValue(ColorParameter, out var text) && !IsColor(text) ? text : null;
  }

  /// <summary>The color of a material on a piece. Colors aren't checked here; a validated catalog has only valid ones in its sets.</summary>
  /// <param name="assets">Shared tables of the catalog.</param>
  /// <param name="material">The material.</param>
  /// <param name="colorSeed">The piece's <see cref="LilPiece.ColorSeed"/>; 0 takes the first color of a set.</param>
  /// <returns>The color as the catalog writes it; null when the material has none, or its set doesn't exist or is empty.</returns>
  /// <exception cref="ArgumentNullException">A reference argument is null.</exception>
  public static string? ColorOf(ThmAssets assets, ThmMaterial material, int colorSeed)
  {
    if (assets is null) throw new ArgumentNullException(nameof(assets));
    if (material is null) throw new ArgumentNullException(nameof(material));
    if (!material.Params.TryGetValue(ColorParameter, out var text)) return null;
    if (IsColor(text)) return text;
    if (string.IsNullOrWhiteSpace(text) || !assets.ColorSets.TryGetValue(text, out var colors) || colors.Count == 0) return null;
    if (colorSeed == 0 || colors.Count == 1) return colors[0].Color;

    var weights = new int[colors.Count];
    for (var index = 0; index < weights.Length; index++) weights[index] = SelectionWeights.Scale(colors[index].Weight);
    // With the set's key, or things with different sets in one room would always be drawn alike.
    var seed = SeedDerivation.Derive(colorSeed, SeedDerivation.FromText(CatalogKeys.Normalize(text)));
    return colors[VariantLooks.Choose(weights, PieceVariants.Number(seed))].Color;
  }

  /// <summary>Whether the text of the parameter is a color, good or bad, and not the key of a set.</summary>
  private static bool IsColor(string text) => text.Length > 0 && text[0] == ColorStart;
}
