namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>How far an area's builder got. Stored in map data as one byte.</summary>
public enum EnAreaState : byte
{
  /// <summary>Not yet handled by its builder; no live children. Its graph node list is the builder's contract.</summary>
  Planned = 0,
  /// <summary>Split into children by its builder; at least one live child.</summary>
  Expanded = 1,
  /// <summary>Done and stays a leaf (no live children); at most one graph node.</summary>
  Finalized = 2,
}
