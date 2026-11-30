using System;
using System.Collections.Generic;
using System.Linq;

namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>Helpers over map object lists.</summary>
public static class MapObjects
{
  /// <summary>
  /// Enumerate the live (not removed) objects of a list, in list (id) order. Use this instead of
  /// hand-written <see cref="IMapObject.Removed"/> checks.
  /// </summary>
  /// <typeparam name="T">Map object type.</typeparam>
  /// <param name="objects">An object list, e.g. <see cref="LilMap.Areas"/>.</param>
  /// <returns>The live objects, lazily.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="objects"/> is null.</exception>
  public static IEnumerable<T> Live<T>(this IEnumerable<T> objects) where T : IMapObject
  {
    if (objects == null) throw new ArgumentNullException(nameof(objects));
    return objects.Where(item => !item.Removed);
  }
}
