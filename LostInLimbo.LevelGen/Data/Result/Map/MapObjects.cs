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

  /// <summary>
  /// Enumerate the live (not removed) objects named by an id list, in id-list order. Ids are 1-based
  /// positions in the object list (id = index + 1) and must be in range.
  /// </summary>
  /// <typeparam name="T">Map object type.</typeparam>
  /// <param name="objects">An object list, e.g. <see cref="LilMap.Areas"/>.</param>
  /// <param name="ids">Ids of objects in <paramref name="objects"/>, e.g. <see cref="LilMapArea.ChildIds"/>.</param>
  /// <returns>The live objects among the ids, lazily.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="objects"/> or <paramref name="ids"/> is null.</exception>
  public static IEnumerable<T> LiveByIds<T>(this IReadOnlyList<T> objects, IEnumerable<int> ids) where T : IMapObject
  {
    if (objects == null) throw new ArgumentNullException(nameof(objects));
    if (ids == null) throw new ArgumentNullException(nameof(ids));
    return ids.Select(id => objects[id - 1]).Where(item => !item.Removed);
  }

  /// <summary>
  /// Whether any object named by an id list is live (not removed), e.g. whether an area has live children.
  /// Same ids as <see cref="LiveByIds{T}"/>, without allocating; stops at the first live object.
  /// </summary>
  /// <typeparam name="T">Map object type.</typeparam>
  /// <param name="objects">An object list, e.g. <see cref="LilMap.Areas"/>.</param>
  /// <param name="ids">Ids of objects in <paramref name="objects"/> (1-based, in range).</param>
  /// <returns><see langword="true"/> when at least one named object is live.</returns>
  /// <exception cref="ArgumentNullException"><paramref name="objects"/> or <paramref name="ids"/> is null.</exception>
  public static bool AnyLive<T>(this IReadOnlyList<T> objects, IReadOnlyList<int> ids) where T : IMapObject
  {
    if (objects == null) throw new ArgumentNullException(nameof(objects));
    if (ids == null) throw new ArgumentNullException(nameof(ids));
    for (var index = 0; index < ids.Count; index++)
    {
      if (!objects[ids[index] - 1].Removed) return true;
    }
    return false;
  }
}
