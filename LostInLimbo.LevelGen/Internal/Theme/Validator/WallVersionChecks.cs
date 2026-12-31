using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the versions of entities for walls (<see cref="ThmAsset.VersionOf"/>): each stands in for its base wherever the walls it needs are, so
/// apart from its looks it has to be the same.
/// </summary>
internal static class WallVersionChecks
{
  /// <summary>Check the versions of every entity.</summary>
  /// <param name="checks">The catalog and where issues go.</param>
  public static void Check(CatalogChecks checks)
  {
    var known = new Dictionary<(string Base, EnThmSides Walls), string>();
    foreach (var (key, asset) in checks.Assets.Assets)
    {
      if (asset.Kind != EnThmAssetKind.Entity) continue; // on other kinds the fields are refused
      var path = $"{AssetsPath}/{key}";
      checks.CheckFlags(path, "NeedsWalls", asset.NeedsWalls);
      if (asset.VersionOf is not { } baseKey)
      {
        if (asset.NeedsWalls != EnThmSides.None) Report($"needs walls ({asset.NeedsWalls}), but VersionOf doesn't name the asset it is a version of");
        continue;
      }
      if (asset.NeedsWalls == EnThmSides.None) Report($"is a version of \"{baseKey}\", but NeedsWalls names no wall that it is for");
      else if (!known.TryAdd((baseKey, asset.NeedsWalls), key)) Report($"needs the same walls ({asset.NeedsWalls}) as the version \"{known[(baseKey, asset.NeedsWalls)]}\"");

      if (checks.FindAsset(path, baseKey, EnThmAssetKind.Entity, "base") is not { } origin) continue;
      if (origin.VersionOf is not null) Report($"is a version of \"{baseKey}\", which is a version itself");
      foreach (var field in Differences(asset, origin)) Report($"has another {field} than its base \"{baseKey}\"; one has to be able to take the place of the other");

      void Report(string problem) => checks.Error(EnIssueCode.CatalogWallVersionInvalid, path, $"it {problem}.");
    }
  }

  /// <summary>Names of the fields in which a version may not differ from its base, but does: those that decide where something is chosen and where it fits.</summary>
  private static IEnumerable<string> Differences(ThmAsset version, ThmAsset origin)
  {
    if (!version.Tags.ToHashSet().SetEquals(origin.Tags)) yield return nameof(ThmAsset.Tags);
    if (version.Box != origin.Box) yield return nameof(ThmAsset.Box);
    if (version.InnerBox != origin.InnerBox) yield return nameof(ThmAsset.InnerBox);
    if (!version.MapCollisions.SequenceEqual(origin.MapCollisions)) yield return nameof(ThmAsset.MapCollisions);
    if (version.Occupancy != origin.Occupancy) yield return nameof(ThmAsset.Occupancy);
    if (version.RestFaces != origin.RestFaces) yield return nameof(ThmAsset.RestFaces);
    if (version.Mount != origin.Mount) yield return nameof(ThmAsset.Mount);
    if (!version.Clearance.SequenceEqual(origin.Clearance)) yield return nameof(ThmAsset.Clearance);
  }
}
