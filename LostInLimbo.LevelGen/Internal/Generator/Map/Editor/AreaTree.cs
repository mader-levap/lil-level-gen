using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

/// <summary>
/// Read-only walks of the area tree. The editor guarantees the parents form no cycle; on a broken map (the
/// validator's input) walks stop after as many steps as there are areas, so they always end.
/// </summary>
internal static class AreaTree
{
  /// <summary>
  /// The strict ancestors of an area, nearest first (parent, grandparent, ...). The walk ends at the root, or
  /// after <c>map.Areas.Count</c> steps: no chain without a cycle is longer, so a parent cycle (a broken map)
  /// still ends, having visited every area reachable from the start. Allocation-free.
  /// </summary>
  /// <param name="map">The map; parent ids must be in range.</param>
  /// <param name="areaId">Id of the area to start from (not visited itself).</param>
  /// <returns>A walk to enumerate with <c>foreach</c>.</returns>
  public static AncestorWalk Ancestors(LilMap map, int areaId) => new(map, areaId);

  /// <summary>
  /// Whether walking up from an area reaches a root within <c>map.Areas.Count</c> steps (see
  /// <see cref="Ancestors"/>); false when the area lies on or under a parent cycle.
  /// </summary>
  /// <param name="map">The map; parent ids must be in range.</param>
  /// <param name="areaId">Id of the area.</param>
  /// <param name="depth">Number of ancestors (0 for a root); meaningful only when the method returns true.</param>
  /// <returns><see langword="true"/> when the walk reaches a root.</returns>
  public static bool TryGetDepth(LilMap map, int areaId, out int depth)
  {
    var walk = Ancestors(map, areaId);
    depth = 0;
    while (walk.MoveNext()) depth++;
    return walk.ReachedRoot;
  }

  /// <summary>
  /// Whether an area is <paramref name="ancestorId"/> itself or one of its descendants. A cell is "under"
  /// an area when its owner is under it.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="areaId">Area to test; 0 (no owner) is under nothing.</param>
  /// <param name="ancestorId">The possible ancestor.</param>
  /// <returns>
  /// <see langword="true"/> when <paramref name="areaId"/> is <paramref name="ancestorId"/> or the walk up from it
  /// (see <see cref="Ancestors"/>) reaches <paramref name="ancestorId"/>.
  /// </returns>
  public static bool IsUnder(LilMap map, int areaId, int ancestorId)
  {
    if (areaId == 0) return false;
    if (areaId == ancestorId) return true;
    foreach (var id in Ancestors(map, areaId))
      if (id == ancestorId) return true;
    return false;
  }

  /// <summary>
  /// Bounded walk up an area's parents, see <see cref="Ancestors"/>. Both the enumerable and its enumerator,
  /// so <c>foreach</c> needs no allocation.
  /// </summary>
  public struct AncestorWalk
  {
    /// <summary>The map walked.</summary>
    private readonly LilMap _map;
    /// <summary>Id of the next area to visit; 0 once the root is passed.</summary>
    private int _next;
    /// <summary>Steps taken so far.</summary>
    private int _steps;

    /// <summary>Starts a walk at the parent of an area.</summary>
    /// <param name="map">The map; parent ids must be in range.</param>
    /// <param name="areaId">Id of the starting area.</param>
    internal AncestorWalk(LilMap map, int areaId)
    {
      _map = map;
      _next = map.Areas[areaId - 1].ParentId;
      _steps = 0;
      Current = 0;
    }

    /// <summary>Id of the current ancestor.</summary>
    public int Current { get; private set; }

    /// <summary>Whether the walk has passed the root (no more ancestors); false while a cycle cut it short.</summary>
    public readonly bool ReachedRoot => _next == 0;

    /// <summary>Returns this walk, for <c>foreach</c>.</summary>
    /// <returns>This walk.</returns>
    public readonly AncestorWalk GetEnumerator() => this;

    /// <summary>Steps to the next ancestor.</summary>
    /// <returns><see langword="false"/> at the root or once the step bound is reached.</returns>
    public bool MoveNext()
    {
      if (_next == 0 || _steps >= _map.Areas.Count) return false;
      Current = _next;
      _next = _map.Areas[_next - 1].ParentId;
      _steps++;
      return true;
    }
  }
}
