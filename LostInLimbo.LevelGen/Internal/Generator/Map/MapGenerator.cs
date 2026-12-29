using System;
using System.Linq;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Map.En;
using LostInLimbo.LevelGen.Data.Status;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Generator.Map.Realizers;
using LostInLimbo.LevelGen.Internal.Generator.Prepass;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map;

/// <summary>
/// Map pass: runs one map step at a time through the registered map builders.
/// </summary>
/// <remarks>
/// <para>
/// A step builds the root of an empty map with the root builder (named by
/// <see cref="Data.Config.Map.CnfMapStart.Builder"/>, otherwise the default), or hands the first live pending
/// area (<see cref="EnAreaState.Planned"/> or <see cref="EnAreaState.Building"/>, by depth, then id) to the builder
/// that area names; otherwise it does nothing. The root builder decides completion and progress. Realization is not a
/// step: the caller runs <see cref="Realize"/> whenever generation stops.
/// </para>
/// <para>
/// Every step that does work (root, area step) first raises <see cref="LilMap.Revision"/>, so the
/// chunks it changes share one revision, later than every earlier step's (see <see cref="LilSpace.ChunksChangedSince"/>).
/// An idle step raises nothing.
/// </para>
/// <para>
/// Deterministic: every step's randomness is seeded from the world seed (root), the area's seed
/// (a planned area) or, for stage n of a building area, a seed derived from the area's seed and n.
/// </para>
/// <para>
/// One editor, graph index and theme selector serve every step and query of a generator: each is created on first use (an
/// editor then checks the map and rebuilds its bookkeeping) and kept. While a generator is in use, change the map only through
/// its steps, and not the graph; after any other change (or a failed step) create a new generator.
/// </para>
/// </remarks>
internal sealed class MapGenerator
{
  /// <summary>Configuration data for level generation.</summary>
  private readonly CnfLevelGeneration _config;

  /// <summary>World: partial or complete result of generation.</summary>
  private readonly LilWorld _world;

  /// <summary>Builder of the root; answers completion and progress.</summary>
  private readonly AMapBuilder _rootBuilder;

  /// <summary>Finds the builder an area names; null when unknown.</summary>
  private readonly Func<string, AMapBuilder?> _findBuilder;

  /// <summary>Told of every catalog query without candidates; null: nobody is.</summary>
  private readonly Action<ThmQuery, bool>? _foundNothing;

  /// <summary>Editor, graph and themes shared by every context; created on first use.</summary>
  private MapBuildShared? _shared;

  /// <summary>Realizer of the map; created on first use.</summary>
  private MapRealizer? _realizer;

  /// <summary>
  /// Creates a map generator using the registered builders.
  /// </summary>
  /// <param name="config">Configuration data for level generation. Must not be <see langword="null"/> and must be valid.</param>
  /// <param name="prepData">Preparatory data based on config (not used by the map pass yet).</param>
  /// <param name="world">World to modify.</param>
  public MapGenerator(CnfLevelGeneration config, PrepData prepData, LilWorld world)
    : this(config, world, MapBuilderRegistry.RootBuilder(config.Map.Start), MapBuilderRegistry.Find)
  {
    _ = prepData;
  }

  /// <summary>
  /// Creates a map generator with explicit builders (seam for tests).
  /// </summary>
  /// <param name="config">Valid configuration data for level generation.</param>
  /// <param name="world">World to modify.</param>
  /// <param name="rootBuilder">Builder of the root; answers completion and progress.</param>
  /// <param name="findBuilder">Finds the builder an area names; returns null when unknown.</param>
  /// <param name="foundNothing">Told of every catalog query without candidates (see <see cref="ThemeSelector"/>); none: nobody is.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  internal MapGenerator(
    CnfLevelGeneration config, LilWorld world, AMapBuilder rootBuilder, Func<string, AMapBuilder?> findBuilder, Action<ThmQuery, bool>? foundNothing = null)
  {
    _foundNothing = foundNothing;
    _config = config ?? throw new ArgumentNullException(nameof(config));
    _world = world ?? throw new ArgumentNullException(nameof(world));
    _rootBuilder = rootBuilder ?? throw new ArgumentNullException(nameof(rootBuilder));
    _findBuilder = findBuilder ?? throw new ArgumentNullException(nameof(findBuilder));
  }

  /// <summary>
  /// Executes one step of map generation and, when it succeeds, counts it in <see cref="Data.Result.Stats.LilStats.Steps"/>.
  /// </summary>
  /// <remarks>
  /// Not cancellable inside: cancellation is checked between steps by the caller. A builder or editor exception
  /// propagates (the map may be partially mutated).
  /// </remarks>
  /// <returns>
  /// <see cref="EnGenerationOutcome.Success"/>, or <see cref="EnGenerationOutcome.BuildFailed"/> when a builder gave up
  /// (<see cref="MapBuildContext.Fail"/>), the pending area names no registered builder, or its builder left it planned, building
  /// at the same stage, or building at stage <see cref="AMapBuilder.MaxAreaSteps"/> (map may be partially mutated).
  /// </returns>
  public PhaseRunResult ExecuteStep()
  {
    var map = _world.Map;
    if (!HasLiveSpace(map))
    {
      map.Revision++;
      var context = NewContext(_config.General.Seed);
      map.Degeneration = _config.General.Degeneration;
      map.Wear = _config.General.Wear;
      // Realization runs at every stop; what it uses goes first, so the tables do not depend on where it stops.
      RealizerEntries.AddTo(context.Editor, context.Catalog);
      _rootBuilder.BuildRoot(context);
      if (context.Failure is { } failure) return Fail(failure);
    }
    else if (FirstPending(map) is { } area)
    {
      var name = map.Strings[area.Builder];
      if (_findBuilder(name) is not { } builder)
        return Fail(Invariant($"Area {area.Id} names builder '{name}', which is not registered."), area.Id);

      var stage = area.Stage;
      map.Revision++;
      var context = NewContext(StepSeed(area));
      builder.ExpandArea(context, area);
      if (context.Failure is { } failure) return Fail(failure, area.Id);
      if (!area.Removed && area.State == EnAreaState.Planned)
        return Fail(Invariant($"Builder '{name}' left area {area.Id} planned."), area.Id);
      if (!area.Removed && area.State == EnAreaState.Building && area.Stage <= stage)
        return Fail(Invariant($"Builder '{name}' made no progress on area {area.Id} (still at stage {area.Stage})."), area.Id);
      if (!area.Removed && area.State == EnAreaState.Building && area.Stage >= AMapBuilder.MaxAreaSteps)
        return Fail(Invariant($"Builder '{name}' did not finish area {area.Id} within {AMapBuilder.MaxAreaSteps} steps."), area.Id);
    }

    _world.Stats.Steps++;
    return PhaseRunResult.Succeed();
  }

  /// <summary>
  /// Realizes the map: redoes the pieces of the chunks changed since the last realization
  /// (<see cref="MapRealizer"/>). Does nothing when no chunk changed, and without a theme catalog. Deterministic, not
  /// cancellable.
  /// </summary>
  /// <returns>True when something changed and the map was realized.</returns>
  public bool Realize()
  {
    if (_world.Meta.Catalog is not { } catalog) return false;
    _realizer ??= new MapRealizer(catalog, _config.Style);
    return _realizer.Realize(Shared(catalog).Editor);
  }

  /// <summary>
  /// The area the next step works on. A builder that needs several steps leaves its area pending, so an area that was
  /// pending before a step and still is after it is only partially built.
  /// </summary>
  /// <returns>Id of the area; null when the next step builds the root or no area is pending.</returns>
  public int? PendingAreaId() => HasLiveSpace(_world.Map) ? FirstPending(_world.Map)?.Id : null;

  /// <summary>
  /// Whether map generation is complete, as the root builder decides.
  /// </summary>
  /// <returns>True when complete.</returns>
  public bool IsComplete() => _rootBuilder.IsComplete(NewContext(_config.General.Seed));

  /// <summary>
  /// Estimates how much of the map phase is done, as the root builder sees it, clamped to 0.0–1.0. Used for overall
  /// completion (see <see cref="Status.GenerationProgress"/>).
  /// </summary>
  /// <returns>Fraction of the map phase that is done, from 0.0 to 1.0.</returns>
  public float EstimateProgress()
  {
    var fraction = _rootBuilder.EstimateProgress(NewContext(_config.General.Seed));
    return fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
  }

  /// <summary>Whether the map has a live space; without one the next step builds the root.</summary>
  private static bool HasLiveSpace(LilMap map) => map.Spaces.Any(space => !space.Removed);

  /// <summary>First live planned or building area by depth, then id; null when none.</summary>
  private static LilMapArea? FirstPending(LilMap map) =>
    map.Areas.Where(area => !area.Removed && area.State is EnAreaState.Planned or EnAreaState.Building)
      .OrderBy(area => area.Depth).ThenBy(area => area.Id).FirstOrDefault();

  /// <summary>
  /// Seed of an area's step: the area's seed at stage 0, otherwise derived from it and the stage, so every stage
  /// gets its own random sequence.
  /// </summary>
  /// <param name="area">A pending area.</param>
  /// <returns>The seed.</returns>
  internal static long StepSeed(LilMapArea area) =>
    area.Stage == 0 ? area.Seed : SeedDerivation.Derive(area.Seed, SeedChannels.AreaStage, area.Stage);

  /// <summary>A context over this world seeded with <paramref name="seed"/>.</summary>
  /// <exception cref="InvalidOperationException">The world has no theme catalog.</exception>
  private MapBuildContext NewContext(long seed)
  {
    var catalog = _world.Meta.Catalog ?? throw new InvalidOperationException("The world has no theme catalog, so its map can't be generated.");
    return new MapBuildContext(_world.Map, _config, _world.Stats, seed, catalog, _findBuilder, Shared(catalog));
  }

  /// <summary>What every context shares, created on first use.</summary>
  private MapBuildShared Shared(ThmCatalog catalog) => _shared ??= new MapBuildShared(_world.Map, _config, catalog, _world.Graph, _foundNothing);

  /// <summary>A build failure, naming the area when there is one.</summary>
  private static PhaseRunResult Fail(string message, int? areaId = null) => PhaseRunResult.FailBuild(
    areaId is { } id ? LilResult.Fail(EnIssueCode.BuildFailure, message, LilIssueSubject.Area(id)) : LilResult.Fail(EnIssueCode.BuildFailure, message));
}
