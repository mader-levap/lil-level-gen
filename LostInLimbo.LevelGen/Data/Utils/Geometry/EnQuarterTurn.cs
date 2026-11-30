namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// In-plane rotation by a multiple of 90 degrees, counter-clockwise when looking at the face from
/// the side named alongside it (e.g. a portal end's side).
/// </summary>
public enum EnQuarterTurn : byte
{
  /// <summary>No rotation.</summary>
  R0 = 0,
  /// <summary>90 degrees counter-clockwise.</summary>
  R90 = 1,
  /// <summary>180 degrees.</summary>
  R180 = 2,
  /// <summary>270 degrees counter-clockwise (90 degrees clockwise).</summary>
  R270 = 3,
}
