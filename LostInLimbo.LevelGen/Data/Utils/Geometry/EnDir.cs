namespace LostInLimbo.LevelGen.Data.Utils.Geometry;

/// <summary>
/// Represents a direction on a plane. All 8 directions are represented.
/// </summary>
/// <remarks>
/// Compass mapping to world axes (Z is up): N = +Y, E = +X, S = −Y, W = −X; diagonals combine
/// them. Seen from above (looking down −Z), N is up and E is right. Planar on purpose: vertical
/// directions use <see cref="EnDimension"/>, <see cref="EnMount"/> or <see cref="EnFaceSide"/>.
/// </remarks>
public enum EnDir : byte
{
  /// <summary>North (+Y).</summary>
  N,
  /// <summary>North-east (+X, +Y).</summary>
  NE,
  /// <summary>East (+X).</summary>
  E,
  /// <summary>South-east (+X, −Y).</summary>
  SE,
  /// <summary>South (−Y).</summary>
  S,
  /// <summary>South-west (−X, −Y).</summary>
  SW,
  /// <summary>West (−X).</summary>
  W,
  /// <summary>North-west (−X, +Y).</summary>
  NW,
}
