using System;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Result.Stats;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Utils.Rng;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders;

/// <summary>
/// Everything a map builder works with during one map step (or one completion/progress query).
/// </summary>
/// <remarks>
/// The editor is created (or taken from the editor source) on first use: creating one checks the map and rebuilds
/// its indices, so a context that only answers completion or progress stays cheap. A map generator hands every
/// context the same source, so one editor serves all its steps. Randomness comes only from <see cref="Random"/>,
/// seeded by the caller: the world seed for the root step and queries, the area's step seed for an area step.
/// </remarks>
internal sealed class MapBuildContext
{
  /// <summary>Lazily created editor over <see cref="Map"/>.</summary>
  private LevelMapEditor? _editor;

  /// <summary>Supplies the shared editor; null: the context creates its own.</summary>
  private readonly Func<LevelMapEditor>? _editorSource;

  /// <summary>Finds a registered builder by name; null when none was given.</summary>
  private readonly Func<string, AMapBuilder?>? _findBuilder;

  /// <summary>
  /// Creates a context.
  /// </summary>
  /// <param name="map">Map being generated.</param>
  /// <param name="config">Valid generation config.</param>
  /// <param name="stats">Statistics of the world; builders read them, the generator counts the steps.</param>
  /// <param name="seed">Seed of <see cref="Random"/>.</param>
  /// <param name="catalog">The world's theme catalog.</param>
  /// <param name="findBuilder">Finds the builder an area names (null when unknown); none: <see cref="FindBuilder"/> always returns null.</param>
  /// <param name="editorSource">
  /// Supplies the editor over <paramref name="map"/>, called at most once on first use; none: the context creates its
  /// own with the world seed.
  /// </param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public MapBuildContext(
    LilMap map, CnfLevelGeneration config, LilStats stats, long seed, ThmCatalog catalog, Func<string, AMapBuilder?>? findBuilder = null,
    Func<LevelMapEditor>? editorSource = null)
  {
    _findBuilder = findBuilder;
    _editorSource = editorSource;
    Map = map ?? throw new ArgumentNullException(nameof(map));
    Config = config ?? throw new ArgumentNullException(nameof(config));
    Stats = stats ?? throw new ArgumentNullException(nameof(stats));
    Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
    Random = new SeededRandom(seed);
  }

  /// <summary>Map being generated; change it only through <see cref="Editor"/>.</summary>
  public LilMap Map { get; }

  /// <summary>Generation config.</summary>
  public CnfLevelGeneration Config { get; }

  /// <summary>Statistics of the world (read only for builders).</summary>
  public LilStats Stats { get; }

  /// <summary>Theme catalog the world is generated with.</summary>
  public ThmCatalog Catalog { get; }

  /// <summary>Random generator of this step.</summary>
  public SeededRandom Random { get; }

  /// <summary>The registered builder of a name, or null when unknown (or the context was made without a lookup).</summary>
  /// <param name="name">Builder name, as an area names it.</param>
  /// <returns>The builder, or null.</returns>
  public AMapBuilder? FindBuilder(string name) => _findBuilder?.Invoke(name);

  /// <summary>Editor over <see cref="Map"/>: from the editor source, or created on first use with the world seed.</summary>
  public LevelMapEditor Editor => _editor ??= _editorSource?.Invoke() ?? new LevelMapEditor(Map, Config.General.Seed);
}
