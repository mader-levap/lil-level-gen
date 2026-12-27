using System;
using LostInLimbo.LevelGen.Api.Editor;
using LostInLimbo.LevelGen.Data.Config;
using LostInLimbo.LevelGen.Data.Result.Graph;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Data.Theme;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Builders.Framework;

/// <summary>
/// What all steps of one map generator share: the editor, the graph index and the theme selector. Each is made when first
/// asked for, so a context that only answers completion or progress stays cheap.
/// </summary>
internal sealed class MapBuildShared
{
  /// <summary>World seed of the editor.</summary>
  private readonly long _worldSeed;

  /// <summary>The finished graph; null: none.</summary>
  private readonly LilGraph? _graphData;

  /// <summary>Makes the theme selector.</summary>
  private readonly Func<ThemeSelector> _newThemes;

  /// <summary>The editor, once made.</summary>
  private LevelMapEditor? _editor;

  /// <summary>The graph index, once made.</summary>
  private MapGraph? _graph;

  /// <summary>The theme selector, once made.</summary>
  private ThemeSelector? _themes;

  /// <summary>Create for a map.</summary>
  /// <param name="map">Map being generated.</param>
  /// <param name="config">Valid generation config, for the world seed and the style.</param>
  /// <param name="catalog">The world's theme catalog.</param>
  /// <param name="graph">The finished graph; none: an empty one.</param>
  /// <param name="foundNothing">Told of every catalog query without candidates, see <see cref="ThemeSelector"/>; none: nobody is.</param>
  /// <exception cref="ArgumentNullException">A required argument is null.</exception>
  public MapBuildShared(LilMap map, CnfLevelGeneration config, ThmCatalog catalog, LilGraph? graph = null, Action<ThmQuery, bool>? foundNothing = null)
  {
    if (config is null) throw new ArgumentNullException(nameof(config));
    if (catalog is null) throw new ArgumentNullException(nameof(catalog));
    Map = map ?? throw new ArgumentNullException(nameof(map));
    _worldSeed = config.General.Seed;
    _graphData = graph;
    _newThemes = () => new ThemeSelector(ThemeResolver.ForStyle(catalog, config.Style), foundNothing);
  }

  /// <summary>Map being generated.</summary>
  public LilMap Map { get; }

  /// <summary>Editor over <see cref="Map"/>. Making it checks the map and rebuilds the editor's bookkeeping.</summary>
  public LevelMapEditor Editor => _editor ??= new LevelMapEditor(Map, _worldSeed);

  /// <summary>The graph index; empty without a graph.</summary>
  public MapGraph Graph => _graph ??= _graphData is null ? MapGraph.Empty : new MapGraph(_graphData);

  /// <summary>Resolves theme paths and selects assets and materials with the knob values of the config's style.</summary>
  public ThemeSelector Themes => _themes ??= _newThemes();
}
