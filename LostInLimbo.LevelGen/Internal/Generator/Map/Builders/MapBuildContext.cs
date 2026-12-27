using System;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// Everything a map builder works with during one map step (or one completion/progress query).
/// </summary>
/// <remarks>
/// Editor, graph and themes are made on first use, so a context that only answers completion or progress stays cheap. A map
/// generator hands every context the same <see cref="MapBuildShared"/>, so all its steps use the same ones. Randomness comes
/// only from <see cref="Random"/>, seeded by the caller: the world seed for the root step and queries, the area's step seed
/// for an area step.
/// </remarks>
internal sealed class MapBuildContext
{
  /// <summary>Editor, graph and themes, shared with the other contexts of a generator.</summary>
  private readonly MapBuildShared _shared;

  /// <summary>Finds a registered builder by name; null when none was given.</summary>
  private readonly Func<string, AMapBuilder?>? _findBuilder;

  /// <summary>
  /// Creates a context.
  /// </summary>
  /// <param name="map">Map being generated.</param>
  /// <param name="config">Valid generation config.</param>
  /// <param name="stats">Statistics of the world (see <see cref="Stats"/>).</param>
  /// <param name="seed">Seed of <see cref="Random"/>.</param>
  /// <param name="catalog">The world's theme catalog.</param>
  /// <param name="findBuilder">Finds the builder an area names (null when unknown); none: <see cref="FindBuilder"/> always returns null.</param>
  /// <param name="shared">Editor, graph and themes to use; none: the context has its own, with an empty graph.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  /// <exception cref="ArgumentException"><paramref name="shared"/> belongs to another map.</exception>
  public MapBuildContext(
    LilMap map, CnfLevelGeneration config, LilStats stats, long seed, ThmCatalog catalog, Func<string, AMapBuilder?>? findBuilder = null,
    MapBuildShared? shared = null)
  {
    _findBuilder = findBuilder;
    Map = map ?? throw new ArgumentNullException(nameof(map));
    Config = config ?? throw new ArgumentNullException(nameof(config));
    Stats = stats ?? throw new ArgumentNullException(nameof(stats));
    Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    Random = new SeededRandom(seed);
    _shared = shared ?? new MapBuildShared(map, config, catalog);
    if (_shared.Map != map) throw new ArgumentException("The shared parts belong to another map.", nameof(shared));
  }

  /// <summary>Map being generated; change it only through <see cref="Editor"/>.</summary>
  public LilMap Map { get; }

  /// <summary>Generation config.</summary>
  public CnfLevelGeneration Config { get; }

  /// <summary>Statistics of the world. Builders count what they had to leave out or replace; the generator counts the steps.</summary>
  public LilStats Stats { get; }

  /// <summary>Theme catalog the world is generated with.</summary>
  public ThmCatalog Catalog { get; }

  /// <summary>Random generator of this step.</summary>
  public SeededRandom Random { get; }

  /// <summary>Why the run can't go on; null while it can. See <see cref="Fail"/>.</summary>
  public string? Failure { get; private set; }

  /// <summary>
  /// Report that the map can't be built as asked, for reasons that are nobody's mistake in the code, such as a graph that doesn't
  /// fit the start. The run ends after this step as failed, with this message; the builder should return soon.
  /// </summary>
  /// <param name="message">What is wrong, as a sentence; only the first one counts.</param>
  /// <exception cref="ArgumentNullException"><paramref name="message"/> is null.</exception>
  public void Fail(string message)
  {
    if (message is null) throw new ArgumentNullException(nameof(message));
    Failure ??= message;
  }

  /// <summary>The registered builder of a name, or null when unknown (or the context was made without a lookup).</summary>
  /// <param name="name">Builder name, as an area names it.</param>
  /// <returns>The builder, or null.</returns>
  public AMapBuilder? FindBuilder(string name) => _findBuilder?.Invoke(name);

  /// <summary>Editor over <see cref="Map"/>.</summary>
  public LevelMapEditor Editor => _shared.Editor;

  /// <summary>The level graph, sorted by id; empty for a map made without one.</summary>
  public MapGraph Graph => _shared.Graph;

  /// <summary>Selects assets and materials of <see cref="Catalog"/> and resolves theme paths, with the style's knob values.</summary>
  public ThemeSelector Themes => _shared.Themes;
}
