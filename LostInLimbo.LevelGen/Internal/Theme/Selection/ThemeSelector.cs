using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Data.Theme.Assets;
using LostInLimbo.LevelGen.Data.Theme.En;
using LostInLimbo.LevelGen.Data.Utils.Geometry;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Theme.Selection;

/// <summary>
/// Answers which assets and materials of the catalog suit a place, and draws one. Deterministic for the same query and random
/// sequence. Not thread-safe, like its <see cref="ThemeResolver"/>: one per generator.
/// </summary>
/// <remarks>
/// <para>
/// Candidates are what the theme's includes, and those degeneration adds, admit at the path and degeneration, less what the
/// knob values and the query rule out and what doesn't fit. An asset that only stands in for another (a part of a joined row, a
/// mirrored twin, a version for walls) is never one; of two twins naming each other, the first key is.
/// </para>
/// <para>Weights are explained at <see cref="SelectionWeights"/>.</para>
/// </remarks>
internal sealed class ThemeSelector
{
  /// <summary>Resolves the paths of the queries.</summary>
  private readonly ThemeResolver _resolver;

  /// <summary>Told of every query without candidates; null: nobody is.</summary>
  private readonly Action<ThmQuery, bool>? _foundNothing;

  /// <summary>Keys of assets that only stand in for another.</summary>
  private readonly HashSet<string> _standIns;

  /// <summary>Asset includes by theme key, worked out when first asked for.</summary>
  private readonly Dictionary<string, IncludeIndex<ThmAsset>> _assets = [];

  /// <summary>Material includes by theme key, worked out when first asked for.</summary>
  private readonly Dictionary<string, IncludeIndex<ThmMaterial>> _materials = [];

  /// <summary>Create for a catalog.</summary>
  /// <param name="resolver">Resolver with the catalog and the level's knob values.</param>
  /// <param name="foundNothing">
  /// Told of every query without candidates, and whether it asked for materials (otherwise for assets). For tests that look for
  /// gaps in a catalog; none: nobody is told.
  /// </param>
  /// <exception cref="ArgumentNullException"><paramref name="resolver"/> is null.</exception>
  public ThemeSelector(ThemeResolver resolver, Action<ThmQuery, bool>? foundNothing = null)
  {
    _foundNothing = foundNothing;
    _resolver = resolver ?? throw new ArgumentNullException(nameof(resolver));
    _standIns = FindStandIns(resolver.Catalog.Assets.Assets);
    Versions = new WallVersions(resolver.Catalog.Assets.Assets);
  }

  /// <summary>Resolves theme paths with the same knob values.</summary>
  public ThemeResolver Resolver => _resolver;

  /// <summary>The versions of the catalog's entities for the walls around them.</summary>
  public WallVersions Versions { get; }

  #region Assets

  /// <summary>Every asset that answers a query.</summary>
  /// <param name="query">The query.</param>
  /// <returns>The candidates, in key order; empty when there are none or the path has no known theme.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
  /// <exception cref="ArgumentException">The query asks for no kind that can be picked, or sets a field of another kind.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The degeneration is negative or not finite.</exception>
  public IReadOnlyList<ThmCandidate<ThmAsset>> Candidates(ThmQuery query)
  {
    CheckAssetQuery(query);
    var found = Candidates(query, IndexOfAssets, asset => IsFitting(asset, query));
    if (found.Count == 0) _foundNothing?.Invoke(query, false);
    return found;
  }

  /// <summary>Draw one asset that answers a query.</summary>
  /// <param name="query">The query.</param>
  /// <param name="random">Random sequence; one draw with two or more candidates, otherwise untouched.</param>
  /// <returns>The candidate; null when there are none.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  /// <exception cref="ArgumentException">See <see cref="Candidates(ThmQuery)"/>.</exception>
  public ThmCandidate<ThmAsset>? Pick(ThmQuery query, SeededRandom random) => Pick(Candidates(query), random);

  /// <summary>Where an opening asset stands in a slot; see <see cref="OpeningFit.Place"/>.</summary>
  /// <param name="assetKey">Key of the opening asset.</param>
  /// <param name="slot">The slot.</param>
  /// <param name="alignU">Where it stands along U.</param>
  /// <param name="alignV">Where it stands along V; null for the usual place: at the bottom for a doorway or arch, otherwise centered.</param>
  /// <param name="turned">Whether the model is turned round, so its −X end is at the slot's maximum-U end.</param>
  /// <returns>The insets, leaving exactly the asset's clear size; null when it doesn't fit.</returns>
  /// <exception cref="ArgumentException">The catalog has no opening asset of that key.</exception>
  public LilInset? FitOpening(string assetKey, OpeningSlot slot, EnOpeningAlign alignU = EnOpeningAlign.Middle, EnOpeningAlign? alignV = null,
    bool turned = false)
  {
    var assets = _resolver.Catalog.Assets.Assets;
    if (assetKey is null || !assets.TryGetValue(assetKey, out var asset) || asset.Kind != EnThmAssetKind.Opening)
      throw new ArgumentException($"The catalog has no opening asset \"{assetKey}\".", nameof(assetKey));
    return OpeningFit.Place(assets, asset, slot, alignU, alignV, turned);
  }

  /// <summary>Whether an asset has the asked kind and fits the place; the query is checked.</summary>
  private bool IsFitting(ThmAsset asset, ThmQuery query) =>
    asset.Kind == query.Kind
    && (query.MaxBox is not { } room || (asset.Box is { } box && IsWithin(box.Max - box.Min, room)))
    && (query.OpeningSlot is not { } slot || OpeningFit.Fits(_resolver.Catalog.Assets.Assets, asset, slot))
    && (query.Dresses is not { } opening || (asset.Fits is { } fits && fits.Dresses.Contains(opening)));

  /// <summary>Whether a size is within a limit on every axis.</summary>
  private static bool IsWithin(Vector3 size, Vector3 limit) =>
    size.X <= limit.X + MapTolerances.PositionEpsilon && size.Y <= limit.Y + MapTolerances.PositionEpsilon && size.Z <= limit.Z + MapTolerances.PositionEpsilon;

  /// <summary>Check what only an asset query uses.</summary>
  private static void CheckAssetQuery(ThmQuery query)
  {
    if (query is null) throw new ArgumentNullException(nameof(query));
    if (query.Kind is EnThmAssetKind.None or EnThmAssetKind.OpeningPart or EnThmAssetKind.EntityPart || !Enum.IsDefined(typeof(EnThmAssetKind), query.Kind))
      throw new ArgumentException($"Assets of kind {query.Kind} can't be picked.", nameof(query));
    CheckField(query, query.MaxBox != null, nameof(ThmQuery.MaxBox), EnThmAssetKind.Entity);
    CheckField(query, query.OpeningSlot != null, nameof(ThmQuery.OpeningSlot), EnThmAssetKind.Opening);
    CheckField(query, query.Dresses != null, nameof(ThmQuery.Dresses), EnThmAssetKind.Dressing);
  }

  /// <summary>Check that a field of one kind isn't set for another.</summary>
  private static void CheckField(ThmQuery query, bool isSet, string name, EnThmAssetKind kind)
  {
    if (isSet && query.Kind != kind) throw new ArgumentException($"{name} is for {kind} assets, but the query asks for {query.Kind}.", nameof(query));
  }

  /// <summary>Find the assets that only stand in for another: its parts, its mirrored twin and its versions for walls.</summary>
  private static HashSet<string> FindStandIns(IReadOnlyDictionary<string, ThmAsset> assets)
  {
    var standIns = new HashSet<string>();
    foreach (var (key, asset) in assets)
    {
      if (asset.Parts is { } parts)
        foreach (var part in new[] { parts.Left, parts.Middle, parts.Right })
          if (part != key) standIns.Add(part);
      if (asset.VersionOf is not null) standIns.Add(key);
      if (asset.Mirror is not { } mirror || mirror == key) continue;
      // Of two twins naming each other the first stays, or neither would ever be offered.
      var isFirstOfPair = CatalogKeys.Comparer.Compare(mirror, key) < 0 && assets.TryGetValue(mirror, out var twin) && twin.Mirror == key;
      if (!isFirstOfPair) standIns.Add(mirror);
    }
    return standIns;
  }

  #endregion

  #region Materials

  /// <summary>Every material that answers a query; what the query says about assets is ignored.</summary>
  /// <param name="query">The query.</param>
  /// <returns>The candidates, in key order; empty when there are none or the path has no known theme.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="query"/> is null.</exception>
  /// <exception cref="ArgumentOutOfRangeException">The degeneration is negative or not finite.</exception>
  public IReadOnlyList<ThmCandidate<ThmMaterial>> MaterialCandidates(ThmQuery query)
  {
    if (query is null) throw new ArgumentNullException(nameof(query));
    var found = Candidates(query, IndexOfMaterials, null);
    if (found.Count == 0) _foundNothing?.Invoke(query, true);
    return found;
  }

  /// <summary>Draw one material that answers a query.</summary>
  /// <param name="query">The query.</param>
  /// <param name="random">Random sequence; one draw with two or more candidates, otherwise untouched.</param>
  /// <returns>The candidate; null when there are none.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public ThmCandidate<ThmMaterial>? PickMaterial(ThmQuery query, SeededRandom random) => Pick(MaterialCandidates(query), random);

  #endregion

  #region Shared

  /// <summary>Draw one of the candidates by weight.</summary>
  /// <typeparam name="T">Type of the catalog entries.</typeparam>
  /// <param name="candidates">The candidates.</param>
  /// <param name="random">Random sequence; one draw with two or more candidates, otherwise untouched.</param>
  /// <returns>The candidate; null when there are none.</returns>
  /// <exception cref="ArgumentNullException">An argument is null.</exception>
  public static ThmCandidate<T>? Pick<T>(IReadOnlyList<ThmCandidate<T>> candidates, SeededRandom random) where T : notnull
  {
    if (candidates is null) throw new ArgumentNullException(nameof(candidates));
    if (random is null) throw new ArgumentNullException(nameof(random));
    if (candidates.Count == 0) return null;
    if (candidates.Count == 1) return candidates[0];

    var sum = 0L;
    foreach (var candidate in candidates) sum += candidate.Weight;
    var roll = random.NextLong(sum);
    var index = 0;
    while (roll >= candidates[index].Weight) roll -= candidates[index++].Weight;
    return candidates[index];
  }

  /// <summary>The entries of a theme that answer a query, weighed.</summary>
  private List<ThmCandidate<T>> Candidates<T>(ThmQuery query, Func<ResolvedPath, IncludeIndex<T>> indexOf, Func<T, bool>? isFitting) where T : notnull
  {
    var decay = _resolver.Catalog.Degeneration;
    var progress = DegenerationCurve.Progress(decay, query.Degeneration);
    var result = new List<ThmCandidate<T>>();
    if (_resolver.Resolve(query.Path) is not { } path) return result;

    var index = indexOf(path);
    var activeWeights = index.ActiveWeights(path.Path, query.Degeneration);
    foreach (var item in index.Entries)
    {
      if (isFitting != null && !isFitting(item.Entry)) continue;
      if (!HasAll(item.Tags, query.Require) || (query.Exclude.Count > 0 && IncludeMatcher.HasAny(item.Tags, query.Exclude))) continue;
      var weight = index.WeightOf(item, activeWeights, path.KnobExclude);
      if (weight <= 0) continue;
      result.Add(new ThmCandidate<T>(item.Key, item.Entry, SelectionWeights.Of(weight, item.Tags, path.Prefer, query.AreaTags, decay, progress)));
    }
    return result;
  }

  /// <summary>Whether tags hold every required one. Runs once per entry and query, so it allocates nothing.</summary>
  private static bool HasAll(string[] tags, IReadOnlyList<string> required)
  {
    for (var index = 0; index < required.Count; index++)
      if (Array.IndexOf(tags, required[index]) < 0) return false;
    return true;
  }

  /// <summary>The asset includes of a path's theme.</summary>
  private IncludeIndex<ThmAsset> IndexOfAssets(ResolvedPath path)
  {
    var key = path.Path.Theme;
    if (_assets.TryGetValue(key, out var index)) return index;
    index = new IncludeIndex<ThmAsset>(key, _resolver.Catalog.Assets.Assets, asset => asset.Tags, asset => !_standIns.Contains(asset),
      path.Theme.Assets, _resolver.Catalog.Degeneration.Assets);
    _assets.Add(key, index);
    return index;
  }

  /// <summary>The material includes of a path's theme.</summary>
  private IncludeIndex<ThmMaterial> IndexOfMaterials(ResolvedPath path)
  {
    var key = path.Path.Theme;
    if (_materials.TryGetValue(key, out var index)) return index;
    index = new IncludeIndex<ThmMaterial>(key, _resolver.Catalog.Assets.Materials, material => material.Tags, _ => true,
      path.Theme.Materials, _resolver.Catalog.Degeneration.Materials);
    _materials.Add(key, index);
    return index;
  }

  #endregion
}
