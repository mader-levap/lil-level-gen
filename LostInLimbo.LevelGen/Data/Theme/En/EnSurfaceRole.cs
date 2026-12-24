namespace LostInLimbo.LevelGen.Data.Theme.En;

/// <summary>Where a visible surface is, as seen from the side it belongs to. Default finishes are given per role.</summary>
public enum EnSurfaceRole : byte
{
  /// <summary>A wall seen from an enclosed space.</summary>
  WallInterior = 0,
  /// <summary>A wall seen from outside: a facade.</summary>
  WallExterior = 1,
  /// <summary>The top of a slab under an owned cell, terraces included.</summary>
  Floor = 2,
  /// <summary>The bottom of a slab over an enclosed space.</summary>
  Ceiling = 3,
  /// <summary>The top of a slab under free void.</summary>
  Roof = 4,
  /// <summary>The bottom of a slab over anything that isn't enclosed.</summary>
  Underside = 5,
  /// <summary>Both sides of a railing.</summary>
  Railing = 6,
  /// <summary>The bare surface of a solid cell.</summary>
  Mass = 7,
}
