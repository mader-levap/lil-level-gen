namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>
/// Where an entity asset is naturally mounted. A hint for builders, not enforced. Unlike the map's mount it names no wall
/// direction, which an asset can't know.
/// </summary>
public enum EnThmMount : byte
{
  /// <summary>No natural mount.</summary>
  None = 0,
  /// <summary>Stands on the floor.</summary>
  Floor = 1,
  /// <summary>Hangs on a wall.</summary>
  Wall = 2,
  /// <summary>Hangs from the ceiling.</summary>
  Ceiling = 3,
}
