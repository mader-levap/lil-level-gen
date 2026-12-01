namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>Kind of an entity: something placed freely rather than snapped to the grid. Stored in map data as one byte.</summary>
public enum EnEntityKind : byte
{
  /// <summary>Marker for tools or game logic.</summary>
  Marker = 0,
  /// <summary>Furniture or decoration.</summary>
  Prop = 1,
  /// <summary>Spawn point.</summary>
  Spawn = 2,
  /// <summary>Physical form of a graph POI; the entity's <c>PoiId</c> is set.</summary>
  Poi = 3,
}
