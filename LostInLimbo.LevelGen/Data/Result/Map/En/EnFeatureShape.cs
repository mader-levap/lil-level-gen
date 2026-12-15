namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>
/// Shape of a staircase: how its flights lie in its box. Other kinds of feature have <see cref="None"/>. Stored in map
/// data as one byte.
/// </summary>
public enum EnFeatureShape : byte
{
  /// <summary>No shape: ramps, ladders and ropes.</summary>
  None = 0,
  /// <summary>One flight along the box's long side, climbing along the feature's direction; arrives beyond its far end, in its top layer.</summary>
  Straight = 1,
  /// <summary>Two flights side by side, the second returning from a half landing at the far end; arrives beyond its near end, in the layer above.</summary>
  UTurn = 2,
  /// <summary>One full turn per storey on a 2 × 2 footprint; arrives beyond its near end, in the layer above.</summary>
  Spiral = 3,
}
