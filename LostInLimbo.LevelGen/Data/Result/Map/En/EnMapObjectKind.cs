namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>Kind of a map object a <see cref="LilMapObjectRef"/> names (the linkable object lists). Stored in map data as one byte.</summary>
public enum EnMapObjectKind : byte
{
  /// <summary>No object; never valid in a reference.</summary>
  None = 0,
  /// <summary>An opening (<see cref="LilMap.Openings"/>).</summary>
  Opening = 1,
  /// <summary>A feature (<see cref="LilMap.Features"/>).</summary>
  Feature = 2,
  /// <summary>An entity (<see cref="LilMap.Entities"/>).</summary>
  Entity = 3,
}
