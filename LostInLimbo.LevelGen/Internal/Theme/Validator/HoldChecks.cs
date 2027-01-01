using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Internal.Generator.Map;
using static System.FormattableString;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>Checks the places at which entities hold others (<see cref="ThmAsset.Holds"/>), and what may be held there.</summary>
internal static class HoldChecks
{
  /// <summary>Check the holds of every entity.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var taken = new SortedSet<string>(System.StringComparer.Ordinal);
    foreach (var (key, asset) in checks.Assets.Assets)
    {
      if (asset.Kind != EnThmAssetKind.Entity || asset.Holds.Count == 0) continue; // on other kinds the field is refused
      var path = $"{AssetsPath}/{key}";
      if (asset.Box is { } box && StackingRules.HoldsProblem(box.Min, box.Max, asset.Holds.Select(hold => hold.Position).ToArray(), isEntryZero: false) is { } problem)
        checks.Error(EnIssueCode.CatalogHoldInvalid, path, $"{problem}.");
      for (var index = 0; index < asset.Holds.Count; index++)
      {
        var tag = asset.Holds[index].Takes;
        if (!TagNamespaces.IsValid(tag) || tag[0] == TagNamespaces.Structural)
          checks.Error(EnIssueCode.CatalogHoldInvalid, path, Invariant($"hold {index} takes \"{tag}\", which isn't a tag of assets."));
        else if (!checks.Assets.Assets.Values.Any(other => other.Kind == EnThmAssetKind.Entity && other.Tags.Contains(tag)))
          checks.Warn(EnIssueCode.CatalogHoldUnused, path, Invariant($"no entity asset has the tag {tag} of hold {index}, so nothing is ever held there."));
        else taken.Add(tag);
      }
    }

    // What is held has no mount, so only a body claims its space.
    foreach (var (key, asset) in checks.Assets.Assets)
      if (taken.FirstOrDefault(asset.Tags.Contains) is { } tag && (asset.Kind != EnThmAssetKind.Entity || asset.Occupancy != EnOccupancy.Body))
        checks.Error(EnIssueCode.CatalogHoldInvalid, $"{AssetsPath}/{key}", $"it has the tag {tag}, which something holds, but isn't an entity with occupancy Body alone.");
  }
}
