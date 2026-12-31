using System;
using System.Collections.Generic;
using System.Linq;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// The versions a catalog has of its entities for walls (<see cref="ThmAsset.VersionOf"/>), and which of them suits some walls. Deterministic: the
/// order of the catalog's entries makes no difference. Works on a broken catalog, too: versions of something it lacks are left out.
/// Immutable.
/// </summary>
internal sealed class WallVersions
{
  /// <summary>Versions by the key of their base, the first choice first: more walls before fewer, then those with a wall behind, then by key.</summary>
  private readonly Dictionary<string, (string Key, EnThmSides Walls)[]> _versions;

  /// <summary>Key of the base by that of a version.</summary>
  private readonly Dictionary<string, string> _bases;

  /// <summary>Collect the versions.</summary>
  /// <param name="assets">Assets by key.</param>
  /// <exception cref="ArgumentNullException"><paramref name="assets"/> is null.</exception>
  public WallVersions(IReadOnlyDictionary<string, ThmAsset> assets)
  {
    if (assets is null) throw new ArgumentNullException(nameof(assets));
    var found = assets.Where(asset => asset.Value is { Kind: EnThmAssetKind.Entity, VersionOf: { } origin }
      && assets.TryGetValue(origin, out var other) && other is { Kind: EnThmAssetKind.Entity, VersionOf: null }).ToList();
    _bases = found.ToDictionary(asset => asset.Key, asset => asset.Value.VersionOf!);
    _versions = found.Where(asset => asset.Value.NeedsWalls != EnThmSides.None).GroupBy(asset => asset.Value.VersionOf!).ToDictionary(group => group.Key,
      group => group.Select(asset => (asset.Key, asset.Value.NeedsWalls)).OrderByDescending(version => CountOf(version.NeedsWalls))
        .ThenByDescending(version => version.NeedsWalls & EnThmSides.YMinus).ThenBy(version => version.Key, CatalogKeys.Comparer)
        .ThenBy(version => version.Key, StringComparer.Ordinal).ToArray());
  }

  /// <summary>Keys of all versions.</summary>
  public IEnumerable<string> Keys => _bases.Keys;

  /// <summary>Whether an asset, or the one it is a version of, has versions for walls.</summary>
  /// <param name="key">Key of any asset.</param>
  /// <returns>True when the walls around it make a difference.</returns>
  public bool HasVersions(string key) => _versions.ContainsKey(BaseOf(key));

  /// <summary>
  /// The version of an asset for the walls that are there: the one that uses most of them, never one that needs a wall that isn't there.
  /// </summary>
  /// <param name="key">Key of the asset; of a version, its base counts.</param>
  /// <param name="walls">The sides with a wall.</param>
  /// <returns>Key of the version; that of the base when none suits.</returns>
  public string For(string key, EnThmSides walls)
  {
    key = BaseOf(key);
    if (_versions.TryGetValue(key, out var versions))
      foreach (var (version, needed) in versions)
        if ((needed & ~walls) == 0) return version;
    return key;
  }

  /// <summary>The asset that another one is a version of.</summary>
  /// <param name="key">Key of any asset.</param>
  /// <returns>Key of its base; the key itself when it is no version.</returns>
  public string BaseOf(string key) => _bases.TryGetValue(key, out var origin) ? origin : key;

  /// <summary>How many sides there are.</summary>
  private static int CountOf(EnThmSides sides)
  {
    var count = 0;
    for (var rest = (int)sides; rest != 0; rest &= rest - 1) count++;
    return count;
  }
}
