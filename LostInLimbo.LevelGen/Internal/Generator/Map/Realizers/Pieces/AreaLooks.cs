using System;
using System.Collections.Generic;
using LostInLimbo.LevelGen.Api.Map;
using LostInLimbo.LevelGen.Data.Result.Map;
using LostInLimbo.LevelGen.Internal.Theme;
using LostInLimbo.LevelGen.Internal.Theme.Selection;
using static System.FormattableString;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Realizers.Pieces;

/// <summary>How the pieces of an area look.</summary>
/// <param name="Path">Its theme path.</param>
/// <param name="Look">The default look of the path.</param>
/// <param name="Leaf">Decides the looks of what lies in the area itself.</param>
/// <param name="Exterior">
/// Decides those of its outside: the nearest area up the tree, itself included, that sets the subtheme, or the theme when the
/// path has no subtheme. So a facade looks the same behind every room of a building.
/// </param>
/// <param name="Unit">
/// Decides what a unit shares, such as the handles of a flat: the area right above, or the area itself when it is a root or the one
/// above has no theme the catalog knows.
/// </param>
internal sealed record AreaLook(ResolvedPath Path, PathLook Look, LookScope Leaf, LookScope Exterior, LookScope Unit);

/// <summary>
/// Finds how areas look, with their themes and degeneration resolved, and remembers it per area. For one realization: areas
/// must not change meanwhile. Deterministic.
/// </summary>
internal sealed class AreaLooks
{
  /// <summary>The map.</summary>
  private readonly LilMap _map;

  /// <summary>Resolves theme paths.</summary>
  private readonly ThemeResolver _themes;

  /// <summary>Finds assets and materials.</summary>
  private readonly PieceAssets _assets;

  /// <summary>Looks by area id; null for an area without a theme the catalog knows.</summary>
  private readonly Dictionary<int, AreaLook?> _areas = new();

  /// <summary>Looks by path: many areas share one.</summary>
  private readonly Dictionary<ResolvedPath, PathLook> _paths = new();

  /// <summary>Create for a map.</summary>
  /// <param name="map">The map.</param>
  /// <param name="themes">Resolves theme paths.</param>
  /// <param name="assets">Finds assets and materials.</param>
  public AreaLooks(LilMap map, ThemeResolver themes, PieceAssets assets) => (_map, _themes, _assets) = (map, themes, assets);

  /// <summary>How an area looks.</summary>
  /// <param name="areaId">Id of the area; 0 for free void.</param>
  /// <returns>Its look; null for free void and for an area without a theme the catalog knows.</returns>
  public AreaLook? Of(int areaId)
  {
    if (areaId == 0) return null;
    if (_areas.TryGetValue(areaId, out var known)) return known;
    AreaLook? look = null;
    if (ResolvePath(areaId) is { } path)
    {
      if (!_paths.TryGetValue(path, out var defaults)) _paths.Add(path, defaults = new PathLook(_map, _assets, path.Defaults));
      look = new AreaLook(path, defaults, ScopeOf(areaId, path), ExteriorOf(areaId, path), UnitOf(areaId, path));
    }
    _areas.Add(areaId, look);
    return look;
  }

  /// <summary>Resolve the theme path of an area; null without a theme the catalog knows.</summary>
  private ResolvedPath? ResolvePath(int areaId) => _themes.Resolve(ThmPath.Of(_map, LevelMapQueries.ResolveTheme(_map, areaId)));

  /// <summary>The scope of an area.</summary>
  private LookScope ScopeOf(int areaId, ResolvedPath path) =>
    new(areaId, _map.Areas[areaId - 1].Seed, LevelMapQueries.ResolveDegeneration(_map, areaId), path);

  /// <summary>The scope of an area's unit.</summary>
  private LookScope UnitOf(int areaId, ResolvedPath path) =>
    _map.Areas[areaId - 1].ParentId is > 0 and var parent && ResolvePath(parent) is { } above ? ScopeOf(parent, above) : ScopeOf(areaId, path);

  /// <summary>The scope of an area's outside.</summary>
  /// <remarks>Resolving the path has checked that the parents end at a root.</remarks>
  private LookScope ExteriorOf(int areaId, ResolvedPath path)
  {
    var id = areaId;
    while (_map.Areas[id - 1] is { Theme: 0, Subtheme: 0 } area) id = area.ParentId;
    // Going up only drops the zone, so this path always resolves too.
    return ScopeOf(id, id == areaId ? path : ResolvePath(id) ??
      throw new InvalidOperationException(Invariant($"Area {id} has no theme, but area {areaId} below it has.")));
  }
}
