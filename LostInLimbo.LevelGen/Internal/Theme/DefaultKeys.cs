using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Theme.Themes;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>Which assets a default look and an asset name. Deterministic.</summary>
internal static class DefaultKeys
{
  /// <summary>Every asset key in a default look: panels, openings, secret openings, filler, seams and features.</summary>
  /// <param name="defaults">The look.</param>
  /// <returns>The keys, in a fixed order; may repeat.</returns>
  public static IEnumerable<string> AssetsOf(ThmDefaults defaults)
  {
    var panels = defaults.Panels is { } sets ? sets.ByType.Values.Concat(sets.ByKind.Values) : [];
    var threshold = AssetRules.IsNoThreshold(defaults.Seams?.Threshold) ? null : defaults.Seams?.Threshold;
    var single = new[] { defaults.Mass, defaults.Filler, defaults.Seams?.Floor, defaults.Seams?.Wall, defaults.Seams?.Ceiling, threshold };
    return panels.SelectMany(set => new[] { set.TwoSided, set.Half, set.Fill }).Concat(single).OfType<string>()
      .Concat(defaults.Openings.Values.Concat(defaults.SecretOpenings.Values).SelectMany(roles => roles.Values))
      .Concat(defaults.Features?.ByShape.Values ?? []).Concat(defaults.Features?.ByKind.Values ?? []);
  }

  /// <summary>The default asset of an opening.</summary>
  /// <param name="defaults">The look.</param>
  /// <param name="kind">Kind of the opening.</param>
  /// <param name="role">Role of the boundary it is in.</param>
  /// <param name="isSecret">Whether it is disguised.</param>
  /// <returns>The asset's key; null when the look names none.</returns>
  public static string? OpeningOf(ThmDefaults defaults, EnOpeningKind kind, EnBoundaryRole role, bool isSecret) =>
    (isSecret ? defaults.SecretOpenings : defaults.Openings).TryGetValue(kind, out var roles) && roles.TryGetValue(role, out var key) ? key : null;

  /// <summary>
  /// Keys of the assets realized for some assets: those themselves, then their joined parts, mirrored twins, thresholds, components and
  /// moving parts, and theirs in turn. Not the versions for walls: an entity that gets one is of that type from the start.
  /// </summary>
  /// <param name="assets">Assets by key.</param>
  /// <param name="keys">Keys to start from; one the table lacks stays in the result and names nothing.</param>
  /// <returns>The keys without repeats, in the order found.</returns>
  public static IReadOnlyList<string> WithRealized(IReadOnlyDictionary<string, ThmAsset> assets, IEnumerable<string> keys)
  {
    var seen = new HashSet<string>();
    var found = keys.Where(seen.Add).ToList();
    for (var index = 0; index < found.Count; index++)
    {
      if (assets.TryGetValue(found[index], out var asset)) found.AddRange(NamedBy(asset).Where(seen.Add));
    }
    return found;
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
    if (asset.Threshold is { } threshold && !AssetRules.IsNoThreshold(threshold)) yield return threshold;
    foreach (var component in asset.Components)
      foreach (var part in component.GetAssets()) yield return part;
    foreach (var part in asset.MovingParts) yield return part.Asset;
  }
}
