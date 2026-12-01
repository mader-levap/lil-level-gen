using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Internal.Generator.Map.Editor;

/// <summary>
/// Read-only walks of the area tree. The editor guarantees the parents form no cycle; on a broken map (the
/// validator's input) walks stop after as many steps as there are areas, so they always end.
/// </summary>
internal static class AreaTree
{
  /// <summary>
  /// Whether an area is <paramref name="ancestorId"/> itself or one of its descendants. A cell is "under"
  /// an area when its owner is under it.
  /// </summary>
  /// <param name="map">The map.</param>
  /// <param name="areaId">Area to test; 0 (no owner) is under nothing.</param>
  /// <param name="ancestorId">The possible ancestor.</param>
  /// <returns>
  /// <see langword="true"/> when the walk up from <paramref name="areaId"/> reaches <paramref name="ancestorId"/>
  /// (within as many steps as there are areas, so a cycle ends the walk).
  /// </returns>
  public static bool IsUnder(LilMap map, int areaId, int ancestorId)
  {
    var steps = 0;
    for (var id = areaId; id != 0 && steps <= map.Areas.Count; id = map.Areas[id - 1].ParentId, steps++)
    {
      if (id == ancestorId) return true;
    }
    return false;
  }
}
