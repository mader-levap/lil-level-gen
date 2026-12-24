namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>What a wall or slab is for the building. Default boundary types and openings are given per role.</summary>
public enum EnBoundaryRole : byte
{
  /// <summary>A wall between two enclosed spaces.</summary>
  InteriorWall = 0,
  /// <summary>Any other wall.</summary>
  ExteriorWall = 1,
  /// <summary>Any slab that is not a <see cref="RoofSlab"/>.</summary>
  FloorSlab = 2,
  /// <summary>A slab over an enclosed space with none above it: a roof, or a terrace over a room.</summary>
  RoofSlab = 3,
  /// <summary>A railing.</summary>
  Railing = 4,
}
