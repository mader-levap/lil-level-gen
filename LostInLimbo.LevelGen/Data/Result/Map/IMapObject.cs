namespace LostInLimbo.LevelGen.Data.Result.Map;

/// <summary>
/// An object in one of <see cref="LilMap"/>'s object lists (spaces, areas, openings, features,
/// passages, portals, entities, object links). Referenced by <see cref="Id"/>; removed objects stay in their list
/// as tombstones.
/// </summary>
public interface IMapObject
{
  /// <summary>Id: the object's list index + 1. Ids start at 1; 0 means "none".</summary>
  int Id { get; }

  /// <summary>Tombstone flag: a removed object keeps its id and fields; nothing live refers to it.</summary>
  bool Removed { get; }
}
