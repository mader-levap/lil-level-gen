using LostInLimbo.LevelGen.Data.Result.Map;

namespace LostInLimbo.LevelGen.Tests.Helpers;

/// <summary>Raw edits that break a map in ways the map editor would refuse.</summary>
internal static class MapEdits
{
  /// <summary>Names of the map's tables whose entry 0 is reserved, in declaration order.</summary>
  public static IReadOnlyList<string> Tables { get; } =
    [nameof(LilMap.Strings), nameof(LilMap.BoundaryTypes), nameof(LilMap.Finishes), nameof(LilMap.EntityTypes)];

  /// <summary>Removes every entry of a table, the reserved entry 0 included.</summary>
  /// <param name="map">Map to change.</param>
  /// <param name="table">One of <see cref="Tables"/>.</param>
  public static void ClearTable(LilMap map, string table)
  {
    switch (table)
    {
      case nameof(LilMap.Strings): map.Strings.Clear(); break;
      case nameof(LilMap.BoundaryTypes): map.BoundaryTypes.Clear(); break;
      case nameof(LilMap.Finishes): map.Finishes.Clear(); break;
      case nameof(LilMap.EntityTypes): map.EntityTypes.Clear(); break;
      default: throw new ArgumentOutOfRangeException(nameof(table), table, "Unknown table.");
    }
  }
}
