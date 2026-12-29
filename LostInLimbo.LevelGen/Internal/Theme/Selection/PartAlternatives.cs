using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.Degeneration;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// Draws which asset a component of an opening is: its own one or one of its alternatives
/// (<see cref="ThmOpeningComponent.Alternatives"/>). Deterministic: the draw depends only on the area or its unit, the opening and the
/// component's index, never on what was drawn before.
/// </summary>
/// <remarks>
/// Weights work as for looks (<see cref="VariantLooks"/>), with the tags of each part's asset. The number drawn stands for a place
/// in the list, not for a key. So a mirrored twin draws the twin of the same part, and doors of two kinds in one unit get handles of
/// the same style, when their lists are in the same order and the parts have the same index.
/// </remarks>
internal sealed class PartAlternatives
{
  /// <summary>Assets by key.</summary>
  private readonly IReadOnlyDictionary<string, ThmAsset> _assets;

  /// <summary>Says which components differ from the others by degeneration.</summary>
  private readonly PieceVariants _variants;

  /// <summary>Degeneration data.</summary>
  private readonly ThmDegeneration _decay;

  /// <summary>Create for a catalog.</summary>
  /// <param name="assets">Its assets by key.</param>
  /// <param name="variants">Says which components differ from the others by degeneration.</param>
  /// <param name="decay">Its degeneration data.</param>
  public PartAlternatives(IReadOnlyDictionary<string, ThmAsset> assets, PieceVariants variants, ThmDegeneration decay)
  {
    _assets = assets ?? throw new ArgumentNullException(nameof(assets));
    _variants = variants ?? throw new ArgumentNullException(nameof(variants));
    _decay = decay ?? throw new ArgumentNullException(nameof(decay));
  }

  /// <summary>The asset a component is.</summary>
  /// <param name="component">The component.</param>
  /// <param name="index">Its index in the opening asset.</param>
  /// <param name="openingId">Id of the opening.</param>
  /// <param name="area">The area that decides for the opening.</param>
  /// <param name="unit">The unit of that area, for what a unit shares.</param>
  /// <returns>Key of the asset; not checked against the table.</returns>
  public string KeyOf(ThmOpeningComponent component, int index, int openingId, LookScope area, LookScope unit)
  {
    if (component.Alternatives.Count == 0) return component.Asset;
    var isShared = component.AlternativeScope == EnAlternativeScope.Unit && !_variants.IsMismatched(area, openingId, index);
    var scope = isShared ? unit : area;
    var seed = SeedDerivation.Derive(scope.Seed, SeedChannels.Alternative);
    seed = isShared ? SeedDerivation.Derive(seed, index) : SeedDerivation.Derive(seed, openingId, index);
    var place = VariantLooks.Choose(WeightsOf(component, scope), PieceVariants.Number(seed));
    return place == 0 ? component.Asset : component.Alternatives[place - 1].Asset;
  }

  /// <summary>One weight for the own asset and each alternative, in order; 0 for an alternative that a knob value excludes.</summary>
  private int[] WeightsOf(ThmOpeningComponent component, LookScope scope)
  {
    var progress = DegenerationCurve.Progress(_decay, scope.Degeneration);
    var weights = new int[component.Alternatives.Count + 1];
    weights[0] = Weight(1f, TagsOf(component.Asset));
    for (var index = 0; index < component.Alternatives.Count; index++)
    {
      var alternative = component.Alternatives[index];
      var tags = TagsOf(alternative.Asset);
      weights[index + 1] = tags.Any(tag => scope.Path.KnobExclude.Contains(tag)) ? 0 : Weight(alternative.Weight, tags);
    }
    return weights;

    int Weight(float weight, string[] tags) => SelectionWeights.Of(weight, tags, scope.Path.Prefer, [], _decay, progress);
  }

  /// <summary>Tags of an asset; none when the catalog lacks it.</summary>
  private string[] TagsOf(string key) => _assets.TryGetValue(key, out var asset) ? SelectionWeights.SortTags(asset.Tags) : [];
}
