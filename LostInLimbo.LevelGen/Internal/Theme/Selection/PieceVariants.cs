using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// Draws the looks of placed assets (<see cref="VariantLooks"/>): one per area and asset, or one per piece for assets of
/// <see cref="EnVariantScope.Piece"/>. Deterministic: a look depends only on the area, the asset and, where it counts, the
/// piece, never on what was drawn before.
/// </summary>
/// <remarks>
/// More degeneration moves a draw only towards the worn looks and makes only more components differ from their opening, so
/// one level at rising degeneration wears bit by bit. Looks per area are remembered: use one object only while the areas
/// stay as they are.
/// </remarks>
internal sealed class PieceVariants
{
  /// <summary>Bits of a seed that are dropped to leave the 53 a double holds exactly.</summary>
  private const int DroppedBits = 11;

  /// <summary>2⁵³, the number of values the kept bits have.</summary>
  private const double Steps = 1L << (64 - DroppedBits);

  /// <summary>Degeneration data.</summary>
  private readonly ThmDegeneration _decay;

  /// <summary>Looks drawn per area.</summary>
  private readonly Dictionary<(int AreaId, string Key), int> _areaLooks = new();

  /// <summary>Create for a catalog's degeneration data.</summary>
  /// <param name="decay">The data.</param>
  public PieceVariants(ThmDegeneration decay) => _decay = decay ?? throw new ArgumentNullException(nameof(decay));

  /// <summary>The look of an asset.</summary>
  /// <param name="key">Key of the asset.</param>
  /// <param name="asset">The asset.</param>
  /// <param name="scope">The area that decides.</param>
  /// <param name="source">Tells pieces of one area apart; counts only for assets of <see cref="EnVariantScope.Piece"/>.</param>
  /// <returns>0 for the base look, otherwise the number of the variant from 1.</returns>
  public int Of(string key, ThmAsset asset, LookScope scope, long source)
  {
    if (asset.Variants.Count == 0) return 0;
    if (asset.VariantScope == EnVariantScope.Piece) return Draw(asset, scope, SeedDerivation.Derive(SeedOf(key, scope), source));
    if (_areaLooks.TryGetValue((scope.AreaId, key), out var known)) return known;
    var look = Draw(asset, scope, SeedOf(key, scope));
    _areaLooks.Add((scope.AreaId, key), look);
    return look;
  }

  /// <summary>
  /// The look of an opening's component: the opening's, when the component has one with that number, otherwise the base look.
  /// With degeneration it may be one of its own instead (<see cref="ThmDegeneration.ComponentMismatch"/>).
  /// </summary>
  /// <param name="component">The component's asset.</param>
  /// <param name="openingLook">Look drawn for the opening.</param>
  /// <param name="scope">The area that decides for the opening.</param>
  /// <param name="openingId">Id of the opening.</param>
  /// <param name="index">Index of the component in its opening asset.</param>
  /// <returns>0 for the base look, otherwise the number of the variant from 1.</returns>
  public int OfComponent(ThmAsset component, int openingLook, LookScope scope, int openingId, int index)
  {
    if (component.Variants.Count == 0) return 0;
    var seed = SeedDerivation.Derive(SeedDerivation.Derive(scope.Seed, SeedChannels.Mismatch), openingId, index);
    if (Number(seed) < _decay.ComponentMismatch * DegenerationCurve.Progress(_decay, scope.Degeneration))
      return Draw(component, scope, SeedDerivation.Mix(seed));
    return Shared(component, openingLook);
  }

  /// <summary>The look an asset takes over from another by number.</summary>
  /// <param name="asset">The asset that takes it.</param>
  /// <param name="look">Number of the look.</param>
  /// <returns>The number; 0, the base look, when the asset has none with it.</returns>
  public static int Shared(ThmAsset asset, int look) => look >= 0 && look <= asset.Variants.Count ? look : 0;

  /// <summary>Seed of an asset's look in an area.</summary>
  private static long SeedOf(string key, LookScope scope) => SeedDerivation.Derive(scope.Seed, SeedChannels.Variant, SeedDerivation.FromText(CatalogKeys.Normalize(key)));

  /// <summary>Draw a look with a seed.</summary>
  private int Draw(ThmAsset asset, LookScope scope, long seed) =>
    VariantLooks.Choose(VariantLooks.Weights(asset, scope.Path, _decay, scope.Degeneration), Number(seed));

  /// <summary>A seed as a number in [0, 1), from its top 53 bits.</summary>
  private static double Number(long seed) => (seed >>> DroppedBits) / Steps;
}
