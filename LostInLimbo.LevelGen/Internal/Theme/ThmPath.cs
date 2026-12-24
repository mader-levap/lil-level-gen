using System;
using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Theme;

/// <summary>A theme path by its catalog keys, e.g. home / mansion / bathroom.</summary>
/// <param name="Theme">Key of the theme.</param>
/// <param name="Subtheme">Key of the subtheme; null when unset.</param>
/// <param name="Zone">Key of the zone; null when unset.</param>
internal readonly record struct ThmPath(string Theme, string? Subtheme = null, string? Zone = null)
{
  /// <summary>The keys of a path resolved in a map.</summary>
  /// <param name="map">The map, for its strings.</param>
  /// <param name="path">The path, as <see cref="Api.Map.LevelMapQueries.ResolveTheme"/> gives it.</param>
  /// <returns>The path, or null when it has no theme.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="map"/> is null.</exception>
  public static ThmPath? Of(LilMap map, LilThemePath path)
  {
    if (map is null) throw new ArgumentNullException(nameof(map));
    if (path.Theme == 0) return null;
    return new ThmPath(map.Strings[path.Theme], KeyOf(map, path.Subtheme), KeyOf(map, path.Zone));
  }

  /// <summary>A string by id; null for 0.</summary>
  private static string? KeyOf(LilMap map, int id) => id == 0 ? null : map.Strings[id];
}
