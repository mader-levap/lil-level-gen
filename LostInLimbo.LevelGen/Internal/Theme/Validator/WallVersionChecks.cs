using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using static LostInLimbo.LevelGen.Internal.Theme.Validator.CatalogChecks;

namespace LostInLimbo.LevelGen.Internal.Theme.Validator;

/// <summary>
/// Checks the versions of entities for walls (<see cref="ThmAsset.VersionOf"/>): each stands in for its base wherever the walls it needs are, so
/// apart from its looks it has to be the same. Only the space it collides by may be smaller, as it may be open at a wall: a place found for the base then
/// still suits it.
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
      foreach (var box in Collisions(asset).Where(box => !IsCovered(box, Collisions(origin))))
        Report($"collides by {box}, which isn't within one {(box.Clear ? "" : "solid ")}box of its base \"{baseKey}\"; it may need less space than that, but never more");

      void Report(string problem) => checks.Error(EnIssueCode.CatalogWallVersionInvalid, path, $"it {problem}.");
    }
  }

  /// <summary>Names of the fields in which a version may not differ from its base, but does: those that decide where something is chosen and where it fits.</summary>
  private static IEnumerable<string> Differences(ThmAsset version, ThmAsset origin)
  {
    if (!version.Tags.ToHashSet().SetEquals(origin.Tags)) yield return nameof(ThmAsset.Tags);
    if (version.Box != origin.Box) yield return nameof(ThmAsset.Box);
    if (version.InnerBox != origin.InnerBox) yield return nameof(ThmAsset.InnerBox);
    if (version.Occupancy != origin.Occupancy) yield return nameof(ThmAsset.Occupancy);
    if (version.RestFaces != origin.RestFaces) yield return nameof(ThmAsset.RestFaces);
    if (version.Mount != origin.Mount) yield return nameof(ThmAsset.Mount);
    if (!version.Clearance.SequenceEqual(origin.Clearance)) yield return nameof(ThmAsset.Clearance);
  }

  /// <summary>The boxes an entity asset collides by: those it lists, or its own as a solid one; none without a box, which is reported elsewhere.</summary>
  private static IReadOnlyList<LilMapCollision> Collisions(ThmAsset asset) =>
    asset.MapCollisions.Count > 0 ? asset.MapCollisions : asset.Box is { } box ? [new(box.Min, box.Max)] : [];

  /// <summary>
  /// Whether a box of a version takes no space that its base doesn't: it lies within one box of the base, which is solid if it is. A solid box keeps everything
  /// out that a clear one does, so a clear one may lie within it. Without any box of the base there is nothing to compare.
  /// </summary>
  private static bool IsCovered(LilMapCollision box, IReadOnlyList<LilMapCollision> origin) => origin.Count == 0 || origin.Any(other =>
    (box.Clear || !other.Clear) && Vector3.Max(box.Min, other.Min) == box.Min && Vector3.Min(box.Max, other.Max) == box.Max);
}
