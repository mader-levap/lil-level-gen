namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>Kind of a feature: geometry spanning a box of cells that plain cells can't express. Stored in map data as one byte.</summary>
public enum EnFeatureKind : byte
{
  /// <summary>Staircase; needs a cardinal direction of ascent.</summary>
  Stairs = 0,
  /// <summary>Ramp; needs a cardinal direction of ascent.</summary>
  Ramp = 1,
  /// <summary>Ladder, usually a 1×1×N column; mounted on a wall or free-standing.</summary>
  Ladder = 2,
  /// <summary>Rope, usually a 1×1×N column; tied to the ceiling or hanging free.</summary>
  Rope = 3,
}
