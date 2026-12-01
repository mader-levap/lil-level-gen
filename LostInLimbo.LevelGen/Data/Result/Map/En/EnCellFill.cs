namespace LostInLimbo.LevelGen.Data.Result.Map.En;

/// <summary>What fills one 1 m³ cell. Stored in map data; 0 means nothing (air).</summary>
public enum EnCellFill : byte
{
  /// <summary>Air; the default. Every other field of the cell is 0.</summary>
  Empty = 0,
  /// <summary>Solid mass (thick wall, pillar, rock); <see cref="LilCell.Material"/> is its surface finish.</summary>
  Solid = 1,
  /// <summary>Part of a feature (stairs, ramp, ladder...); <see cref="LilCell.Feature"/> is its id.</summary>
  Feature = 2,
}
