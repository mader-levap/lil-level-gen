namespace LostInLimbo.LevelGen.Data.Theme.Assets;

/// <summary>Clear, passable size of an opening asset, in meters. Immutable; compares by value.</summary>
/// <param name="Width">Width along the wall, greater than 0.</param>
/// <param name="Height">Height, greater than 0; for an opening in a slab its extent along the slab's second axis.</param>
public readonly record struct ThmClear(float Width, float Height);
